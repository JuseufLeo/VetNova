using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Ana ekran ("B" tasarımı, docs/tasarim/1-ana-ekran.webp): selamlama ve arama, 4 renkli kart,
/// bugünün akışı tablosu, yapay zeka günün özeti ve haftalık hasta grafiği.
/// Pencere boyutuna göre ölçeklenir (projeksiyonda 1280x720'de de taşmadan görünür).
/// </summary>
public class AnaEkran : EkranTemeli
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    // Üst satır
    private readonly LabelControl _merhaba = Etiket(string.Empty, 20f, FontStyle.Bold, Tema.KoyuMetin);
    private readonly LabelControl _tarih = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin);
    private readonly TextEdit _arama = new();
    private readonly SimpleButton _yeniRandevu = AnaDugme("+  Yeni randevu");

    // Kartlar
    private readonly SiradakiHastaKarti _siradaki = new();
    private readonly SayiKarti _asiKarti = new(Tema.Mercan, koyuYazi: false, Simgeler.Asilar);
    private readonly SayiKarti _odemeKarti = new(Tema.Sari, koyuYazi: true, Simgeler.Faturalar);
    private readonly SayiKarti _hastaKarti = new(Tema.Nane, koyuYazi: true, Simgeler.Hastalar);

    // Bugünün akışı
    private readonly GridControl _tablo = new();
    private readonly GridView _gorunum;
    private readonly CheckButton _filtreTumu, _filtreBekleyen, _filtreBiten;
    private List<AkisSatiri> _akis = new();

    // Günün özeti (yapay zeka)
    private readonly LabelControl _ozetMetni = Etiket("Günün özeti hazırlanıyor…", 10.5f, FontStyle.Regular, Color.White);
    private readonly LabelControl _ozetDurumu = Etiket(string.Empty, 8.5f, FontStyle.Regular, Tema.SolukBeyaz);
    private readonly SimpleButton _ozetYenile = new() { Text = "↻", ToolTip = "Günün özetini yeniden hazırla" };
    private readonly SimpleButton _hatirlatmaGonder = AnaDugme("Hatırlatma gönder");
    private bool _ozetHazirlaniyor;

    // Haftalık grafik
    private readonly ChartControl _grafik = new();
    private readonly LabelControl _degisim = Etiket(string.Empty, 10f, FontStyle.Bold, Tema.Nane, tekSatir: true);

    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Tema.Zemin };
    private PanoOzeti? _pano;
    private TableLayoutPanel? _sagSutun;

    public AnaEkran()
    {
        Padding = new Padding(0);
        _gorunum = new GridView(_tablo);
        (_filtreTumu, _filtreBekleyen, _filtreBiten) = (FiltreDugmesi("Tümü", true), FiltreDugmesi("Bekleyen", false), FiltreDugmesi("Biten", false));

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(), 0, 0);
        _kok.Controls.Add(KartlariOlustur(), 0, 1);
        _kok.Controls.Add(GovdeOlustur(), 0, 2);
        Controls.Add(_kok);

        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    public override string Baslik => "Ana ekran";

    /// <summary>Ekrana her girişte sayılar ve tablo yenilenir; yapay zeka özeti ekranı bekletmeden arka planda gelir.</summary>
    public override async Task YenileAsync()
    {
        _pano = await Task.Run(() => new OzetServisi().PanoyuGetir());
        var hekim = await Task.Run(() => new VeterinerServisi().Listele().FirstOrDefault());

        _merhaba.Text = hekim is null ? "Merhaba" : $"Merhaba, {hekim.GosterimAdi()}";
        _tarih.Text = $"{DateTime.Today.ToString("dddd, d MMMM", Turkce)} · bugün {_pano.BugunkuRandevuSayisi} randevu";

        KartlariDoldur(_pano);
        _akis = _pano.BugununAkisi.Select(AkisSatiri.Olustur).ToList();
        TabloyuFiltrele();
        GrafigiDoldur(_pano);

        _ = GunOzetiniGosterAsync(yenidenHazirla: false); // Beklenmez: ekran hemen kullanılabilir
    }

    // ---------------- Üst satır ----------------

    private Control UstSatirOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        _merhaba.Dock = DockStyle.Top;
        _tarih.Dock = DockStyle.Top;
        yazilar.Controls.Add(_tarih);
        yazilar.Controls.Add(_merhaba);

        _arama.Properties.NullValuePrompt = "Bugünün akışında hasta, sahip veya neden ara";
        _arama.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _arama.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top; // Yatayda uzar, başlıkla aynı hizada
        _arama.Margin = new Padding(12, 4, 12, 0);
        _arama.EditValueChanged += (_, _) => TabloyuFiltrele();

        _yeniRandevu.Anchor = AnchorStyles.Right | AnchorStyles.Top; // Sabit boyut, başlıkla aynı hizada
        _yeniRandevu.Margin = new Padding(0, 2, 0, 0);
        _yeniRandevu.Click += async (_, _) => await GitAsync(EkranTuru.Takvim);

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(_arama, 1, 0);
        satir.Controls.Add(_yeniRandevu, 2, 0);
        return satir;
    }

    // ---------------- Kartlar ----------------

    private Control KartlariOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0, 4, 0, 8) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21));
        foreach (var (kart, sutun) in new Control[] { _siradaki, _asiKarti, _odemeKarti, _hastaKarti }.Select((k, i) => (k, i)))
        {
            kart.Dock = DockStyle.Fill;
            kart.Margin = new Padding(sutun == 0 ? 0 : 7, 0, sutun == 3 ? 0 : 7, 0);
            satir.Controls.Add(kart, sutun, 0);
        }
        _siradaki.MuayeneBaslatTiklandi += async (_, _) => await GitAsync(EkranTuru.Muayene);
        return satir;
    }

    private void KartlariDoldur(PanoOzeti pano)
    {
        var ilerleme = $"{pano.TamamlananRandevuSayisi}/{pano.BugunkuRandevuSayisi}";
        if (pano.SiradakiHasta is { Hayvan: not null } r)
        {
            var dakika = (int)Math.Round((r.Tarih - DateTime.Now).TotalMinutes);
            var ne = r.Durum == RandevuDurumu.Geldi ? "KLİNİKTE BEKLİYOR"
                   : dakika > 0 ? $"{dakika} DK SONRA"
                   : "GECİKTİ";
            var ayrinti = string.Join(" · ", new[] { r.Hayvan.Irk ?? r.Hayvan.Tur.GorunenAd(), r.Neden }.Where(p => !string.IsNullOrWhiteSpace(p)));
            var harfler = (r.Hayvan.Ad.Length >= 2 ? r.Hayvan.Ad[..2] : r.Hayvan.Ad).ToUpper(Turkce); // "Duman" → "DU"
            _siradaki.Guncelle($"SIRADAKİ HASTA · {r.Tarih:HH:mm} · {ne}", harfler, r.Hayvan.Ad, ayrinti, ilerleme);
        }
        else
        {
            _siradaki.HastaYok(ilerleme);
        }

        _asiKarti.Guncelle(pano.AsisiYaklasanSayisi.ToString(), "Aşısı yaklaşan",
            pano.AsisiGecikmisSayisi > 0 ? $"{pano.AsisiGecikmisSayisi} tanesi gecikmiş!" : "30 gün içinde");
        _odemeKarti.Guncelle($"{pano.BekleyenOdemeTutari.ToString("N0", Turkce)} ₺", "Bekleyen ödeme", $"{pano.BekleyenOdemeSayisi} fatura");
        _hastaKarti.Guncelle(pano.KayitliHastaSayisi.ToString(), "Kayıtlı hasta", $"Bu ay +{pano.BuAyYeniHastaSayisi} yeni");
    }

    // ---------------- Gövde: tablo + sağ sütun ----------------

    private Control GovdeOlustur()
    {
        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));

        var sag = _sagSutun = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Tema.Zemin, Margin = new Padding(14, 0, 0, 0) };
        sag.RowStyles.Add(new RowStyle(SizeType.Percent, 58)); // Yapay zeka metni okunabilsin diye özet paneli daha yüksek
        sag.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        sag.Controls.Add(OzetPaneliOlustur(), 0, 0);
        sag.Controls.Add(GrafikPaneliOlustur(), 0, 1);

        govde.Controls.Add(AkisPaneliOlustur(), 0, 0);
        govde.Controls.Add(sag, 1, 0);
        return govde;
    }

    private Control AkisPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var baslik = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.White };
        var yazi = Etiket("Bugünün akışı", 12f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        yazi.Dock = DockStyle.Left;
        yazi.BackColor = Color.White;
        var filtreler = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, BackColor = Color.White, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
        filtreler.Controls.AddRange(new Control[] { _filtreTumu, _filtreBekleyen, _filtreBiten });
        baslik.Controls.Add(yazi);
        baslik.Controls.Add(filtreler);

        TabloyuAyarla();
        _tablo.Dock = DockStyle.Fill;
        kutu.Controls.Add(_tablo);
        kutu.Controls.Add(baslik);
        return kutu;
    }

    private void TabloyuAyarla()
    {
        _tablo.MainView = _gorunum;
        _tablo.ViewCollection.Add(_gorunum);
        _gorunum.OptionsBehavior.Editable = false;
        _gorunum.OptionsView.ShowGroupPanel = false;
        _gorunum.OptionsView.ShowIndicator = false;
        _gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        _gorunum.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        _gorunum.OptionsView.ColumnAutoWidth = true;
        _gorunum.OptionsCustomization.AllowGroup = false;
        _gorunum.OptionsCustomization.AllowColumnMoving = false;
        _gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gorunum.FocusRectStyle = DrawFocusRectStyle.None;
        _gorunum.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _gorunum.Appearance.HeaderPanel.Font = new Font("Segoe UI Semibold", 9.5f);
        _gorunum.Appearance.HeaderPanel.ForeColor = Tema.GriMetin;
        _gorunum.Appearance.Row.Font = new Font("Segoe UI", 10f);
        _gorunum.Appearance.Row.ForeColor = Tema.KoyuMetin;
        _gorunum.Appearance.FocusedRow.BackColor = Color.FromArgb(244, 242, 255);
        _gorunum.Appearance.FocusedRow.ForeColor = Tema.KoyuMetin;
        _gorunum.Appearance.HideSelectionRow.BackColor = Color.FromArgb(244, 242, 255);

        _gorunum.Columns.AddRange(new[]
        {
            Sutun(nameof(AkisSatiri.Saat), "Saat", 60, "HH:mm"),
            Sutun(nameof(AkisSatiri.Hasta), "Hasta", 190),
            Sutun(nameof(AkisSatiri.Sahip), "Sahip", 130),
            Sutun(nameof(AkisSatiri.Neden), "Neden", 150),
            Sutun(nameof(AkisSatiri.DurumAdi), "Durum", 110),
        });
        _gorunum.CustomDrawCell += HucreCiz;
        _gorunum.RowStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && _gorunum.GetRow(e.RowHandle) is AkisSatiri { Durum: RandevuDurumu.Geldi or RandevuDurumu.Muayenede })
                e.Appearance.BackColor = Color.FromArgb(244, 242, 255); // Klinikteki hasta hafif mor
        };
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik, string? bicim = null)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 50 };
        if (bicim is not null)
        {
            sutun.DisplayFormat.FormatType = FormatType.DateTime;
            sutun.DisplayFormat.FormatString = bicim;
        }
        sutun.AppearanceCell.Font = alan == nameof(AkisSatiri.Saat) ? new Font("Segoe UI Semibold", 10f) : null!;
        return sutun;
    }

    /// <summary>Hasta hücresi: renkli kutuda pati simgesi + ad ve ırk (iki satır). Durum hücresi: renkli etiket.</summary>
    private void HucreCiz(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
    {
        if (_gorunum.GetRow(e.RowHandle) is not AkisSatiri satir)
            return;

        if (e.Column.FieldName == nameof(AkisSatiri.Hasta))
        {
            e.DefaultDraw(); // Zemin (seçili satır rengi vb.)
            var g = e.Graphics;
            g.FillRectangle(new SolidBrush(SatirZemini(e)), e.Bounds);
            int kutu = Math.Min(32, e.Bounds.Height - 8);
            var kutuAlani = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - kutu) / 2, kutu, kutu);
            var (zemin, simgeRengi) = TurRenkleri(satir.Tur);
            Cizim.YuvarlakDoldur(g, kutuAlani, 8, zemin);
            using (var simge = Cizim.SimgeResmi(Simgeler.Hastalar, kutu - 14, simgeRengi))
                g.DrawImage(simge, kutuAlani.X + 7, kutuAlani.Y + 7);

            int x = kutuAlani.Right + 10;
            var ust = new Rectangle(x, e.Bounds.Y + 4, e.Bounds.Right - x, e.Bounds.Height / 2 - 2);
            var alt = new Rectangle(x, e.Bounds.Y + e.Bounds.Height / 2, e.Bounds.Right - x, e.Bounds.Height / 2 - 4);
            using var kalin = new Font("Segoe UI Semibold", 10f);
            using var ince = new Font("Segoe UI", 8.5f);
            TextRenderer.DrawText(g, satir.Hasta, kalin, ust, Tema.KoyuMetin, TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, satir.Irk, ince, alt, Tema.GriMetin, TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            e.Handled = true;
        }
        else if (e.Column.FieldName == nameof(AkisSatiri.DurumAdi))
        {
            var g = e.Graphics;
            g.FillRectangle(new SolidBrush(SatirZemini(e)), e.Bounds);
            var (zemin, yazi) = DurumRenkleri(satir.Durum);
            using var font = new Font("Segoe UI Semibold", 9f);
            var boyut = TextRenderer.MeasureText(satir.DurumAdi, font);
            var etiket = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - boyut.Height - 8) / 2, boyut.Width + 16, boyut.Height + 8);
            Cizim.YuvarlakDoldur(g, etiket, 6, zemin);
            TextRenderer.DrawText(g, satir.DurumAdi, font, etiket, yazi, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            e.Handled = true;
        }
    }

    private Color SatirZemini(DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
        => e.RowHandle == _gorunum.FocusedRowHandle || _gorunum.GetRow(e.RowHandle) is AkisSatiri { Durum: RandevuDurumu.Geldi or RandevuDurumu.Muayenede }
            ? Color.FromArgb(244, 242, 255) : Color.White;

    private static (Color Zemin, Color Simge) TurRenkleri(HayvanTuru tur) => tur switch
    {
        HayvanTuru.Kedi => (Color.FromArgb(253, 228, 224), Tema.Mercan),
        HayvanTuru.Kopek => (Color.FromArgb(236, 233, 255), Tema.Mor),
        HayvanTuru.Kus => (Color.FromArgb(221, 240, 251), Color.FromArgb(30, 130, 200)),
        HayvanTuru.Tavsan => (Color.FromArgb(253, 232, 243), Color.FromArgb(200, 70, 140)),
        _ => (Color.FromArgb(226, 247, 241), Color.FromArgb(16, 135, 107)),
    };

    private static (Color Zemin, Color Yazi) DurumRenkleri(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Tamamlandi => (Color.FromArgb(221, 247, 240), Color.FromArgb(16, 135, 107)),
        RandevuDurumu.Geldi or RandevuDurumu.Muayenede => (Color.FromArgb(236, 233, 255), Tema.Mor),
        RandevuDurumu.Bekliyor => (Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
        _ => (Color.FromArgb(240, 240, 242), Tema.GriMetin),
    };

    private CheckButton FiltreDugmesi(string metin, bool secili)
    {
        var dugme = new CheckButton { Text = metin, GroupIndex = 1, Checked = secili, Width = 84, Height = 30, Margin = new Padding(4, 0, 0, 0) };
        dugme.Appearance.Font = new Font("Segoe UI", 9.5f);
        dugme.CheckedChanged += (_, _) => { if (dugme.Checked) TabloyuFiltrele(); };
        return dugme;
    }

    /// <summary>Tümü / Bekleyen / Biten filtresi ve arama kutusu birlikte uygulanır.</summary>
    private void TabloyuFiltrele()
    {
        var aranan = (_arama.Text ?? string.Empty).Trim().ToLower(Turkce);
        var liste = _akis.Where(s =>
                (_filtreTumu.Checked
                 || (_filtreBekleyen.Checked && s.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Geldi or RandevuDurumu.Muayenede)
                 || (_filtreBiten.Checked && s.Durum is RandevuDurumu.Tamamlandi or RandevuDurumu.Iptal))
                && (aranan.Length == 0 || $"{s.Hasta} {s.Irk} {s.Sahip} {s.Neden}".ToLower(Turkce).Contains(aranan)))
            .ToList();
        _tablo.DataSource = liste;
    }

    // ---------------- Günün özeti ----------------

    private Control OzetPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Tema.Lacivert) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 7) };

        var baslik = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Tema.Lacivert };
        var rozet = new Label { Text = "✦", ForeColor = Color.White, BackColor = Tema.Mor, Width = 26, Height = 26, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Left, Font = new Font("Segoe UI", 10f) };
        var ad = Etiket("  Günün özeti", 11.5f, FontStyle.Bold, Color.White, tekSatir: true);
        ad.Dock = DockStyle.Left;
        ad.BackColor = Tema.Lacivert;
        var yzEtiketi = Etiket("Yapay zeka  ", 8.5f, FontStyle.Regular, Tema.SolukBeyaz, tekSatir: true);
        yzEtiketi.Dock = DockStyle.Right;
        yzEtiketi.BackColor = Tema.Lacivert;
        _ozetYenile.Dock = DockStyle.Right;
        _ozetYenile.Width = 30;
        _ozetYenile.Appearance.BackColor = Color.FromArgb(60, 54, 104);
        _ozetYenile.Appearance.ForeColor = Color.White;
        _ozetYenile.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _ozetYenile.Click += async (_, _) => await GunOzetiniGosterAsync(yenidenHazirla: true);
        baslik.Controls.Add(ad);
        baslik.Controls.Add(rozet);
        baslik.Controls.Add(yzEtiketi);
        baslik.Controls.Add(_ozetYenile);

        // Metin kaydırılabilir alanda durur: küçük ekranda (1280x720) sığmazsa kesilmez, aşağı kaydırılır.
        var kaydirma = new XtraScrollableControl { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Tema.Lacivert };
        kaydirma.Appearance.BackColor = Tema.Lacivert;
        kaydirma.Appearance.Options.UseBackColor = true;
        kaydirma.Resize += (_, _) => _ozetMetni.Width = kaydirma.ClientSize.Width - 6;
        _ozetMetni.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _ozetMetni.Location = new Point(0, 0);
        _ozetMetni.BackColor = Tema.Lacivert;
        kaydirma.Controls.Add(_ozetMetni);
        _ozetMetni.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _ozetMetni.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        _ozetMetni.Padding = new Padding(0, 10, 0, 0);

        var alt = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Tema.Lacivert };
        _ozetDurumu.Dock = DockStyle.Top;
        _ozetDurumu.BackColor = Tema.Lacivert;
        _hatirlatmaGonder.Dock = DockStyle.Left;
        _hatirlatmaGonder.Width = 170;
        _hatirlatmaGonder.Click += async (_, _) => await GitAsync(EkranTuru.Asilar);
        var dugmeSatiri = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Tema.Lacivert };
        dugmeSatiri.Controls.Add(_hatirlatmaGonder);
        alt.Controls.Add(dugmeSatiri);
        alt.Controls.Add(_ozetDurumu);

        kutu.Controls.Add(kaydirma);
        kutu.Controls.Add(alt);
        kutu.Controls.Add(baslik);
        return kutu;
    }

    /// <summary>
    /// Günün özetini gösterir. Yapay zeka günde bir kez çağrılır (önbellek Business katmanında);
    /// "↻" düğmesi yeniden hazırlatır. Yapay zeka çalışmazsa sayılardan hazır özet gösterilir.
    /// </summary>
    private async Task GunOzetiniGosterAsync(bool yenidenHazirla)
    {
        if (_ozetHazirlaniyor)
            return;
        _ozetHazirlaniyor = true;
        _ozetYenile.Enabled = false;
        if (yenidenHazirla || _ozetMetni.Text.Length == 0)
            _ozetMetni.Text = "Yapay zeka günün özetini hazırlıyor…";
        try
        {
            var sonuc = await Task.Run(() => new YapayZekaAsistani().GunOzetiAsync(yenidenHazirla));
            _ozetMetni.Text = sonuc.Metin;
            _ozetDurumu.Text = sonuc.YapayZekaIle
                ? $"Hazırlandı: {sonuc.HazirlanmaZamani:HH:mm}"
                : "Yapay zeka şu an çalışmıyor; sayılardan hazırlanan özet gösteriliyor.";
        }
        catch (Exception hata)
        {
            // Ayar dosyası eksik vb.: yapay zeka hiç oluşturulamadı. Sayılardan özet gösterilir, uygulama çalışmaya devam eder.
            HataGunlugu.Yaz(hata);
            _ozetMetni.Text = _pano is null ? string.Empty : GunOzetiSablonu.Olustur(_pano);
            _ozetDurumu.Text = "Yapay zeka kullanılamıyor; sayılardan hazırlanan özet gösteriliyor.";
        }
        finally
        {
            _ozetHazirlaniyor = false;
            _ozetYenile.Enabled = true;
        }
    }

    // ---------------- Haftalık grafik ----------------

    private Control GrafikPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 7, 0, 0) };
        var baslik = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.White };
        var yazi = Etiket("Bu hafta", 11.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        yazi.Dock = DockStyle.Left;
        yazi.BackColor = Color.White;
        _degisim.Dock = DockStyle.Right;
        _degisim.BackColor = Color.White;
        baslik.Controls.Add(yazi);
        baslik.Controls.Add(_degisim);

        _grafik.Dock = DockStyle.Fill;
        _grafik.BackColor = Color.White;
        _grafik.BorderOptions.Visibility = DefaultBoolean.False;
        _grafik.Legend.Visibility = DefaultBoolean.False;
        _grafik.AutoLayout = false; // Küçük alanda eksen etiketleri kendiliğinden gizlenmesin
        var seri = new Series("Hasta", ViewType.Bar);
        ((BarSeriesView)seri.View).BarWidth = 0.6;
        _grafik.Series.Add(seri);
        if (_grafik.Diagram is XYDiagram diyagram)
            GrafikEksenleriniAyarla(diyagram);

        kutu.Controls.Add(_grafik);
        kutu.Controls.Add(baslik);
        return kutu;
    }

    private static void GrafikEksenleriniAyarla(XYDiagram diyagram)
    {
        diyagram.DefaultPane.BackColor = Color.White;
        diyagram.DefaultPane.BorderVisible = false;
        diyagram.AxisX.GridLines.Visible = false;
        diyagram.AxisX.Tickmarks.Visible = false;
        diyagram.AxisX.Color = Color.FromArgb(230, 230, 236);
        diyagram.AxisX.Label.TextColor = Tema.GriMetin;
        diyagram.AxisX.Label.Font = new Font("Segoe UI", 8f);
        diyagram.AxisY.Label.Font = new Font("Segoe UI", 8f);
        diyagram.AxisX.Label.ResolveOverlappingOptions.AllowHide = false;
        diyagram.AxisX.QualitativeScaleOptions.AutoGrid = false; // Her gün için bir etiket
        diyagram.AxisX.QualitativeScaleOptions.GridSpacing = 1; // Küçük ekranda gün adları gizlenmesin
        diyagram.AxisY.GridLines.Color = Color.FromArgb(238, 238, 242);
        diyagram.AxisY.Visibility = DefaultBoolean.True;
        diyagram.AxisY.Color = Color.White;
        diyagram.AxisY.Tickmarks.Visible = false;
        diyagram.AxisY.Label.TextColor = Tema.GriMetin;
    }

    private void GrafigiDoldur(PanoOzeti pano)
    {
        var seri = _grafik.Series[0];
        seri.Points.Clear();
        foreach (var (gun, sayi) in pano.HaftalikHastaSayisi.OrderBy(k => k.Key))
        {
            var nokta = new SeriesPoint(gun.ToString("ddd", Turkce), sayi)
            {
                Color = gun == DateTime.Today ? Tema.Mor : Color.FromArgb(201, 195, 251), // Bugün koyu mor
            };
            seri.Points.Add(nokta);
        }
        if (_grafik.Diagram is XYDiagram diyagram)
        {
            GrafikEksenleriniAyarla(diyagram);
            // Hasta sayısı tam sayıdır: eksen 0'dan başlar, aralık tam sayı, etiketler ondalıksız.
            int enFazla = pano.HaftalikHastaSayisi.Values.DefaultIfEmpty(0).Max();
            int ust = Math.Max(4, enFazla + 1);
            diyagram.AxisY.WholeRange.Auto = false;
            diyagram.AxisY.WholeRange.MinValue = 0;
            diyagram.AxisY.WholeRange.MaxValue = ust;
            diyagram.AxisY.NumericScaleOptions.AutoGrid = false;
            diyagram.AxisY.NumericScaleOptions.GridSpacing = Math.Max(1, Math.Ceiling(ust / 4.0));
            diyagram.AxisY.Label.TextPattern = "{V:0}";
        }

        _degisim.Text = pano.HaftalikDegisimYuzdesi switch
        {
            null => string.Empty,
            0 => "= geçen hafta",
            > 0 and var y => $"+{y}% ↑",
            var y => $"{y}% ↓",
        };
        _degisim.ForeColor = pano.HaftalikDegisimYuzdesi < 0 ? Tema.Mercan : Color.FromArgb(16, 135, 107);
    }

    // ---------------- Ölçekleme (projeksiyon boyutları) ----------------

    /// <summary>
    /// Küçük pencerelerde (1280x720, 1366x768) kart yüksekliği, kenar boşlukları ve tablo satır yüksekliği küçülür;
    /// büyük ekranlarda tasarımdaki ölçülere yaklaşır.
    /// </summary>
    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool kucuk = Height < 720;
        int kenar = kucuk ? 16 : 24;
        _kok.Padding = new Padding(kenar, kucuk ? 8 : 14, kenar, kenar);
        _kok.RowStyles[0].Height = kucuk ? 54 : 62;
        _kok.RowStyles[1].Height = Math.Clamp((int)(Height * 0.22), 118, 180);
        _gorunum.RowHeight = kucuk ? 40 : 48;
        if (_sagSutun is not null)
        {
            _sagSutun.RowStyles[0].Height = kucuk ? 55 : 58;
            _sagSutun.RowStyles[1].Height = kucuk ? 45 : 42;
        }
        _ozetMetni.Appearance.Font = new Font("Segoe UI", kucuk ? 9f : 10.5f);
        _merhaba.Appearance.Font = new Font("Segoe UI", kucuk ? 16f : 20f, FontStyle.Bold);
    }

    // ---------------- Yardımcılar ----------------

    private async Task GitAsync(EkranTuru tur)
    {
        if (FindForm() is AnaPencere pencere)
            await pencere.GosterAsync(tur);
    }

    /// <param name="tekSatir">true: başlık gibi kısa yazılar tek satırda, yazı genişliğinde durur (alt satıra kırılmaz).</param>
    private static LabelControl Etiket(string metin, float punto, FontStyle stil, Color renk, bool tekSatir = false)
    {
        var etiket = new LabelControl { Text = metin, AutoSizeMode = tekSatir ? LabelAutoSizeMode.Default : LabelAutoSizeMode.Vertical };
        etiket.Appearance.Font = new Font("Segoe UI", punto, stil);
        etiket.Appearance.ForeColor = renk;
        etiket.Appearance.Options.UseFont = true;
        etiket.Appearance.Options.UseForeColor = true;
        return etiket;
    }

    private static SimpleButton AnaDugme(string metin)
    {
        var dugme = new SimpleButton { Text = metin, Height = 36, Width = 160 };
        dugme.Appearance.BackColor = Tema.Mor;
        dugme.Appearance.ForeColor = Color.White;
        dugme.Appearance.Font = new Font("Segoe UI Semibold", 10f);
        dugme.Appearance.Options.UseBackColor = true;
        dugme.Appearance.Options.UseForeColor = true;
        dugme.Appearance.Options.UseFont = true;
        return dugme;
    }

    /// <summary>"Bugünün akışı" tablosundaki bir satır (yalnızca ekranda gösterilecek bilgiler).</summary>
    private sealed class AkisSatiri
    {
        public DateTime Saat { get; init; }
        public string Hasta { get; init; } = string.Empty;
        public string Irk { get; init; } = string.Empty;
        public HayvanTuru Tur { get; init; }
        public string Sahip { get; init; } = string.Empty;
        public string Neden { get; init; } = string.Empty;
        public RandevuDurumu Durum { get; init; }
        public string DurumAdi => Durum.GorunenAd();

        public static AkisSatiri Olustur(Randevu r) => new()
        {
            Saat = r.Tarih,
            Hasta = r.Hayvan?.Ad ?? "?",
            Irk = r.Hayvan?.Irk ?? r.Hayvan?.Tur.GorunenAd() ?? string.Empty,
            Tur = r.Hayvan?.Tur ?? HayvanTuru.Diger,
            Sahip = r.Hayvan?.Sahip?.AdSoyad ?? string.Empty,
            Neden = r.Neden ?? string.Empty,
            Durum = r.Durum,
        };
    }
}
