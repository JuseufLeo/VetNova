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
/// Hastalar ekranının "Sahipler" bölümü: arama, yeni sahip, düzenle ve sil.
/// Hayvanı olan sahip silinemez (kural SahipServisi'nde); hayvansız sahip onaydan sonra silinir.
/// </summary>
public class SahipListesiGorunumu : XtraUserControl
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private readonly LabelControl _altBaslik = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly TextEdit _arama = new();
    private readonly SimpleButton _sil = TehlikeDugmesi("Sil", 70);
    private readonly SimpleButton _duzenle = IkincilDugme("Düzenle", 96);
    private readonly SimpleButton _yeniSahip = AnaDugme("+  Yeni sahip");
    private readonly GridControl _tablo = new();
    private readonly GridView _gorunum;
    private readonly LabelControl _bosMesaj = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly System.Windows.Forms.Timer _aramaZamanlayici = new() { Interval = 250 };
    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Tema.Zemin };

    public SahipListesiGorunumu()
    {
        Dock = DockStyle.Fill;
        BackColor = Tema.Zemin;
        _gorunum = new GridView(_tablo);

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(), 0, 0);
        _kok.Controls.Add(TabloPaneliOlustur(), 0, 1);
        Controls.Add(_kok);

        _arama.EditValueChanged += (_, _) => { _aramaZamanlayici.Stop(); _aramaZamanlayici.Start(); };
        _aramaZamanlayici.Tick += async (_, _) => { _aramaZamanlayici.Stop(); await YenileAsync(); };

        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    /// <summary>Yeni sahip eklendiğinde (ekran, "hayvan eklemek ister misiniz?" diye sorar).</summary>
    public event Action<int>? SahipEklendi;

    public async Task YenileAsync()
    {
        var aranan = _arama.Text;
        var liste = await Task.Run(() => new SahipServisi().SahipListesi(aranan));
        if (aranan != _arama.Text)
            return; // Kullanıcı yazmaya devam etti; yeni arama zaten gelecek.

        int seciliId = Secili?.Id ?? 0;
        _tablo.DataSource = liste;
        int satir = liste.FindIndex(s => s.Id == seciliId);
        if (satir >= 0)
            _gorunum.FocusedRowHandle = _gorunum.GetRowHandle(satir);

        bool aramaVar = !string.IsNullOrWhiteSpace(aranan);
        _altBaslik.Text = aramaVar ? $"\"{aranan.Trim()}\" için {liste.Count} sonuç" : $"{liste.Count} kayıtlı sahip";
        _bosMesaj.Text = aramaVar ? "Aramaya uyan sahip bulunamadı." : "Henüz kayıtlı sahip yok. \"Yeni sahip\" ile ekleyebilirsiniz.";
        _bosMesaj.Visible = liste.Count == 0;
        DugmeleriGuncelle();
    }

    public void AramayaOdaklan() => _arama.Focus();

    private SahipListesiSatiri? Secili => _gorunum.GetFocusedRow() as SahipListesiSatiri;

    // ---------------- Üst satır ----------------

    private Control UstSatirOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket("Sahipler", 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _altBaslik.Dock = DockStyle.Top;
        yazilar.Controls.Add(_altBaslik);
        yazilar.Controls.Add(baslik);

        _arama.Properties.NullValuePrompt = "Ad, telefon, e-posta veya hayvan adı ara";
        _arama.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _arama.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _arama.Margin = new Padding(12, 6, 12, 0);
        _arama.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down) { _tablo.Focus(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { _ = DuzenleAsync(); e.Handled = true; }
        };

        foreach (var dugme in new[] { _sil, _duzenle })
        {
            dugme.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            dugme.Margin = new Padding(0, 4, 8, 0);
        }
        _yeniSahip.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        _yeniSahip.Margin = new Padding(0, 4, 0, 0);
        _sil.Click += async (_, _) => await SilAsync();
        _duzenle.Click += async (_, _) => await DuzenleAsync();
        _yeniSahip.Click += async (_, _) => await YeniSahipAsync();

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(_arama, 1, 0);
        satir.Controls.Add(_sil, 2, 0);
        satir.Controls.Add(_duzenle, 3, 0);
        satir.Controls.Add(_yeniSahip, 4, 0);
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
            Sutun(nameof(SahipListesiSatiri.AdSoyad), "Sahip", 200),
            Sutun(nameof(SahipListesiSatiri.Telefon), "Telefon", 120),
            Sutun(nameof(SahipListesiSatiri.Eposta), "E-posta", 190),
            Sutun(nameof(SahipListesiSatiri.HayvanlarMetni), "Hayvanları", 200),
            Sutun(nameof(SahipListesiSatiri.HayvanSayisi), "Hayvan", 60),
        });
        _gorunum.Columns[nameof(SahipListesiSatiri.HayvanSayisi)].AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        _gorunum.Columns[nameof(SahipListesiSatiri.HayvanSayisi)].AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        _gorunum.CustomDrawCell += HucreCiz;
        _gorunum.FocusedRowChanged += (_, _) => DugmeleriGuncelle();
        _gorunum.DoubleClick += async (_, _) =>
        {
            if (_gorunum.CalcHitInfo(_tablo.PointToClient(MousePosition)).InRow)
                await DuzenleAsync();
        };
        _gorunum.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; await DuzenleAsync(); }
            else if (e.KeyCode == Keys.Delete) { e.Handled = true; await SilAsync(); }
        };

        _bosMesaj.BackColor = Color.White;
        _bosMesaj.Location = new Point(24, 70);
        _bosMesaj.Visible = false;
        _tablo.Controls.Add(_bosMesaj);

        kutu.Controls.Add(_tablo);
        return kutu;
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik)
        => new() { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 50 };

    /// <summary>Sahip: ad ve "2025'ten beri müşteri". Boş alanlar "—". Hayvansız sahibin hayvan sütunu gri yazılır.</summary>
    private void HucreCiz(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
    {
        if (_gorunum.GetRow(e.RowHandle) is not SahipListesiSatiri satir)
            return;
        var g = e.Graphics;
        var zemin = e.RowHandle == _gorunum.FocusedRowHandle ? SeciliSatir : Color.White;
        const TextFormatFlags bicim = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;

        switch (e.Column.FieldName)
        {
            case nameof(SahipListesiSatiri.AdSoyad):
            {
                g.FillRectangle(new SolidBrush(zemin), e.Bounds);
                var ust = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 4, e.Bounds.Width - 8, e.Bounds.Height / 2 - 2);
                var alt = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + e.Bounds.Height / 2, e.Bounds.Width - 8, e.Bounds.Height / 2 - 4);
                using var kalin = new Font("Segoe UI Semibold", 10f);
                using var ince = new Font("Segoe UI", 8.5f);
                TextRenderer.DrawText(g, satir.AdSoyad, kalin, ust, Tema.KoyuMetin, TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, $"{HastaKartiBilgileri.YildanBeri(satir.OlusturmaTarihi.Year)} müşteri", ince, alt, Tema.GriMetin,
                    TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                e.Handled = true;
                break;
            }
            case nameof(SahipListesiSatiri.Telefon):
            case nameof(SahipListesiSatiri.Eposta):
            case nameof(SahipListesiSatiri.HayvanlarMetni):
            {
                var metin = e.CellValue as string;
                bool bos = string.IsNullOrWhiteSpace(metin) || metin == "—";
                g.FillRectangle(new SolidBrush(zemin), e.Bounds);
                TextRenderer.DrawText(g, bos ? "—" : metin, e.Appearance.Font, e.Bounds, bos ? Tema.GriMetin : Tema.KoyuMetin, bicim);
                e.Handled = true;
                break;
            }
        }
    }

    private void DugmeleriGuncelle()
    {
        bool secim = Secili is not null;
        _duzenle.Enabled = secim;
        _sil.Enabled = secim;
        _sil.ToolTip = Secili is { Silinebilir: false } s
            ? $"{s.AdSoyad} silinemez: {s.HayvanSayisi} kayıtlı hayvanı var."
            : "Seçili sahibi siler (yalnızca hayvanı olmayan sahipler silinebilir).";
    }

    // ---------------- İşlemler ----------------

    private async Task YeniSahipAsync()
    {
        using var form = new SahipFormu();
        if (form.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        await GuvenliAsync(YenileAsync);
        SahipEklendi?.Invoke(form.KaydedilenId);
    }

    private async Task DuzenleAsync()
    {
        if (Secili is not { } satir)
            return;
        await GuvenliAsync(async () =>
        {
            var sahip = await Task.Run(() => new SahipServisi().Getir(satir.Id));
            using var form = new SahipFormu(sahip);
            if (form.ShowDialog(FindForm()) == DialogResult.OK)
                await YenileAsync();
        });
    }

    /// <summary>
    /// Hayvanı olan sahipte onay sorulmaz; servis kuralının açıklaması doğrudan gösterilir.
    /// Hayvansız sahip "Hayır" varsayılanlı onaydan sonra silinir.
    /// </summary>
    private async Task SilAsync()
    {
        if (Secili is not { } satir)
            return;
        if (satir.Silinebilir && !Onayla(FindForm(), $"{satir.AdSoyad} adlı sahip silinsin mi?\n\nBu işlem geri alınamaz."))
            return;
        await GuvenliAsync(async () =>
        {
            await Task.Run(() => new SahipServisi().Sil(satir.Id));
            await YenileAsync();
        });
    }

    private static async Task GuvenliAsync(Func<Task> islem)
    {
        try
        {
            await islem();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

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
