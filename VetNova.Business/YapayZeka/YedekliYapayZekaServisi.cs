using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yedekli yapay zeka (dekoratör deseni): asıl sağlayıcıyı (Ollama) ve yedeği (Gemini) aynı interface ile sarar.
/// Kural:
/// 1) Önce asıl sağlayıcı, en fazla 20 sn.
/// 2) Cevap gelmezse ya da ulaşılamazsa yedek, en fazla 15 sn. Kaynak "Gemini (yedek)" olarak belirtilir.
/// 3) O da olmazsa anlaşılır bir IslemHatasiException; arayüz bugünkü hazır özeti/şablonu/uyarıyı gösterir.
/// Kullanıcı işlemi kendisi iptal ederse yedeğe geçilmez. Asıl sağlayıcı zaman aşımına uğrar veya kapalıysa
/// sonraki 60 sn boyunca istekler doğrudan yedeğe gider (ör. aşı hatırlatmada her sahip için 20 sn beklenmez).
/// </summary>
/// <remarks>
/// Ollama'da modeli yükleyen tek istek iptal edilirse yükleme de durur. Bu yüzden asıl sağlayıcı 20 sn'de cevap
/// vermezse, istek iptal edilmeden önce arka planda süre sınırı olmayan bir "ısıtma" başlatılır; model yüklenmeye
/// devam eder ve sonraki istekler hızlı cevaplanır. Uygulama açılışındaki ısıtmaya da 20 sn sınırı uygulanmaz.
/// </remarks>
public sealed class YedekliYapayZekaServisi : IYapayZekaServisi
{
    public static readonly TimeSpan VarsayilanAsilSure = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan VarsayilanYedekSure = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan VarsayilanAtlamaSuresi = TimeSpan.FromSeconds(60);

    /// <summary>Asıl sağlayıcı zaman aşımına uğrayınca ısıtma isteğinin Ollama'ya ulaşması için verilen kısa süre.</summary>
    private static readonly TimeSpan IsitmaPayi = TimeSpan.FromMilliseconds(250);

    private readonly IYapayZekaServisi _asil;
    private readonly IYapayZekaServisi? _yedek;
    private readonly YedekDurumu _durum;
    private readonly TimeSpan _asilSure;
    private readonly TimeSpan _yedekSure;
    private readonly TimeSpan _atlamaSuresi;

    /// <param name="yedek">null ise yedek kapalıdır (ayarlardan kapatılmış ya da Gemini anahtarı yok).</param>
    /// <param name="durum">"Ollama şu an atlanıyor mu?" bilgisi; uygulamanın tüm istekleri aynı durumu paylaşır.</param>
    public YedekliYapayZekaServisi(IYapayZekaServisi asil, IYapayZekaServisi? yedek, YedekDurumu? durum = null,
                                   TimeSpan? asilSure = null, TimeSpan? yedekSure = null, TimeSpan? atlamaSuresi = null)
    {
        _asil = asil;
        _yedek = yedek;
        _durum = durum ?? new YedekDurumu();
        _asilSure = asilSure ?? VarsayilanAsilSure;
        _yedekSure = yedekSure ?? VarsayilanYedekSure;
        _atlamaSuresi = atlamaSuresi ?? VarsayilanAtlamaSuresi;
    }

    public IYapayZekaServisi Asil => _asil;
    public IYapayZekaServisi? Yedek => _yedek;

    public string SaglayiciAdi => _asil.SaglayiciAdi;
    public string KaynakEtiketi => _asil.KaynakEtiketi;
    public bool BuBilgisayarda => _asil.BuBilgisayarda;

    /// <summary>Kullanıcının en kötü durumda bekleyeceği süre (ekranda "en fazla ... sn" yazısı için).</summary>
    public TimeSpan EnFazlaBekleme => _yedek is null ? _asilSure : _asilSure + _yedekSure;

    /// <summary>Açılıştaki ısıtma: 20 sn sınırı uygulanmaz (model ilk açılışta ~80 sn'de yüklenebilir).</summary>
    public Task HazirlaAsync(CancellationToken iptal = default) => _asil.HazirlaAsync(iptal);

