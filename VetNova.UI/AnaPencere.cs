using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraBars.Navigation;
using DevExpress.Utils.Svg;
using VetNova.Business;

namespace VetNova.UI;

/// <summary>
/// Uygulamanın tek ana penceresi ("B" tasarımı): koyu lacivert başlık, solda simgelerden oluşan koyu menü,
/// sağda seçilen ekran. Ekranlar EkranYoneticisi ile değiştirilir; pencere ekranların içini bilmez, yalnızca EkranTemeli'ni tanır.
/// </summary>
/// <remarks>
/// XtraForm kullanılır: başlık çubuğunu Windows çizer ve tasarımdaki laciverte boyanabilir (FluentDesignForm kendi
/// başlığını DevExpress temasıyla çizdiği için rengi değiştirilemiyordu).
/// </remarks>
public class AnaPencere : XtraForm
{
    private readonly Panel _icerik;
    private readonly AccordionControl _menu;
    private readonly EkranYoneticisi _ekranlar;
    private readonly Dictionary<AccordionControlElement, EkranTuru> _menuEkranlari = new();
    private const int MenuGenisligi = 84;
    private const int SimgeBoyutu = 26;
    private readonly ToolTip _avatarIpucu = new();
    private readonly CancellationTokenSource _kapanis = new();
    private bool _kapanisSuruyor;
    private bool _kaydedipKapat;
    private long _sonMenuGecisi; // Menüden son ekran değişikliğinin zamanı (ms)
    private readonly PictureBox _avatar = new()
    {
        SizeMode = PictureBoxSizeMode.CenterImage,
        Dock = DockStyle.Bottom,
        Height = 64,
        BackColor = Tema.Lacivert,
    };

    public AnaPencere()
    {
        Text = "VetNova";
        IconOptions.SvgImage = Simgeler.Logo;
        StartPosition = FormStartPosition.CenterScreen;
        var alan = Screen.FromPoint(Cursor.Position).WorkingArea.Size; // Pencere, farenin bulunduğu ekranda açılır
        Size = PencereBoyutu.Sigdir(new Size(1440, 900), alan);
        MinimumSize = PencereBoyutu.Sigdir(PencereBoyutu.TasarimEnKucuk, alan);
        ResizeEnd += (_, _) => EnKucukBoyutuGuncelle(); // Başka ekrana sürüklenmiş olabilir

        _icerik = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin };
        _menu = MenuOlustur();

        // Önce Fill, sonra Left eklenir; böylece menü solda sabit kalır, içerik kalan alanı doldurur.
        // Başlık çubuğu Windows'un kendisidir (koyu laciverte boyanır, bkz. OnHandleCreated).
        Controls.Add(_icerik);
        Controls.Add(_menu);

        _ekranlar = new EkranYoneticisi(_icerik, new Dictionary<EkranTuru, Func<EkranTemeli>>
        {
            [EkranTuru.AnaEkran] = () => new AnaEkran(),
            [EkranTuru.Hastalar] = () => new HastalarEkrani(),
            [EkranTuru.Takvim] = () => new TakvimEkrani(),
            [EkranTuru.Muayene] = () => new MuayeneEkrani(),
            [EkranTuru.Asilar] = () => new AsilarEkrani(),
            [EkranTuru.Faturalar] = () => new FaturalarEkrani(),
            [EkranTuru.Istatistikler] = () => new IstatistikEkrani(),
            [EkranTuru.KlinikTanimlari] = () => new KlinikTanimlariEkrani(),
        });
        _ekranlar.EkranDegisti += ekran =>
        {
            Text = $"VetNova — {ekran.Baslik}";
            MenuSeciminiGuncelle();
            if (ekran is AnaEkran)
                _ = HekimAvatariniAyarlaAsync(); // Karşılamadaki ad ile avatar aynı anda güncellensin
        };
        FormClosing += (_, e) =>
        {
            // Kaydedilmemiş yazı varsa kapanış durdurulur, yazılar kaydedilir ve gerekirse sorulur; sonra yeniden kapatılır.
            if (_ekranlar.KaydedilmemisEkranlar().Count > 0 && !_kaydedipKapat)
            {
                e.Cancel = true;
                if (!_kapanisSuruyor)
                    BeginInvoke(async () => await KaydedipKapatAsync());
            }
            else if (KapanisiOnayla())
                _kapanis.Cancel(); // Arka plandaki hazırlık dursun
            else
            {
                e.Cancel = true;
                _kaydedipKapat = false;
            }
        };

