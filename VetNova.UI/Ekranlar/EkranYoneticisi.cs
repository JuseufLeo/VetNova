namespace VetNova.UI;

/// <summary>Ana penceredeki ekranlar (sol menüdeki sırayla).</summary>
public enum EkranTuru
{
    AnaEkran,
    Hastalar,
    Takvim,
    Muayene,
    Asilar,
    Faturalar,
    Istatistikler,
    KlinikTanimlari,
}

/// <summary>
/// Ekranlar arası geçişi yönetir. Her ekran bir kez oluşturulur ve saklanır (Dictionary); sonraki geçişlerde
/// aynı ekran yeniden kullanılır, yalnızca verisi yenilenir.
/// Ana ekran açıldıktan sonra diğer ekranlar, uygulama boştayken teker teker arka planda hazırlanır
/// (<see cref="ArkaPlandaHazirlaAsync"/>); böylece menüden ilk tıklamada beklenmez.
/// </summary>
public class EkranYoneticisi
{
    private readonly Control _kapsayici;
    private readonly Dictionary<EkranTuru, Func<EkranTemeli>> _olusturucular;
    private readonly Dictionary<EkranTuru, EkranTemeli> _acilanlar = new();

    public EkranYoneticisi(Control kapsayici, Dictionary<EkranTuru, Func<EkranTemeli>> olusturucular)
    {
        _kapsayici = kapsayici;
        _olusturucular = olusturucular;
    }

    public EkranTuru? Gecerli { get; private set; }

    /// <summary>Daha önce oluşturulmuş bir ekran (oluşturulmadıysa null).</summary>
    public EkranTemeli? Getir(EkranTuru tur) => _acilanlar.GetValueOrDefault(tur);

    /// <summary>Kapanınca kaybolacak yazısı olan ekranlar ve uyarıları. O an görünmeyen ekranlar da sayılır.</summary>
    public List<(EkranTuru Tur, string Uyari)> KapanisUyarilari()
        => _acilanlar.Where(e => e.Value.KapanisUyarisi is not null)
                     .Select(e => (e.Key, e.Value.KapanisUyarisi!))
                     .ToList();

    /// <summary>Ekran değiştiğinde (ör. pencere başlığını ve menü seçimini güncellemek için). Veri yenilenmeden önce çağrılır.</summary>
    public event Action<EkranTemeli>? EkranDegisti;

    /// <summary>Kaydedilmemiş değişikliği olan ekranlar (kapanmadan önce kaydedilsin diye).</summary>
    public List<(EkranTuru Tur, EkranTemeli Ekran)> KaydedilmemisEkranlar()
        => _acilanlar.Where(e => e.Value.KaydedilmemisVar).Select(e => (e.Key, e.Value)).ToList();

    /// <summary>Ekranı gösterir. Kullanıcı şu anki ekrandan ayrılmak istemezse (geçersiz değer uyarısı) false döner.</summary>
    public async Task<bool> GosterAsync(EkranTuru tur)
    {
        if (Gecerli is { } onceki && onceki != tur && !await _acilanlar[onceki].AyrilabilirMiAsync(yazilarKaybolur: false))
            return false;

        var ekran = _acilanlar.GetValueOrDefault(tur) ?? Olustur(tur);

        // Yeni ekran öne alınır, diğerleri gizlenir (kapatılmaz; geri dönünce bekleme olmaz).
        _kapsayici.SuspendLayout();
        foreach (var (digerTur, digerEkran) in _acilanlar)
            digerEkran.Visible = digerTur == tur;
        ekran.BringToFront();
        _kapsayici.ResumeLayout();

        Gecerli = tur;
        EkranDegisti?.Invoke(ekran);
        await ekran.YenileAsync(); // Her gösterimde veri yeniden okunur (başka ekranda yapılan değişiklikler görünsün)
        return true;
    }

    /// <summary>Ekran henüz yoksa verisiz olarak oluşturur (gizli). Verisi ilk gösterimde okunur.</summary>
    public void Kur(EkranTuru tur)
    {
        if (!_acilanlar.ContainsKey(tur))
            Olustur(tur);
    }

    /// <summary>Ekranı oluşturur ve gizli olarak pencereye ekler. Yalnızca arayüz iş parçacığında çağrılır.</summary>
    private EkranTemeli Olustur(EkranTuru tur)
    {
        var ekran = _olusturucular[tur]();
        ekran.Visible = false;
        _acilanlar[tur] = ekran;
        _kapsayici.Controls.Add(ekran);
        return ekran;
    }