    public async Task<MuayeneTaslagi> NotuDuzenleAsync(Muayene muayene, IReadOnlyList<Muayene> gecmisMuayeneler, CancellationToken iptal = default)
    {
        var (taslak, kaynak) = await KaynakliAsync((yz, t) => yz.NotuDuzenleAsync(muayene, gecmisMuayeneler, t), iptal).ConfigureAwait(false);
        return new MuayeneTaslagi
        {
            TibbiKayit = taslak.TibbiKayit,
            SahipMesaji = taslak.SahipMesaji,
            Uyarilar = taslak.Uyarilar,
            Saglayici = taslak.Saglayici,
            Kaynak = kaynak,
        };
    }

    public async Task<string> HastaOzetiAsync(Hayvan hastaKarti, CancellationToken iptal = default)
        => (await KaynakliAsync((yz, t) => yz.HastaOzetiAsync(hastaKarti, t), iptal).ConfigureAwait(false)).Sonuc;

    public async Task<string> GunOzetiAsync(PanoOzeti pano, CancellationToken iptal = default)
        => (await KaynakliAsync((yz, t) => yz.GunOzetiAsync(pano, t), iptal).ConfigureAwait(false)).Sonuc;

    public async Task<string> AsiHatirlatmasiAsync(IReadOnlyList<AsiKaydi> kayitlar, DateTime bugun, CancellationToken iptal = default)
        => (await KaynakliAsync((yz, t) => yz.AsiHatirlatmasiAsync(kayitlar, bugun, t), iptal).ConfigureAwait(false)).Sonuc;

    public async Task<AramaOnerisi> AramaSuzgeciAsync(AramaCumlesi cumle, CancellationToken iptal = default)
        => (await AramaSuzgeciKaynakliAsync(cumle, iptal).ConfigureAwait(false)).Sonuc;

    /// <summary>Arama cümlesi internete gidemiyorsa Gemini yedeği hiç denenmez.</summary>
    public Task<(AramaOnerisi Sonuc, string Kaynak)> AramaSuzgeciKaynakliAsync(AramaCumlesi cumle, CancellationToken iptal = default)
        => KaynakliAsync((yz, t) => yz.AramaSuzgeciAsync(cumle, t), iptal, yedekKullan: cumle.InterneteGidebilir);

    /// <summary>
    /// İsteği yedek kuralıyla çalıştırır ve cevabı kimin verdiğini de döndürür
    /// ("Yerel yapay zeka" ya da "Gemini (yedek)").
    /// </summary>
    /// <param name="yedekKullan">false: bu istek yedeğe gönderilmez (gizlilik); asıl sağlayıcı atlanıyor olsa da denenir.</param>
    public async Task<(T Sonuc, string Kaynak)> KaynakliAsync<T>(Func<IYapayZekaServisi, CancellationToken, Task<T>> istek,
                                                               CancellationToken iptal = default, bool yedekKullan = true)
    {
        var yedek = yedekKullan ? _yedek : null;
        string asilNedeni;
        if (yedek is not null && _durum.AsilAtlaniyor)
        {
            asilNedeni = $"{_asil.KaynakEtiketi} az önce cevap veremediği için bir süre kullanılmıyor.";
        }
        else
        {
            try
            {
                return (await AsilAsync(istek, iptal).ConfigureAwait(false), _asil.KaynakEtiketi);
            }
            catch (IslemHatasiException hata) when (!iptal.IsCancellationRequested)
            {
                if (yedek is null)
                    throw;
                asilNedeni = hata.Message;
            }
        }

        using var sinir = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        sinir.CancelAfter(_yedekSure);
        try
        {
            return (await istek(yedek!, sinir.Token).ConfigureAwait(false), $"{yedek!.KaynakEtiketi} (yedek)");
        }
        catch (OperationCanceledException) when (iptal.IsCancellationRequested)
        {
            throw; // Kullanıcı iptal etti
        }
        catch (Exception hata) when (hata is OperationCanceledException or IslemHatasiException)
        {
            var yedekNedeni = hata is IslemHatasiException
                ? hata.Message
                : $"{_yedekSure.TotalSeconds:0} saniye içinde cevap vermedi.";
            throw new IslemHatasiException($"{asilNedeni} {yedek!.KaynakEtiketi} yedeği de kullanılamadı: {yedekNedeni}", hata);
        }
    }

