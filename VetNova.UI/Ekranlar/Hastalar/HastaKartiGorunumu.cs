using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Hasta kartı ("B" tasarımı, docs/tasarim/3-hasta-karti.webp): üstte "Hastalar › Ad" ve işlem butonları;
/// mor profil kartı ile kilo / son ziyaret / toplam ziyaret kartları; solda sahip bilgileri ve yapay zeka hasta özeti;
/// sağda sekmeler: önceki ziyaretler (ayrıntılı kartlar), aşılar ve faturalar.
/// </summary>
public class HastaKartiGorunumu : XtraUserControl
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    /// <summary>
    /// Yapay zeka özetleri oturum boyunca saklanır (aynı hastaya dönünce yeniden beklenmez).
    /// Anahtar hastanın kayıt durumunu da içerir: yeni ziyaret, aşı veya alerji eklenirse özet yeniden hazırlanır.
    /// </summary>
    private static readonly Dictionary<string, (string Metin, DateTime Zaman, string Kaynak)> OzetOnbellegi = new();

    private Hayvan? _hayvan;
    private CancellationTokenSource? _ozetIptal;

    // Üst çubuk
    private readonly LabelControl _geri = Etiket("Hastalar  ›", 11f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly LabelControl _baslik = Etiket(string.Empty, 15f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly SimpleButton _sil = TehlikeDugmesi("Sil");
    private readonly SimpleButton _duzenle = IkincilDugme("Düzenle", 100);
    private readonly SimpleButton _randevuVer = AcikDugme("Randevu ver", 124);
    private readonly SimpleButton _muayeneBaslat = AnaDugme("Muayene başlat");

    // Kartlar
    private readonly ProfilKarti _profil = new();
    private readonly BilgiKarti _kilo = new("Kilo", Tema.Nane, koyuYazi: true);
    private readonly BilgiKarti _sonZiyaret = new("Son ziyaret", Tema.Sari, koyuYazi: true);
    private readonly BilgiKarti _toplamZiyaret = new("Toplam ziyaret", Color.White, koyuYazi: true);

    // Sahip kartı
    private readonly PictureBox _sahipAvatar = new() { SizeMode = PictureBoxSizeMode.CenterImage, Width = 44, Dock = DockStyle.Left, BackColor = Color.White };
    private readonly LabelControl _sahipAdi = Etiket(string.Empty, 11.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _sahipAlt = Etiket(string.Empty, 9f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly LabelControl _telefon = Deger(), _eposta = Deger(), _adres = Deger();
    private readonly FlowLayoutPanel _digerHayvanlar = new() { Dock = DockStyle.Fill, BackColor = Color.White, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 2, 0, 0) };
    private readonly LabelControl _sahipDuzenle = Baglanti("Düzenle", Tema.Mor);
    private readonly LabelControl _sahipSil = Baglanti("Sil", Tema.Mercan);

    // Hasta özeti (yapay zeka)
    private readonly LabelControl _ozetMetni = Etiket(string.Empty, 10.5f, FontStyle.Regular, Color.White);
    private readonly LabelControl _ozetDurumu = Etiket(string.Empty, 8.5f, FontStyle.Regular, Tema.SolukBeyaz);
    private readonly SimpleButton _ozetYenile = new() { Text = "↻", ToolTip = "Hasta özetini yeniden hazırla" };

    // Sekmeler
    private readonly XtraTabControl _sekmeler = new() { Dock = DockStyle.Fill };
    private readonly XtraScrollableControl _ziyaretler = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly LabelControl _ziyaretYok = Etiket("Henüz ziyaret kaydı yok.", 10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly GridControl _asiTablosu = new() { Dock = DockStyle.Fill };
    private readonly GridControl _faturaTablosu = new() { Dock = DockStyle.Fill };
    private readonly GridView _asiGorunumu, _faturaGorunumu;

    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Tema.Zemin };
    private readonly TableLayoutPanel _solSutun = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Tema.Zemin, Margin = new Padding(0, 0, 14, 0) };

    public HastaKartiGorunumu()
    {
        Dock = DockStyle.Fill;
        BackColor = Tema.Zemin;
        _asiGorunumu = new GridView(_asiTablosu);
        _faturaGorunumu = new GridView(_faturaTablosu);

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstCubukOlustur(), 0, 0);
        _kok.Controls.Add(KartlariOlustur(), 0, 1);
        _kok.Controls.Add(GovdeOlustur(), 0, 2);
        Controls.Add(_kok);

        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    /// <summary>"Hastalar ›" bağlantısına tıklanınca veya hasta silinince listeye dönülür.</summary>
    public event EventHandler? ListeyeDonIstendi;

    /// <summary>Sahibin diğer hayvanlarından birine tıklanınca o hastanın kartı açılır.</summary>
    public event Action<int>? HastaIstendi;

    public int? HayvanId => _hayvan?.Id;

    /// <summary>Kart göründükten sonra çağrılır: odak "Sil" butonunda kalmasın (yanlışlıkla Enter'a basılırsa silme sorulmasın).</summary>
    public void OdagiAyarla() => _sekmeler.Focus();

    /// <summary>Hastanın tüm bilgilerini veritabanından okuyup kartı doldurur.</summary>
    public async Task YukleAsync(int hayvanId)
    {
        var hayvan = await Task.Run(() => new HayvanServisi().HastaKartiGetir(hayvanId));
        _hayvan = hayvan;
        var bilgi = new HastaKartiBilgileri(hayvan);

        _baslik.Text = hayvan.Ad;
        _profil.Guncelle(bilgi);
        _kilo.Guncelle(bilgi.KiloMetni, hayvan.Kilo is null ? "Kilo girilmemiş" : "Son kayıtlı ağırlık");
        _sonZiyaret.Guncelle(bilgi.SonZiyaretMetni, bilgi.SonZiyaretAciklamasi);
        _toplamZiyaret.Guncelle(bilgi.ZiyaretSayisi.ToString(),
            bilgi.IlkZiyaret is { } ilk ? HastaKartiBilgileri.YildanBeri(ilk.Year) : "Henüz ziyaret yok");

        SahibiDoldur(hayvan);
        ZiyaretleriDoldur(hayvan);
        AsilariDoldur(hayvan);
        FaturalariDoldur(hayvan);
        _sekmeler.SelectedTabPageIndex = 0;

        _ = HastaOzetiniGosterAsync(bilgi, yenidenHazirla: false); // Beklenmez: kart hemen kullanılabilir
    }

    // ---------------- Üst çubuk ----------------

    private Control UstCubukOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _geri.Cursor = Cursors.Hand;
        _geri.Anchor = AnchorStyles.Left;
        _geri.Margin = new Padding(0, 0, 8, 0);
        _geri.Click += (_, _) => ListeyeDonIstendi?.Invoke(this, EventArgs.Empty);
        _geri.MouseEnter += (_, _) => _geri.Appearance.ForeColor = Tema.Mor;
        _geri.MouseLeave += (_, _) => _geri.Appearance.ForeColor = Tema.GriMetin;
        _baslik.Anchor = AnchorStyles.Left;

        foreach (var dugme in new[] { _sil, _duzenle, _randevuVer, _muayeneBaslat })
        {
            dugme.Anchor = AnchorStyles.Right;
            dugme.Margin = new Padding(8, 0, 0, 0);
        }
        _sil.Click += async (_, _) => await HayvaniSilAsync();
        _duzenle.Click += async (_, _) => await HayvaniDuzenleAsync();
        _randevuVer.Click += async (_, _) =>
        {
            if (FindForm() is AnaPencere pencere)
                await pencere.RandevuVerAsync(HayvanId); // Takvimde form bu hasta seçili açılır
        };
        _muayeneBaslat.Click += async (_, _) =>
        {
            if (HayvanId is { } id && FindForm() is AnaPencere pencere)
                await pencere.MuayeneAcAsync(hayvanId: id); // Bugünkü randevusu varsa o, yoksa acil muayene
        };

        satir.Controls.Add(_geri, 0, 0);
        satir.Controls.Add(_baslik, 1, 0);
        satir.Controls.Add(_sil, 2, 0);
        satir.Controls.Add(_duzenle, 3, 0);
        satir.Controls.Add(_randevuVer, 4, 0);
        satir.Controls.Add(_muayeneBaslat, 5, 0);
        return satir;
    }

    // ---------------- Kartlar ----------------

    private Control KartlariOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0, 0, 0, 12) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        foreach (var (kart, sutun) in new Control[] { _profil, _kilo, _sonZiyaret, _toplamZiyaret }.Select((k, i) => (k, i)))
        {
            kart.Dock = DockStyle.Fill;
            kart.Margin = new Padding(sutun == 0 ? 0 : 7, 0, sutun == 3 ? 0 : 7, 0);
            satir.Controls.Add(kart, sutun, 0);
        }
        return satir;
    }

    // ---------------- Gövde ----------------

    private Control GovdeOlustur()
    {
        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69));

        _solSutun.RowStyles.Add(new RowStyle(SizeType.Absolute, 226));
        _solSutun.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _solSutun.Controls.Add(SahipKartiOlustur(), 0, 0);
        _solSutun.Controls.Add(OzetPaneliOlustur(), 0, 1);

        govde.Controls.Add(_solSutun, 0, 0);
        govde.Controls.Add(SekmeleriOlustur(), 1, 0);
        return govde;
    }

    // ---------------- Sahip kartı ----------------

    private Control SahipKartiOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 7) };
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, BackColor = Color.White, Margin = new Padding(0) };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tablo.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        tablo.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        tablo.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
        tablo.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
        tablo.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
        tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. satır: "SAHİBİ" ve sağda Düzenle / Sil bağlantıları
        var ust = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0) };
        var baslik = Etiket("SAHİBİ", 8.5f, FontStyle.Bold, Tema.GriMetin, tekSatir: true);
        baslik.Dock = DockStyle.Left;
        var baglantilar = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, BackColor = Color.White, WrapContents = false, Margin = new Padding(0) };
        _sahipDuzenle.Margin = new Padding(0, 0, 12, 0);
        _sahipSil.Margin = new Padding(0);
        baglantilar.Controls.Add(_sahipDuzenle);
        baglantilar.Controls.Add(_sahipSil);
        _sahipDuzenle.Click += async (_, _) => await SahibiDuzenleAsync();
        _sahipSil.Click += async (_, _) => await SahibiSilAsync();
        ust.Controls.Add(baslik);
        ust.Controls.Add(baglantilar);
        tablo.Controls.Add(ust, 0, 0);
        tablo.SetColumnSpan(ust, 2);

        // 2. satır: avatar + ad + "2024'ten beri müşteri"
        var kimlik = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 2, 0, 4) };
        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10, 2, 0, 0) };
        _sahipAdi.Dock = DockStyle.Top;
        _sahipAlt.Dock = DockStyle.Top;
        yazilar.Controls.Add(_sahipAlt);
        yazilar.Controls.Add(_sahipAdi);
        kimlik.Controls.Add(yazilar);
        kimlik.Controls.Add(_sahipAvatar);
        tablo.Controls.Add(kimlik, 0, 1);
        tablo.SetColumnSpan(kimlik, 2);

        SatirEkle(tablo, 2, "Telefon", _telefon);
        SatirEkle(tablo, 3, "E-posta", _eposta);
        SatirEkle(tablo, 4, "Adres", _adres);

        // Son satır: "Diğer hayvanları:" ve tıklanabilir hayvan etiketleri yan yana (iki sütunu birden kaplar).
        _digerHayvanlar.Margin = new Padding(0, 6, 0, 0);
        tablo.Controls.Add(_digerHayvanlar, 0, 5);
        tablo.SetColumnSpan(_digerHayvanlar, 2);

        kutu.Controls.Add(tablo);
        return kutu;
    }

    private static void SatirEkle(TableLayoutPanel tablo, int satir, string baslik, LabelControl deger)
    {
        var etiket = Etiket(baslik, 9f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
        etiket.Anchor = AnchorStyles.Left;
        deger.Dock = DockStyle.Fill;
        deger.Margin = new Padding(0, 3, 0, 0);
        tablo.Controls.Add(etiket, 0, satir);
        tablo.Controls.Add(deger, 1, satir);
    }

    private void SahibiDoldur(Hayvan hayvan)
    {
        var sahip = hayvan.Sahip;
        _sahipAvatar.Image?.Dispose();
        _sahipAvatar.Image = Simgeler.Avatar(AnaPencere.BasHarfler(sahip.AdSoyad), 38, AcikMor);
        _sahipAdi.Text = sahip.GosterimAdi();
        _sahipAlt.Text = $"{HastaKartiBilgileri.YildanBeri(sahip.OlusturmaTarihi.Year)} müşteri";
        _telefon.Text = sahip.Telefon ?? "—";
        _eposta.Text = sahip.Eposta ?? "—";
        _adres.Text = sahip.Adres ?? "—";

        foreach (var eski in _digerHayvanlar.Controls.Cast<Control>().ToList())
            eski.Dispose();
        _digerHayvanlar.Controls.Clear();
        var digerleri = sahip.Hayvanlar.Where(h => h.Id != hayvan.Id).OrderBy(h => h.Ad).ToList();
        var digerBaslik = Etiket(digerleri.Count == 0 ? "Başka hayvanı yok" : "Diğer hayvanları:", 9f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
        digerBaslik.Margin = new Padding(0, 3, 8, 0);
        _digerHayvanlar.Controls.Add(digerBaslik);
        foreach (var diger in digerleri)
        {
            var etiket = Etiket($" {diger.Ad} ", 9.5f, FontStyle.Bold, Tema.Mor, tekSatir: true);
            etiket.Appearance.BackColor = AcikMor;
            etiket.Appearance.Options.UseBackColor = true;
            etiket.Padding = new Padding(4, 2, 4, 2);
            etiket.Margin = new Padding(0, 0, 6, 0);
            etiket.Cursor = Cursors.Hand;
            etiket.ToolTip = $"{diger.Ad} ({diger.Tur.GorunenAd()}) — kartını aç";
            int id = diger.Id;
            etiket.Click += (_, _) => HastaIstendi?.Invoke(id);
            _digerHayvanlar.Controls.Add(etiket);
        }
    }

    // ---------------- Hasta özeti (yapay zeka) ----------------

    private Control OzetPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Tema.Lacivert) { Dock = DockStyle.Fill, Margin = new Padding(0, 7, 0, 0) };

        var baslik = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = Tema.Lacivert };
        var rozet = new Label { Text = "✦", ForeColor = Color.White, BackColor = Tema.Mor, Width = 26, Height = 26, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Left, Font = new Font("Segoe UI", 10f) };
        var ad = Etiket("  Hasta özeti", 11.5f, FontStyle.Bold, Color.White, tekSatir: true);
        ad.Dock = DockStyle.Left;
        ad.BackColor = Tema.Lacivert;
        var yz = Etiket("Yapay zeka  ", 8.5f, FontStyle.Regular, Tema.SolukBeyaz, tekSatir: true);
        yz.Dock = DockStyle.Right;
        yz.BackColor = Tema.Lacivert;
        _ozetYenile.Dock = DockStyle.Right;
        _ozetYenile.Width = 30;
        _ozetYenile.Appearance.BackColor = Color.FromArgb(60, 54, 104);
        _ozetYenile.Appearance.ForeColor = Color.White;
        _ozetYenile.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _ozetYenile.Click += async (_, _) =>
        {
            if (_hayvan is not null)
                await HastaOzetiniGosterAsync(new HastaKartiBilgileri(_hayvan), yenidenHazirla: true);
        };
        baslik.Controls.Add(ad);
        baslik.Controls.Add(rozet);
        baslik.Controls.Add(yz);
        baslik.Controls.Add(_ozetYenile);

        // Uzun özet kesilmez, panel içinde aşağı kaydırılır (küçük ekranlarda önemli).
        var kaydirma = new XtraScrollableControl { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Tema.Lacivert };
        kaydirma.Appearance.BackColor = Tema.Lacivert;
        kaydirma.Appearance.Options.UseBackColor = true;
        kaydirma.Resize += (_, _) => _ozetMetni.Width = kaydirma.ClientSize.Width - 6;
        _ozetMetni.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _ozetMetni.BackColor = Tema.Lacivert;
        _ozetMetni.Padding = new Padding(0, 10, 0, 0);
        _ozetMetni.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _ozetMetni.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        kaydirma.Controls.Add(_ozetMetni);

        _ozetDurumu.Dock = DockStyle.Bottom;
        _ozetDurumu.BackColor = Tema.Lacivert;
        _ozetDurumu.Padding = new Padding(0, 6, 0, 0);

        kutu.Controls.Add(kaydirma);
        kutu.Controls.Add(_ozetDurumu);
        kutu.Controls.Add(baslik);
        return kutu;
    }

    /// <summary>
    /// Önce kayıtlardan hazırlanan kısa özet hemen gösterilir; yapay zeka cevabı gelince onunla değiştirilir.
    /// Yapay zeka çalışmazsa hazır özet kalır ve nedeni altta yazılır. Başka hastaya geçilirse eski istek iptal edilir.
    /// Gizlilik: yapay zekaya sahibin adı, telefonu, e-postası, adresi ve mikroçip numarası gönderilmez (IstemSablonlari).
    /// </summary>
    private async Task HastaOzetiniGosterAsync(HastaKartiBilgileri bilgi, bool yenidenHazirla)
    {
        var hayvan = bilgi.Hayvan;
        var anahtar = $"{hayvan.Id}|{bilgi.ZiyaretSayisi}|{hayvan.AsiKayitlari.Count}|{hayvan.Alerjiler}|{hayvan.Kilo}";
        if (!yenidenHazirla && OzetOnbellegi.TryGetValue(anahtar, out var saklanan))
        {
            _ozetMetni.Text = saklanan.Metin;
            _ozetDurumu.Text = $"Hazırlandı: {saklanan.Zaman:HH:mm}{Arayuz.KaynakYazisi(saklanan.Kaynak)}";
            return;
        }

        _ozetIptal?.Cancel();
        var iptal = _ozetIptal = new CancellationTokenSource();
        _ozetMetni.Text = bilgi.HazirOzet();
        _ozetDurumu.Text = "Yapay zeka özeti hazırlıyor…";
        _ozetYenile.Enabled = false;
        try
        {
            var (metin, kaynak) = await Task.Run(() => new YapayZekaAsistani().HastaOzetiAsync(hayvan.Id, iptal.Token), iptal.Token);
            if (iptal.IsCancellationRequested || _hayvan?.Id != hayvan.Id)
                return;
            OzetOnbellegi[anahtar] = (metin, DateTime.Now, kaynak);
            _ozetMetni.Text = metin;
            _ozetDurumu.Text = $"Hazırlandı: {DateTime.Now:HH:mm}{Arayuz.KaynakYazisi(kaynak)}";
        }
        catch (OperationCanceledException)
        {
            // Başka hastaya geçildi; eski özet artık gerekmiyor.
        }
        catch (Exception hata)
        {
            HataGunlugu.Yaz(hata);
            if (_hayvan?.Id == hayvan.Id)
                _ozetDurumu.Text = "Yapay zeka şu an kullanılamıyor; kayıtlardan hazırlanan özet gösteriliyor.";
        }
        finally
        {
            if (_ozetIptal == iptal)
                _ozetYenile.Enabled = true;
        }
    }

    // ---------------- Sekmeler ----------------

    private Control SekmeleriOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(14, 10, 14, 14) };
        _sekmeler.AppearancePage.Header.Font = new Font("Segoe UI Semibold", 10f);
        _sekmeler.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _sekmeler.BorderStylePage = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        var ziyaretSayfasi = new XtraTabPage { Text = "Önceki ziyaretler", Padding = new Padding(0, 10, 0, 0) };
        _ziyaretler.Appearance.BackColor = Color.White;
        _ziyaretler.Appearance.Options.UseBackColor = true;
        _ziyaretler.Resize += (_, _) => ZiyaretleriYerlestir();
        _ziyaretYok.Location = new Point(4, 8);
        ziyaretSayfasi.Controls.Add(_ziyaretler);

        var asiSayfasi = new XtraTabPage { Text = "Aşılar" };
        TabloHazirla(_asiTablosu, _asiGorunumu,
            Sutun(nameof(AsiSatiri.Asi), "Aşı / uygulama", 170),
            Sutun(nameof(AsiSatiri.Uygulama), "Uygulama", 95, "dd.MM.yyyy"),
            Sutun(nameof(AsiSatiri.Sonraki), "Sonraki doz", 95, "dd.MM.yyyy"),
            Sutun(nameof(AsiSatiri.Durum), "Durum", 130),
            Sutun(nameof(AsiSatiri.Hekim), "Hekim", 130));
        _asiGorunumu.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName == nameof(AsiSatiri.Durum) && _asiGorunumu.GetRow(e.RowHandle) is AsiSatiri s)
                DurumEtiketiCiz(e, s.Durum, s.Renk);
        };
        asiSayfasi.Controls.Add(_asiTablosu);

        var faturaSayfasi = new XtraTabPage { Text = "Faturalar" };
        TabloHazirla(_faturaTablosu, _faturaGorunumu,
            Sutun(nameof(FaturaSatiri.Tarih), "Tarih", 90, "dd.MM.yyyy"),
            Sutun(nameof(FaturaSatiri.Ziyaret), "Ziyaret", 190),
            Sutun(nameof(FaturaSatiri.Toplam), "Toplam", 80, "N0", " ₺"),
            Sutun(nameof(FaturaSatiri.Odenen), "Ödenen", 80, "N0", " ₺"),
            Sutun(nameof(FaturaSatiri.Kalan), "Kalan", 80, "N0", " ₺"),
            Sutun(nameof(FaturaSatiri.Durum), "Durum", 110));
        _faturaGorunumu.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName == nameof(FaturaSatiri.Durum) && _faturaGorunumu.GetRow(e.RowHandle) is FaturaSatiri s)
                DurumEtiketiCiz(e, s.Durum, s.Renk);
        };
        faturaSayfasi.Controls.Add(_faturaTablosu);

        _sekmeler.TabPages.AddRange(new[] { ziyaretSayfasi, asiSayfasi, faturaSayfasi });
        kutu.Controls.Add(_sekmeler);
        return kutu;
    }

    private void ZiyaretleriDoldur(Hayvan hayvan)
    {
        _ziyaretler.SuspendLayout();
        foreach (Control eski in _ziyaretler.Controls.Cast<Control>().ToList())
        {
            _ziyaretler.Controls.Remove(eski);
            if (eski != _ziyaretYok)
                eski.Dispose();
        }
        foreach (var muayene in hayvan.Muayeneler.OrderByDescending(m => m.Tarih))
            _ziyaretler.Controls.Add(new ZiyaretKarti(muayene));
        if (hayvan.Muayeneler.Count == 0)
            _ziyaretler.Controls.Add(_ziyaretYok);
        _ziyaretler.ResumeLayout();
        _ziyaretler.AutoScrollPosition = Point.Empty;
        ZiyaretleriYerlestir();
    }

    /// <summary>Ziyaret kartlarını alt alta dizer; her kartın yüksekliği kendi metnine göre hesaplanır.</summary>
    private void ZiyaretleriYerlestir()
    {
        var kartlar = _ziyaretler.Controls.OfType<ZiyaretKarti>().ToList();
        if (kartlar.Count == 0)
            return;
        // Kaydırma çubuğu için yer bırakılır; böylece çubuk çıkınca kartlar yeniden kırılmaz.
        int genislik = Math.Max(200, _ziyaretler.Width - SystemInformation.VerticalScrollBarWidth - 4);
        int y = _ziyaretler.AutoScrollPosition.Y;
        _ziyaretler.SuspendLayout();
        foreach (var kart in kartlar)
        {
            int h = kart.YukseklikHesapla(genislik);
            kart.SetBounds(0, y, genislik, h);
            y += h + 10;
        }
        _ziyaretler.ResumeLayout();
    }

    private void AsilariDoldur(Hayvan hayvan)
    {
        var bugun = DateTime.Today;
        // Her aşının en son kaydı durumunu gösterir; daha eski dozlar "Yenilendi" olarak listelenir.
        var sonKayitlar = AsiDurumKurali.EnSonKayitlar(hayvan.AsiKayitlari).ToHashSet();
        _asiTablosu.DataSource = hayvan.AsiKayitlari
            .OrderByDescending(a => a.UygulamaTarihi)
            .Select(a =>
            {
                int? kalan = AsiDurumKurali.KalanGun(a, bugun);
                var (durum, renk) = !sonKayitlar.Contains(a) ? ("Yenilendi", DurumRengi.Gri)
                    : kalan is null ? ("Tek doz", DurumRengi.Gri)
                    : AsiDurumKurali.Hesapla(a, bugun) switch
                    {
                        AsiDurumu.Gecikti => ($"{-kalan} gün gecikti", DurumRengi.Kirmizi),
                        AsiDurumu.Yaklasiyor => (kalan == 0 ? "Bugün" : $"{kalan} gün kaldı", DurumRengi.Sari),
                        _ => ("Güncel", DurumRengi.Yesil),
                    };
                return new AsiSatiri(a.Asi?.Ad ?? "?", a.UygulamaTarihi, a.SonrakiTarih, durum, renk, a.Veteriner?.GosterimAdi() ?? "—");
            })
            .ToList();
    }

    private void FaturalariDoldur(Hayvan hayvan)
    {
        _faturaTablosu.DataSource = hayvan.Muayeneler
            .Where(m => m.Fatura is not null)
            .OrderByDescending(m => m.Tarih)
            .Select(m =>
            {
                var f = m.Fatura!;
                var (durum, renk) = f.Durum switch
                {
                    FaturaDurumu.Odendi => ("Ödendi", DurumRengi.Yesil),
                    FaturaDurumu.KismenOdendi => ("Kısmen ödendi", DurumRengi.Sari),
                    _ => ("Ödenmedi", DurumRengi.Kirmizi),
                };
                return new FaturaSatiri(f.Tarih, m.Sikayet ?? "Muayene", f.Toplam, f.Odenen, f.Kalan, durum, renk);
            })
            .ToList();
    }

    private static void TabloHazirla(GridControl tablo, GridView gorunum, params GridColumn[] sutunlar)
    {
        tablo.MainView = gorunum;
        tablo.ViewCollection.Add(gorunum);
        TabloyuBicimle(gorunum);
        gorunum.RowHeight = 38;
        gorunum.Columns.AddRange(sutunlar);
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik, string? bicim = null, string? sonek = null)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 60 };
        if (bicim is not null)
        {
            bool tarih = bicim.Contains("yy");
            sutun.DisplayFormat.FormatType = tarih ? FormatType.DateTime : FormatType.Numeric;
            sutun.DisplayFormat.FormatString = tarih ? bicim : "{0:" + bicim + "}" + sonek;
            sutun.DisplayFormat.Format = Turkce;
            if (!tarih)
            {
                sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
            }
        }
        return sutun;
    }

    private enum DurumRengi { Yesil, Sari, Kirmizi, Gri }

    private static void DurumEtiketiCiz(DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e, string metin, DurumRengi renk)
    {
        var (zemin, yazi) = renk switch
        {
            DurumRengi.Yesil => (Color.FromArgb(221, 247, 240), Color.FromArgb(16, 135, 107)),
            DurumRengi.Sari => (Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
            DurumRengi.Kirmizi => (Color.FromArgb(253, 228, 224), Tema.Mercan),
            _ => (Color.FromArgb(240, 240, 242), Tema.GriMetin),
        };
        e.DefaultDraw(); // Satır zemini
        e.Graphics.FillRectangle(new SolidBrush(e.Appearance.BackColor.IsEmpty ? Color.White : e.Appearance.BackColor), e.Bounds);
        using var font = new Font("Segoe UI Semibold", 8.5f);
        int h = font.Height + 6;
        RozetCiz(e.Graphics, metin, font, new Point(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - h) / 2), zemin, yazi, h);
        e.Handled = true;
    }

    private sealed record AsiSatiri(string Asi, DateTime Uygulama, DateTime? Sonraki, string Durum, DurumRengi Renk, string Hekim);

    private sealed record FaturaSatiri(DateTime Tarih, string Ziyaret, decimal Toplam, decimal Odenen, decimal Kalan, string Durum, DurumRengi Renk);

    // ---------------- İşlemler ----------------

    private async Task HayvaniDuzenleAsync()
    {
        if (_hayvan is null)
            return;
        using var form = new HayvanFormu(_hayvan);
        if (form.ShowDialog(FindForm()) == DialogResult.OK)
            await YukleAsync(_hayvan.Id);
    }

    /// <summary>Muayenesi veya aşı kaydı olan hasta silinemez (HayvanServisi); bu durumda nedeni anlatan uyarı çıkar.</summary>
    private async Task HayvaniSilAsync()
    {
        if (_hayvan is null || !Onayla(FindForm(), $"{_hayvan.Ad} adlı hasta silinsin mi?\n\nBu işlem geri alınamaz."))
            return;
        try
        {
            int id = _hayvan.Id;
            await Task.Run(() => new HayvanServisi().Sil(id));
            ListeyeDonIstendi?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private async Task SahibiDuzenleAsync()
    {
        if (_hayvan is null)
            return;
        using var form = new SahipFormu(_hayvan.Sahip);
        if (form.ShowDialog(FindForm()) == DialogResult.OK)
            await YukleAsync(_hayvan.Id);
    }

    /// <summary>Hayvanı olan sahip silinemez (SahipServisi); kartı açık olan sahibin en az bir hayvanı olduğu için nedeni anlatılır.</summary>
    private async Task SahibiSilAsync()
    {
        if (_hayvan is null)
            return;
        var sahip = _hayvan.Sahip;
        if (!Onayla(FindForm(), $"{sahip.AdSoyad} adlı sahip silinsin mi?\n\nBu işlem geri alınamaz."))
            return;
        try
        {
            await Task.Run(() => new SahipServisi().Sil(sahip.Id));
            ListeyeDonIstendi?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private async Task GitAsync(EkranTuru tur)
    {
        if (FindForm() is AnaPencere pencere)
            await pencere.GosterAsync(tur);
    }

    // ---------------- Ölçekleme ----------------

    /// <summary>
    /// Projeksiyon boyutlarında (1280x720, 1366x768) kart yüksekliği, kenar boşlukları ve sahip kartı küçülür;
    /// ziyaret listesi kendi içinde kaydığı için hiçbir şey ekrandan taşmaz.
    /// </summary>
    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool kucuk = Height < 720;
        int kenar = kucuk ? 16 : 24;
        _kok.Padding = new Padding(kenar, kucuk ? 6 : 12, kenar, kenar);
        _kok.RowStyles[0].Height = kucuk ? 50 : 58;
        _kok.RowStyles[1].Height = Math.Clamp((int)(Height * 0.2), 112, 168);
        _solSutun.RowStyles[0].Height = kucuk ? 216 : 226;
        _ozetMetni.Appearance.Font = new Font("Segoe UI", kucuk ? 9.5f : 10.5f);
    }

    // ---------------- Yardımcılar ----------------

    private static LabelControl Deger()
    {
        var etiket = Etiket(string.Empty, 9.5f, FontStyle.Regular, Tema.KoyuMetin, tekSatir: true);
        etiket.AutoSizeMode = LabelAutoSizeMode.None;
        etiket.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        etiket.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        return etiket;
    }

    private static LabelControl Baglanti(string metin, Color renk)
    {
        var etiket = Etiket(metin, 9.5f, FontStyle.Bold, renk, tekSatir: true);
        etiket.Cursor = Cursors.Hand;
        return etiket;
    }
}
