using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Muayene ekranının ilk hali: bugünün bekleyen hastaları. Satıra basınca o hastanın muayenesi açılır.
/// Görünümü Faturalar ve Aşılar listeleriyle aynıdır (beyaz kart, tür simgesi, renkli durum etiketi).
/// </summary>
public partial class MuayeneEkrani
{
    private readonly TableLayoutPanel _bekleyenler = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Tema.Zemin };
    private readonly LabelControl _bekleyenOzeti = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly GridControl _bekleyenTablosu = new() { Dock = DockStyle.Fill, Cursor = Cursors.Hand };
    private readonly GridView _bekleyenGorunumu = new();
    private readonly LabelControl _bekleyenYok = Etiket(
        "Bekleyen hasta yok. Randevusuz gelen hastayı, hasta kartındaki \"Muayene başlat\" ile açabilirsiniz.",
        10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private int _bekleyenYuklemeNo;

    /// <summary>Listeyi gösterir ve veritabanından yeniden okur; tamamlanan hasta düşer, durumlar güncellenir.</summary>
    private async Task BekleyenleriGosterAsync()
    {
        int no = ++_bekleyenYuklemeNo;
        if (!_bekleyenler.Visible || _kok.Visible)
        {
            // Muayeneden dönülüyor: eski satırlara basılamasın diye liste okunana kadar boş durur.
            _bekleyenTablosu.DataSource = null;
            _bekleyenYok.Visible = false;
            _bekleyenOzeti.Text = "Yükleniyor…";
        }
        _bekleyenler.Visible = true;
        _kok.Visible = false;
        if (Visible && FindForm() is { } pencere)
            pencere.Text = $"VetNova — {Baslik}";

        try
        {
            var liste = await Task.Run(() => _muayeneler.BekleyenHastalar(DateTime.Today));
            if (no != _bekleyenYuklemeNo || IsDisposed)
                return; // Daha yeni bir okuma var
            _bekleyenTablosu.DataSource = liste;
            _bekleyenYok.Visible = liste.Count == 0;
            int muayenede = liste.Count(b => b.Muayenede);
            _bekleyenOzeti.Text = liste.Count == 0 ? "Bugün için açık randevu ya da muayene yok"
                : $"{liste.Count} hasta" + (muayenede > 0 ? $" · {muayenede} muayenede" : string.Empty) + " · Muayeneyi açmak için satıra basın";
        }
        catch (Exception hata)
        {
            if (no != _bekleyenYuklemeNo || IsDisposed)
                return;
            _bekleyenOzeti.Text = "Liste okunamadı";
            Program.HataGoster(hata);
        }
    }

    private async Task BekleyeniAcAsync(int satirNo)
    {
        if (_gecisSuruyor || _bekleyenGorunumu.GetRow(satirNo) is not BekleyenHasta hasta)
            return;
        var ozet = _bekleyenOzeti.Text;
        _bekleyenOzeti.Text = $"{hasta.HastaAdi} açılıyor…";
        if (hasta.AcilMuayeneId is { } acilId)
            await AcAsync(() => acilId);
        else if (hasta.RandevuId is { } randevuId)
            await RandevudanAcAsync(randevuId);

        if (_muayene is not null)
            return;
        _bekleyenOzeti.Text = ozet;
        await BekleyenleriGosterAsync(); // Açılamadı (ör. randevu bu arada iptal edildi): liste güncellensin
    }

    private Control BekleyenlerOlustur()
    {
        _bekleyenler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _bekleyenler.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _bekleyenler.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket("Bekleyen hastalar", 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _bekleyenOzeti.Dock = DockStyle.Top;
        yazilar.Controls.Add(_bekleyenOzeti);
        yazilar.Controls.Add(baslik);

        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0) };
        _bekleyenTablosu.MainView = _bekleyenGorunumu;
        _bekleyenTablosu.ViewCollection.Add(_bekleyenGorunumu);
        TabloyuBicimle(_bekleyenGorunumu);
        _bekleyenGorunumu.OptionsFind.AllowFindPanel = false;
        _bekleyenGorunumu.Columns.AddRange(new[]
        {
            BekleyenSutunu(nameof(BekleyenHasta.Saat), "Saat", 70),
            BekleyenSutunu(nameof(BekleyenHasta.HastaAdi), "Hasta", 180),
            BekleyenSutunu(nameof(BekleyenHasta.SahipAdi), "Sahip", 170),
            BekleyenSutunu(nameof(BekleyenHasta.Neden), "Neden", 280),
            BekleyenSutunu(nameof(BekleyenHasta.HekimAdi), "Hekim", 150),
            BekleyenSutunu(nameof(BekleyenHasta.DurumAdi), "Durum", 120),
        });
        var saat = _bekleyenGorunumu.Columns[nameof(BekleyenHasta.Saat)];
        saat.DisplayFormat.FormatType = FormatType.DateTime;
        saat.DisplayFormat.FormatString = "HH:mm";
        EnAzGenislik(_bekleyenGorunumu, nameof(BekleyenHasta.Saat), "88:88");
        EnAzGenislik(_bekleyenGorunumu, nameof(BekleyenHasta.DurumAdi), "Muayenede  ");
        _bekleyenGorunumu.CustomDrawCell += BekleyenHucreCiz;
        _bekleyenGorunumu.RowClick += async (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                await BekleyeniAcAsync(e.RowHandle);
        };
        _bekleyenGorunumu.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
                return;
            e.Handled = true;
            await BekleyeniAcAsync(_bekleyenGorunumu.FocusedRowHandle);
        };

        _bekleyenYok.BackColor = Color.White;
        _bekleyenYok.Location = new Point(24, 70);
        _bekleyenYok.Visible = false;
        _bekleyenTablosu.Controls.Add(_bekleyenYok);
        kutu.Controls.Add(_bekleyenTablosu);

        _bekleyenler.Controls.Add(yazilar, 0, 0);
        _bekleyenler.Controls.Add(kutu, 0, 1);
        return _bekleyenler;
    }

    private static GridColumn BekleyenSutunu(string alan, string baslik, int genislik)
        => new() { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 40 };

    /// <summary>Hasta: tür renginde simge + ad. Durum: renkli etiket. Diğer sütunları DevExpress çizer.</summary>
    private void BekleyenHucreCiz(object sender, RowCellCustomDrawEventArgs e)
    {
        if (_bekleyenGorunumu.GetRow(e.RowHandle) is not BekleyenHasta satir
            || e.Column.FieldName is not (nameof(BekleyenHasta.HastaAdi) or nameof(BekleyenHasta.DurumAdi)))
            return;

        using var firca = new SolidBrush(e.RowHandle == _bekleyenGorunumu.FocusedRowHandle ? SeciliSatir : Color.White);
        e.Graphics.FillRectangle(firca, e.Bounds);
        if (e.Column.FieldName == nameof(BekleyenHasta.HastaAdi))
        {
            int boyut = Math.Min(28, e.Bounds.Height - 10);
            var simge = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - boyut) / 2, boyut, boyut);
            HayvanSimgesiCiz(e.Graphics, simge, satir.HastaTuru);
            var yazi = new Rectangle(simge.Right + 8, e.Bounds.Y, e.Bounds.Right - simge.Right - 8, e.Bounds.Height);
            using var font = new Font("Segoe UI Semibold", 10f);
            TextRenderer.DrawText(e.Graphics, satir.HastaAdi, font, yazi, Tema.KoyuMetin,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
        else
        {
            var (zemin, renk) = satir.Durum switch
            {
                null => (Color.FromArgb(253, 228, 224), Tema.Mercan), // Acil (randevusuz)
                RandevuDurumu.Bekliyor => (Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
                _ => (AcikMor, Tema.Mor),
            };
            using var font = new Font("Segoe UI Semibold", 8.5f);
            int h = font.Height + 6;
            RozetCiz(e.Graphics, satir.DurumAdi, font, new Point(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - h) / 2), zemin, renk, h);
        }
        e.Handled = true;
    }

    private void BekleyenleriOlcekle() => _bekleyenGorunumu.RowHeight = Height < 720 ? 38 : 44;
}