        Shown += (_, _) => Olcum.Isaretle("pencere");
        Load += async (_, _) =>
        {
            Olcum.Isaretle("load");
            Olcum.DonmaIzleyicisiniBaslat(this);
            await GosterAsync(EkranTuru.AnaEkran);
            Olcum.Isaretle("anaekran");

            // Ana ekran açıldı: diğer ekranlar uygulama boştayken teker teker hazırlanır (ilk tıklamada beklenmesin).
            if (!_kapanis.IsCancellationRequested)
                HazirlikGorevi = _ekranlar.ArkaPlandaHazirlaAsync(
                    [EkranTuru.Takvim, EkranTuru.Hastalar, EkranTuru.Muayene, EkranTuru.Asilar, EkranTuru.Faturalar, EkranTuru.Istatistikler, EkranTuru.KlinikTanimlari], _kapanis.Token);

            if (Olcum.Etkin)
                await OlcumSenaryosu.CalistirAsync(this);
        };
    }

    /// <summary>Pencere oluşunca başlık çubuğu tasarımdaki koyu laciverte boyanır.</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        PencereBasligi.Boya(Handle, Tema.Lacivert, Color.White);
    }

    /// <summary>Ekran çözünürlüğü değişince (ör. projeksiyon takılınca) pencere yeni ekrana sığdırılır.</summary>
    protected override void WndProc(ref Message m)
    {
        const int WM_DISPLAYCHANGE = 0x007E;
        base.WndProc(ref m);
        if (m.Msg == WM_DISPLAYCHANGE && IsHandleCreated)
            BeginInvoke(() =>
            {
                EnKucukBoyutuGuncelle();
                if (WindowState == FormWindowState.Normal)
                    Bounds = PencereBoyutu.Sigdir(Bounds, Screen.FromControl(this).WorkingArea);
            });
    }

    private void EnKucukBoyutuGuncelle()
        => MinimumSize = PencereBoyutu.Sigdir(PencereBoyutu.TasarimEnKucuk, Screen.FromControl(this).WorkingArea.Size);

    /// <summary>Kaydedilmemiş yazıları kaydeder; geçersiz değer varsa sorar. Kullanıcı vazgeçerse o ekran açık kalır.</summary>
    private async Task KaydedipKapatAsync()
    {
        _kapanisSuruyor = true;
        try
        {
            foreach (var (tur, ekran) in _ekranlar.KaydedilmemisEkranlar())
            {
                if (await ekran.AyrilabilirMiAsync(yazilarKaybolur: true))
                    continue;
                if (_ekranlar.Gecerli != tur)
                    await GosterAsync(tur);
                return;
            }
            _kaydedipKapat = true; // Kalanlar soruldu; ikinci kapanışta yeniden sorulmaz
            Close();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _kapanisSuruyor = false;
        }
    }

    /// <summary>
    /// Kapanmadan önce ekranlara kaybolacak yazı olup olmadığı sorulur. Varsa kullanıcı onaylamadan pencere kapanmaz;
    /// "Hayır" derse o yazının bulunduğu ekran açılır, böylece metni hemen onaylayabilir.
    /// </summary>
    private bool KapanisiOnayla()
    {
        foreach (var (tur, uyari) in _ekranlar.KapanisUyarilari())
        {
            if (Arayuz.Onayla(this, uyari + "\n\nYine de kapatılsın mı?"))
                continue;
            if (_ekranlar.Gecerli != tur)
                _ = GosterAsync(tur);
            return false;
        }
        return true;
    }

    /// <summary>
    /// Giriş ekranı olmadığı için varsayılan hekimin (ilk kaydedilen) baş harfleri gösterilir (ör. Ahmet Kaya → "AK").
    /// Hekim arka planda okunur; açılış bunu beklemez.
    /// </summary>
    private async Task HekimAvatariniAyarlaAsync()
    {
        try
        {
            var hekim = await Task.Run(() => new VeterinerServisi().VarsayilanHekim());
            if (hekim is null || IsDisposed)
                return;
            _avatar.Image?.Dispose();
            _avatar.Image = Simgeler.Avatar(BasHarfler(hekim.AdSoyad), 36);
            _avatarIpucu.SetToolTip(_avatar, hekim.GosterimAdi());
        }
        catch (Exception)
        {
            // Avatar süs amaçlıdır; veritabanı hatası zaten açılışta gösterilir.
        }
    }

    internal static string BasHarfler(string adSoyad)
        => string.Concat(adSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0], new System.Globalization.CultureInfo("tr-TR"))));

    /// <summary>Ana ekrandan sonra diğer ekranları arka planda hazırlayan iş (ölçüm senaryosu bitmesini bekler).</summary>
    internal Task HazirlikGorevi { get; private set; } = Task.CompletedTask;

    /// <summary>Şu an görünen ekran ve menüde seçili öğenin ekranı (deneme senaryosu tutarlılığı kontrol eder).</summary>
    internal (EkranTuru? Gecerli, EkranTuru? MenudeSecili, int GorunenEkranSayisi) EkranDurumu()
        => (_ekranlar.Gecerli,
            _menu.SelectedElement is { } secili && _menuEkranlari.TryGetValue(secili, out var tur) ? tur : null,
            _icerik.Controls.Cast<Control>().Count(c => c.Visible));

    /// <summary>Açılmış bir ekran (ölçüm senaryosu ana ekranın yapay zeka özetini bekleyebilsin diye).</summary>
    internal EkranTemeli? Ekran(EkranTuru tur) => _ekranlar.Getir(tur);

    /// <summary>Ana ekranı verisiz olarak önceden kurar (açılışta veritabanı hazırlanırken çağrılır).</summary>
    internal void AnaEkraniKur() => _ekranlar.Kur(EkranTuru.AnaEkran);

    /// <summary>Başka ekranlar da (ör. ana ekrandaki "Muayeneyi başlat") ekran değiştirmek için bunu çağırır.</summary>
    /// <returns>Kullanıcı şu anki ekranda kalmayı seçtiyse (geçersiz değer uyarısı) false.</returns>
    public async Task<bool> GosterAsync(EkranTuru tur)
    {
        try
        {
            if (await _ekranlar.GosterAsync(tur))
                return true;
            MenuSeciminiGuncelle(); // Ekran değişmedi: tıklanan menü öğesi seçili kalmasın
            return false;
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
            return _ekranlar.Gecerli == tur;
        }
    }

    /// <summary>
    /// Takvime geçer ve yeni randevu formunu açar (ana ekrandaki "+ Yeni randevu", hasta kartındaki "Randevu ver").
    /// <paramref name="hayvanId"/> verilirse o hasta formda seçili gelir.
    /// </summary>
    public async Task RandevuVerAsync(int? hayvanId = null)
    {
        if (!await GosterAsync(EkranTuru.Takvim))
            return;
        Refresh(); // Form açılmadan önce takvim çizilsin (arkada eski ekran görünmesin)
        if (_ekranlar.Getir(EkranTuru.Takvim) is TakvimEkrani takvim)
            await takvim.YeniRandevuAsync(hayvanId);
    }

    /// <summary>
    /// Muayene ekranına geçer ve muayeneyi açar: <paramref name="randevuId"/> verilirse o randevunun muayenesi
    /// (randevu "Muayenede" olur), <paramref name="hayvanId"/> verilirse hastanın bugünkü randevusu ya da acil muayene.
    /// </summary>
    public async Task MuayeneAcAsync(int? randevuId = null, int? hayvanId = null)
    {
        if (!await GosterAsync(EkranTuru.Muayene))
            return;
        if (_ekranlar.Getir(EkranTuru.Muayene) is not MuayeneEkrani muayene)
            return;
        if (randevuId is not null)
            await muayene.RandevudanAcAsync(randevuId.Value);
        else if (hayvanId is not null)
            await muayene.HastaIcinAcAsync(hayvanId.Value);
    }

    /// <summary>
    /// Faturalar ekranına geçer ve faturayı seçili açar (muayene ekranındaki "Faturaya git").
    /// Seçim ekran gösterilmeden önce yapılır; böylece veri tek seferde, doğru faturayla okunur.
    /// </summary>
    public async Task FaturayiAcAsync(int faturaId)
    {
        _ekranlar.Kur(EkranTuru.Faturalar);
        if (_ekranlar.Getir(EkranTuru.Faturalar) is FaturalarEkrani faturalar)
            faturalar.FaturayiSec(faturaId);
        await GosterAsync(EkranTuru.Faturalar);
    }

    /// <summary>
    /// Aşılar ekranını yalnızca geciken ve yaklaşan aşılar görünecek şekilde açar (ana ekrandaki "Hatırlatma hazırla").
    /// </summary>
    public async Task HatirlatilacaklariAcAsync()
    {
        _ekranlar.Kur(EkranTuru.Asilar);
        if (_ekranlar.Getir(EkranTuru.Asilar) is AsilarEkrani asilar)
            asilar.HatirlatilacaklariSuz();
        await GosterAsync(EkranTuru.Asilar);
    }

    /// <summary>Hastalar ekranına geçip hastanın kartını açar (muayene ekranındaki "Tüm geçmiş").</summary>
    public async Task HastaKartiniAcAsync(int hayvanId)
    {
        if (!await GosterAsync(EkranTuru.Hastalar))
            return;
        if (_ekranlar.Getir(EkranTuru.Hastalar) is HastalarEkrani hastalar)
            await hastalar.KartiAcAsync(hayvanId);
    }

    /// <summary>
    /// Menüde görünen ekranın simgesi seçili olur. Ekran değişir değişmez (veri yüklenmesini beklemeden) çağrılır;
    /// böylece hızlı geçişlerde geç biten eski bir yükleme menü seçimini geri almaz.
    /// </summary>
    private void MenuSeciminiGuncelle()
    {
        if (_ekranlar.Gecerli is not { } tur)
            return;
        _menu.SelectedElement = _menuEkranlari.First(m => m.Value == tur).Key;
        _menu.Refresh(); // Mor seçim kutusu yeni öğeye taşınsın
    }

    private AccordionControl MenuOlustur()
    {
        // Standart görünümde, sabit 84 px genişlikte, yalnızca simgeli menü (ekran adları ipucu olarak görünür).
        // Aç/kapa düğmesi yoktur; öğeler elle çizildiği için seçim kutusu tasarımdaki gibi yuvarlak köşeli olur.
        var menu = new AccordionControl
        {
            Dock = DockStyle.Left,
            Width = MenuGenisligi,
            ViewType = AccordionControlViewType.Standard,
            AllowItemSelection = true,
            ShowToolTips = true,
            ItemHeight = 60,
            ScrollBarMode = ScrollBarMode.Hidden,
        };
        menu.Padding = new Padding(0, 12, 0, 0);
        // Simge ortalansın: girinti = (menü genişliği - simge genişliği) / 2
        menu.QueryElementIndent += (_, e) => e.Indent = (MenuGenisligi - SimgeBoyutu) / 2;

        menu.Appearance.AccordionControl.BackColor = Tema.Lacivert;
        menu.Appearance.Item.Normal.ForeColor = Tema.SolukBeyaz;

        // Seçili öğe tasarımdaki gibi yuvarlak köşeli mor kutu; öğelerin arka planı elle çizilir.
        menu.CustomDrawElement += MenuOgesiniCiz;

        MenuOgesiEkle(menu, EkranTuru.AnaEkran, "Ana ekran", Simgeler.AnaEkran);
        MenuOgesiEkle(menu, EkranTuru.Hastalar, "Hastalar", Simgeler.Hastalar);
        MenuOgesiEkle(menu, EkranTuru.Takvim, "Randevu takvimi", Simgeler.Takvim);
        MenuOgesiEkle(menu, EkranTuru.Muayene, "Muayene", Simgeler.Muayene);
        MenuOgesiEkle(menu, EkranTuru.Asilar, "Aşılar ve hatırlatmalar", Simgeler.Asilar);
        MenuOgesiEkle(menu, EkranTuru.Faturalar, "Faturalar", Simgeler.Faturalar);
        MenuOgesiEkle(menu, EkranTuru.Istatistikler, "İstatistikler", Simgeler.Istatistikler);
        MenuOgesiEkle(menu, EkranTuru.KlinikTanimlari, "Klinik tanımları", Simgeler.Ayarlar);

        // En altta hekimin baş harfleri (sarı avatar): menünün altına yapışan küçük bir panel.
        menu.Controls.Add(_avatar);

        menu.ElementClick += async (_, e) =>
        {
            if (!_menuEkranlari.TryGetValue(e.Element, out var tur))
                return;
            if (tur != _ekranlar.Gecerli)
            {
                var gecis = GosterAsync(tur);
                _sonMenuGecisi = Environment.TickCount64;
                await gecis;
            }
            else if (Environment.TickCount64 - _sonMenuGecisi > SystemInformation.DoubleClickTime // Çift tıklamanın ikinci basışı sayılmaz
                     && _ekranlar.Getir(tur) is { } ekran)
                await ekran.MenudenTekrarSecildiAsync();
        };
        return menu;
    }

    /// <summary>
    /// Menü öğesini çizer: seçiliyse simgenin çevresine yuvarlak köşeli mor kutu, fare üzerindeyse hafif açık kutu.
    /// Simgenin kendisini DevExpress çizer (e.DrawImage).
    /// </summary>
    private void MenuOgesiniCiz(object? sender, CustomDrawElementEventArgs e)
    {
        if (e.Element.Style != ElementStyle.Item)
            return;

        var kutu = KareKutu(e.ObjectInfo.HeaderBounds, e.ObjectInfo.ImageBounds, kenar: 52);
        Color? renk = e.Element == _menu.SelectedElement ? Tema.Mor
                    : e.ObjectInfo.State == DevExpress.Utils.Drawing.ObjectState.Hot ? ControlPaint.Light(Tema.Lacivert, 0.35f)
                    : null;
        if (renk is not null)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var yol = YuvarlakDikdortgen(kutu, yaricap: 12);
            using var firca = new SolidBrush(renk.Value);
            e.Graphics.FillPath(firca, yol);
        }
        e.DrawImage();
        e.Handled = true;
    }

    /// <summary>Simgeyi ortalayan, öğe yüksekliğine sığan kare kutu.</summary>
    private static Rectangle KareKutu(Rectangle oge, Rectangle simge, int kenar)
    {
        kenar = Math.Min(kenar, oge.Height - 4);
        var merkez = new Point(simge.X + simge.Width / 2, oge.Y + oge.Height / 2);
        return new Rectangle(merkez.X - kenar / 2, merkez.Y - kenar / 2, kenar, kenar);
    }

    private static System.Drawing.Drawing2D.GraphicsPath YuvarlakDikdortgen(Rectangle r, int yaricap)
    {
        int d = yaricap * 2;
        var yol = new System.Drawing.Drawing2D.GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    private void MenuOgesiEkle(AccordionControl menu, EkranTuru tur, string ad, SvgImage simge)
    {
        // Metin boş: menü yalnızca simge gösterir; ekranın adı fareyle üzerine gelince ipucu olarak çıkar.
        // (Hint yalnızca kesilen yazılarda görünür; bu yüzden her öğeye ayrıca SuperTip ipucu verilir.)
        var ipucu = new SuperToolTip();
        ipucu.Items.AddTitle(ad);
        var oge = new AccordionControlElement(ElementStyle.Item) { Text = string.Empty, Hint = ad, SuperTip = ipucu };
        oge.ImageOptions.SvgImage = simge;
        oge.ImageOptions.SvgImageSize = new Size(SimgeBoyutu, SimgeBoyutu);
        menu.Elements.Add(oge);
        _menuEkranlari[oge] = tur;
    }
}