    // ---------------- Arka planda hazırlık ----------------

    /// <summary>
    /// Verilen ekranları sırayla hazırlar. Her ekran üç küçük adımda kurulur ve her adımdan önce uygulamanın
    /// boş kalması beklenir; böylece arayüz bir seferde uzun süre meşgul kalmaz, kullanıcının tıklaması araya girebilir.
    /// Hazırlık yalnızca ekranın kendisini kurar (kontroller, yerleşim, ilk çizim): veritabanına yazmaz,
    /// yapay zekaya istek göndermez, mesaj kutusu açmaz. Verisini ekran gösterildiğinde okur.
    /// Kullanıcı bu arada bir ekranı açarsa o ekran hemen oluşturulur; hazırlık sırası gelince onu atlar.
    /// </summary>
    public async Task ArkaPlandaHazirlaAsync(IEnumerable<EkranTuru> sira, CancellationToken iptal)
    {
        try
        {
            foreach (var tur in sira)
            {
                await BosKalincaAsync(iptal);
                if (_kapsayici.IsDisposed || _acilanlar.ContainsKey(tur))
                    continue;
                var ekran = Adim(tur, "olustur", () => Olustur(tur));

                // Pencere tutamaçları (handle) ve yerleşim: ekran, görünen ekranın ARKASINDA kısa süre "görünür"
                // yapılır; böylece tüm alt kontroller gerçek boyutuyla kurulur. Önde görünen ekran onu tamamen örter.
                await BosKalincaAsync(iptal);
                if (ekran is null || ekran.IsDisposed || Gecerli == tur)
                    continue; // Kullanıcı bu arada ekranı açtı: gerisini gösterim yapar
                Adim(tur, "kur", () =>
                {
                    ekran.SendToBack();
                    ekran.Visible = true;
                    ekran.CreateControl();
                    return ekran;
                });
                GizleGerekirse(tur, ekran);

                // İlk çizim: çizim kodu bir kez (görünmeyen bir resme) çalışsın; ilk açılışta ekran hemen çizilsin.
                await BosKalincaAsync(iptal);
                if (ekran.IsDisposed || Gecerli == tur || ekran.Width == 0 || ekran.Height == 0)
                    continue;
                Adim(tur, "ciz", () =>
                {
                    ekran.Visible = true;
                    using var resim = new Bitmap(ekran.Width, ekran.Height);
                    ekran.DrawToBitmap(resim, new Rectangle(Point.Empty, resim.Size));
                    return ekran;
                });
                GizleGerekirse(tur, ekran);
            }
        }
        catch (OperationCanceledException)
        {
            // Pencere kapanıyor: hazırlık bırakılır.
        }
    }

    /// <summary>Bir hazırlık adımını çalıştırır ve arayüzün bu sırada kaç ms meşgul kaldığını ölçüm için kaydeder.</summary>
    private static EkranTemeli? Adim(EkranTuru tur, string ad, Func<EkranTemeli> adim)
    {
        var baslangic = Olcum.Simdi;
        try
        {
            return adim();
        }
        catch (Exception hata)
        {
            // Hazırlık yalnızca hızlandırma içindir; başarısız olursa ekran tıklanınca normal şekilde açılır.
            HataGunlugu.Yaz(hata);
            return null;
        }
        finally
        {
            Olcum.Kaydet($"hazirla{tur}{ad}", Olcum.Simdi - baslangic);
        }
    }

    /// <summary>Hazırlık bitince ekran yeniden gizlenir (kullanıcı bu arada o ekranı açmadıysa).</summary>
    private void GizleGerekirse(EkranTuru tur, EkranTemeli ekran)
    {
        if (Gecerli != tur && !ekran.IsDisposed)
            ekran.Visible = false;
    }

    /// <summary>Kısa bir bekleme ve ardından uygulamanın boş kalmasını (bekleyen tıklama, çizim vb. kalmamasını) bekler.</summary>
    private static async Task BosKalincaAsync(CancellationToken iptal)
    {
        await Task.Delay(300, iptal);
        var bos = new TaskCompletionSource();
        void BosKaldi(object? sender, EventArgs e)
        {
            Application.Idle -= BosKaldi;
            bos.TrySetResult();
        }
        Application.Idle += BosKaldi;
        await bos.Task;
        iptal.ThrowIfCancellationRequested();
    }
}