    /// <summary>
    /// Asıl sağlayıcıyı en fazla 20 sn bekler. Süre dolarsa önce arka planda ısıtma başlatılır, sonra istek iptal edilir.
    /// Zaman aşımı ya da bağlantı hatasında asıl sağlayıcı bir süre atlanır (yedek varsa).
    /// </summary>
    private async Task<T> AsilAsync<T>(Func<IYapayZekaServisi, CancellationToken, Task<T>> istek, CancellationToken iptal)
    {
        using var asilIptal = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        var gorev = istek(_asil, asilIptal.Token);
        using (var bekleme = CancellationTokenSource.CreateLinkedTokenSource(iptal))
        {
            var bitti = await Task.WhenAny(gorev, Task.Delay(_asilSure, bekleme.Token)).ConfigureAwait(false);
            bekleme.Cancel(); // Bekleme görevi boşa çalışmasın
            if (bitti != gorev)
            {
                iptal.ThrowIfCancellationRequested();

                ArkaPlandaIsit();                                    // Model yüklemesi yarıda kalmasın
                await Task.Delay(IsitmaPayi, CancellationToken.None).ConfigureAwait(false);
                asilIptal.Cancel();
                _ = gorev.ContinueWith(g => _ = g.Exception, TaskScheduler.Default); // Hata gözlenmeden kalmasın
                AsiliBirSureAtla();
                throw new IslemHatasiException($"{_asil.KaynakEtiketi} {_asilSure.TotalSeconds:0} saniye içinde cevap vermedi.");
            }
        }

        try
        {
            return await gorev.ConfigureAwait(false);
        }
        catch (IslemHatasiException hata) when (hata.InnerException is HttpRequestException or TaskCanceledException)
        {
            AsiliBirSureAtla(); // Kapalı ya da ulaşılamıyor: sonraki istekler beklemeden yedeğe gitsin
            throw;
        }
    }

    private void AsiliBirSureAtla()
    {
        if (_yedek is not null)
            _durum.AsiliAtla(_atlamaSuresi);
    }

    /// <summary>Süre sınırı olmayan ısıtma; aynı anda yalnızca bir tane çalışır, hata fırlatmaz.</summary>
    private void ArkaPlandaIsit()
    {
        if (!_durum.IsitmayiBaslat())
            return;
        _ = Task.Run(async () =>
        {
            try
            {
                await _asil.HazirlaAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Isıtma yalnızca hızlandırmadır.
            }
            finally
            {
                _durum.IsitmaBitti();
            }
        });
    }
}

/// <summary>
/// Yedekli yapay zekanın uygulama genelindeki durumu: asıl sağlayıcı ne zamana kadar atlanacak,
/// arka planda ısıtma sürüyor mu. Her ekran kendi YapayZekaAsistani'nı oluştursa da bu bilgi paylaşılır.
/// </summary>
public sealed class YedekDurumu
{
    private readonly object _kilit = new();
    private readonly Func<DateTime> _saat;
    private DateTime _atlamaBitisi = DateTime.MinValue;
    private int _isitmaSuruyor;

    /// <param name="saat">Testler zamanı kendisi verir; verilmezse gerçek saat kullanılır.</param>
    public YedekDurumu(Func<DateTime>? saat = null) => _saat = saat ?? (() => DateTime.UtcNow);

    public bool AsilAtlaniyor
    {
        get { lock (_kilit) return _saat() < _atlamaBitisi; }
    }

    public void AsiliAtla(TimeSpan sure)
    {
        lock (_kilit)
            _atlamaBitisi = _saat() + sure;
    }

    public bool IsitmaSuruyor => Volatile.Read(ref _isitmaSuruyor) == 1;

    internal bool IsitmayiBaslat() => Interlocked.CompareExchange(ref _isitmaSuruyor, 1, 0) == 0;

    internal void IsitmaBitti() => Interlocked.Exchange(ref _isitmaSuruyor, 0);
}
