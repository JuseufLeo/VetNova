using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using VetNova.Business;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Hastalar ekranının liste bölümü: arama kutusu, "Yeni hasta" / "Yeni sahip" butonları ve hasta tablosu.
/// Satıra çift tıklayınca (veya Enter) hasta kartı açılır. Cümleyle arama diğer dosyadadır (AkilliArama). Veriyi HayvanServisi'nden alır, veritabanını tanımaz.
/// </summary>
public partial class HastaListesiGorunumu : XtraUserControl
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private readonly LabelControl _altBaslik = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly TextEdit _arama = new();
    private readonly SimpleButton _yeniHasta = AnaDugme("+  Yeni hasta");
    private readonly SimpleButton _yeniSahip = IkincilDugme("+  Yeni sahip", 130);
    private readonly GridControl _tablo = new();
    private readonly GridView _gorunum;
    private readonly GridColumn _ziyaretSutunu = Sutun(nameof(HastaListesiSatiri.ZiyaretSayisi), "Ziyaret", 60);
    private readonly GridColumn _eslesenSutun = Sutun(nameof(HastaListesiSatiri.EslesenKayit), "Eşleşen kayıt", 300);
    private readonly LabelControl _bosMesaj = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly System.Windows.Forms.Timer _aramaZamanlayici = new() { Interval = 250 };
    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Tema.Zemin };

    public HastaListesiGorunumu()
    {
        Dock = DockStyle.Fill;
        BackColor = Tema.Zemin;
        _gorunum = new GridView(_tablo);

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 0)); // Akıllı arama etiketleri; arama yokken yer kaplamaz
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(), 0, 0);
        _kok.Controls.Add(_serit, 0, 1);
        _kok.Controls.Add(TabloPaneliOlustur(), 0, 2);
        Controls.Add(_kok);

        // Her tuşta veritabanına gitmemek için yazma bittikten 250 ms sonra aranır.
        _arama.EditValueChanged += (_, _) =>
        {
            if (_metinKodlaDegisiyor)
                return;
            AkilliAramayiBirak();
            _aramaZamanlayici.Stop();
            _aramaZamanlayici.Start();
        };
        _aramaZamanlayici.Tick += async (_, _) => { _aramaZamanlayici.Stop(); await GuvenliAsync(YenileAsync); };

        Resize += (_, _) => Olcekle();
        AkilliAramayiKur();
        Olcekle();
    }

    /// <summary>Bir hastanın kartı açılmak istendiğinde (çift tık veya Enter).</summary>
    public event Action<int>? HastaSecildi;

    public event EventHandler? YeniHastaIstendi;
    public event EventHandler? YeniSahipIstendi;

    /// <summary>
    /// Listeyi veritabanından yeniden okur: akıllı arama açıksa etiketlere, değilse arama kutusundaki metne göre.
    /// Hasta kartından dönünce de bu çağrılır; etiketler bu yüzden yerinde durur.
    /// </summary>
    public async Task YenileAsync()
    {
        if (_yzIptal is not null)
            return; // Akıllı arama sürüyor; sonucu gelince liste zaten yazılacak.
        if (_akilli is { } akilli)
        {
            await EtiketlerleAraAsync(akilli);
            return;
        }

        var aranan = _arama.Text;
        int surum = ++_surum;
        var liste = await Task.Run(() => new HayvanServisi().HastaListesi(aranan));
        if (surum != _surum || IsDisposed)
            return; // Bu sırada yazmaya devam edildi ya da yeni bir arama başladı.

        bool aramaVar = !string.IsNullOrWhiteSpace(aranan);
        ListeyiYaz(liste, aramaVar ? $"\"{aranan.Trim()}\" için {liste.Count} sonuç" : $"{liste.Count} kayıtlı hasta",
            aramaVar ? "Hızlı aramada bulunamadı. Enter'a ya da ✦ düğmesine basarsanız yazdığınız cümle olarak aranır."
                     : "Henüz kayıtlı hasta yok. \"Yeni hasta\" ile ekleyebilirsiniz.");
    }

    /// <summary>Tabloyu, başlığın altındaki sayıyı ve boş tablo yazısını birlikte yazar; seçili hasta yerinde kalır.</summary>
    private void ListeyiYaz(List<HastaListesiSatiri> liste, string altBaslik, string bosMesaj)
    {
        int seciliId = (_gorunum.GetFocusedRow() as HastaListesiSatiri)?.Id ?? 0;
        _tablo.DataSource = liste;
        int satir = liste.FindIndex(s => s.Id == seciliId);
        if (satir >= 0)
            _gorunum.FocusedRowHandle = _gorunum.GetRowHandle(satir);

        _altBaslik.Text = altBaslik;
        _bosMesaj.Text = bosMesaj;
        _bosMesaj.Visible = liste.Count == 0;
    }

    public void AramayaOdaklan() => _arama.Focus();

    // ---------------- Üst satır ----------------

    private Control UstSatirOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket("Hastalar", 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _altBaslik.Dock = DockStyle.Top;
        yazilar.Controls.Add(_altBaslik);
        yazilar.Controls.Add(baslik);

        _arama.Properties.NullValuePrompt = "Ad, telefon ya da cümle: geçen ay kusan kediler";
        _arama.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _arama.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _arama.Margin = new Padding(12, 6, 6, 0);
        _arama.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Down) { _tablo.Focus(); e.Handled = true; }      // Aramadan tabloya geç
            else if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; await EnterAsync(); }
        };

        _akilliAra.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        _akilliAra.Margin = new Padding(0, 4, 12, 0);

        _yeniSahip.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        _yeniSahip.Margin = new Padding(0, 4, 8, 0);
        _yeniSahip.Click += (_, _) => YeniSahipIstendi?.Invoke(this, EventArgs.Empty);
        _yeniHasta.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        _yeniHasta.Margin = new Padding(0, 4, 0, 0);
        _yeniHasta.Click += (_, _) => YeniHastaIstendi?.Invoke(this, EventArgs.Empty);

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(_arama, 1, 0);
        satir.Controls.Add(_akilliAra, 2, 0);
        satir.Controls.Add(_yeniSahip, 3, 0);
        satir.Controls.Add(_yeniHasta, 4, 0);
        return satir;
    }

    // ---------------- Tablo ----------------

    private Control TabloPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0) };

        _tablo.MainView = _gorunum;
        _tablo.ViewCollection.Add(_gorunum);
        _tablo.Dock = DockStyle.Fill;
        TabloyuBicimle(_gorunum);
        _gorunum.OptionsFind.AllowFindPanel = false;
        _gorunum.Columns.AddRange(new[]
        {
            Sutun(nameof(HastaListesiSatiri.Ad), "Hasta", 200),
            Sutun(nameof(HastaListesiSatiri.TurAdi), "Tür", 80),
            Sutun(nameof(HastaListesiSatiri.YasMetni), "Yaş", 80),
            Sutun(nameof(HastaListesiSatiri.SahipAdi), "Sahip", 180),
            Sutun(nameof(HastaListesiSatiri.Alerjiler), "Alerji", 120),
            Sutun(nameof(HastaListesiSatiri.SonZiyaret), "Son ziyaret", 100),
            _ziyaretSutunu,
            _eslesenSutun,
        });
        _eslesenSutun.Visible = false;
        _gorunum.CustomDrawCell += HucreCiz;
        _gorunum.DoubleClick += (_, _) =>
        {
            var nokta = _gorunum.CalcHitInfo(_tablo.PointToClient(MousePosition));
            if (nokta.InRow)
                SeciliHastayiAc();
        };
        _gorunum.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { SeciliHastayiAc(); e.Handled = true; }
        };

        _bosMesaj.BackColor = Color.White;
        _bosMesaj.Location = new Point(24, 70);
        _bosMesaj.Visible = false;
        _tablo.Controls.Add(_bosMesaj);

        kutu.Controls.Add(_tablo);
        return kutu;
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 50 };
        if (alan == nameof(HastaListesiSatiri.ZiyaretSayisi))
        {
            sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
            sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        }
        return sutun;
    }

    private void SeciliHastayiAc()
    {
        if (_gorunum.GetFocusedRow() is HastaListesiSatiri satir)
            HastaSecildi?.Invoke(satir.Id);
    }

    /// <summary>
    /// Hasta: renkli pati kutusu + ad ve ırk. Sahip: ad ve telefon. Alerji: kırmızı etiket.
    /// Son ziyaret: tarih, yoksa "—". Diğer sütunları DevExpress kendisi çizer.
    /// </summary>
    private void HucreCiz(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
    {
        if (_gorunum.GetRow(e.RowHandle) is not HastaListesiSatiri satir)
            return;

        var g = e.Graphics;
        var zemin = e.RowHandle == _gorunum.FocusedRowHandle ? SeciliSatir : Color.White;
        switch (e.Column.FieldName)
        {
            case nameof(HastaListesiSatiri.Ad):
            {
                g.FillRectangle(new SolidBrush(zemin), e.Bounds);
                int kutu = Math.Min(32, e.Bounds.Height - 8);
                var kutuAlani = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - kutu) / 2, kutu, kutu);
                HayvanSimgesiCiz(g, kutuAlani, satir.Tur);
                IkiSatir(g, e.Bounds, kutuAlani.Right + 10, satir.Ad, satir.IrkVeyaTur);
                e.Handled = true;
                break;
            }
            case nameof(HastaListesiSatiri.SahipAdi):
                g.FillRectangle(new SolidBrush(zemin), e.Bounds);
                IkiSatir(g, e.Bounds, e.Bounds.X + 4, satir.SahipAdi, satir.SahipTelefon ?? string.Empty, ilkKalin: false);
                e.Handled = true;
                break;
            case nameof(HastaListesiSatiri.Alerjiler):
                g.FillRectangle(new SolidBrush(zemin), e.Bounds);
                if (satir.AlerjisiVar)
                {
                    using var yazi = new Font("Segoe UI Semibold", 8.5f);
                    int h = yazi.Height + 6;
                    // Etiket hücreye sığmazsa kısaltılır; tam metin hasta kartında görünür.
                    var metin = TextRenderer.MeasureText(satir.Alerjiler, yazi).Width + 14 > e.Bounds.Width - 8 ? "Var" : satir.Alerjiler!;
                    RozetCiz(g, "⚠ " + metin, yazi, new Point(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - h) / 2),
                        Color.FromArgb(253, 228, 224), Tema.Mercan, h);
                }
                else
                {
                    TextRenderer.DrawText(g, "—", e.Appearance.Font, e.Bounds, Tema.GriMetin, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                }
                e.Handled = true;
                break;
            case nameof(HastaListesiSatiri.SonZiyaret):
                g.FillRectangle(new SolidBrush(zemin), e.Bounds);
                TextRenderer.DrawText(g, satir.SonZiyaret?.ToString("dd.MM.yyyy", Turkce) ?? "—", e.Appearance.Font, e.Bounds,
                    satir.SonZiyaret is null ? Tema.GriMetin : Tema.KoyuMetin, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                e.Handled = true;
                break;
        }
    }

    private static void IkiSatir(Graphics g, Rectangle hucre, int x, string ust, string alt, bool ilkKalin = true)
    {
        var ustAlan = new Rectangle(x, hucre.Y + 4, hucre.Right - x, hucre.Height / 2 - 2);
        var altAlan = new Rectangle(x, hucre.Y + hucre.Height / 2, hucre.Right - x, hucre.Height / 2 - 4);
        using var kalin = new Font(ilkKalin ? "Segoe UI Semibold" : "Segoe UI", 10f);
        using var ince = new Font("Segoe UI", 8.5f);
        const TextFormatFlags bicim = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, ust, kalin, ustAlan, Tema.KoyuMetin, bicim | TextFormatFlags.Bottom);
        TextRenderer.DrawText(g, alt, ince, altAlan, Tema.GriMetin, bicim | TextFormatFlags.Top);
    }

    /// <summary>Küçük pencerelerde (1280x720) kenar boşlukları ve satır yüksekliği küçülür.</summary>
    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool kucuk = Height < 720;
        int kenar = kucuk ? 16 : 24;
        _kok.Padding = new Padding(kenar, kucuk ? 8 : 14, kenar, kenar);
        _gorunum.RowHeight = kucuk ? 40 : 46;
    }
}
