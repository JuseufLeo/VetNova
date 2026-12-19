using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using VetNova.Business;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>Klinik tanımları → Hizmetler: ilaçlar ve işlemlerden oluşan fiyat listesi, tür filtresiyle.</summary>
public class HizmetListesiGorunumu : TanimListesiGorunumu<HizmetListesiSatiri>
{
    private static readonly (string Ad, HizmetTurFiltresi Deger)[] TurSecenekleri =
    {
        ("Tüm türler", HizmetTurFiltresi.Tumu),
        ("İlaçlar", HizmetTurFiltresi.Ilac),
        ("İşlemler", HizmetTurFiltresi.Islem),
    };

    private readonly HizmetServisi _servis = new();
    private readonly ComboBoxEdit _tur = new();

    public HizmetListesiGorunumu() : base("Hizmetler", "hizmet", "Hizmet adı ara")
    {
        _tur.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _tur.Properties.Items.AddRange(TurSecenekleri.Select(t => t.Ad).ToArray());
        _tur.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _tur.SelectedIndex = 0;
        _tur.SelectedIndexChanged += async (_, _) => await YenileAsync();

        var fiyat = Sutun(nameof(HizmetListesiSatiri.BirimFiyat), "Birim fiyat", 110, HorzAlignment.Far);
        fiyat.DisplayFormat.FormatType = FormatType.Numeric;
        fiyat.DisplayFormat.FormatString = "#,##0.00 ₺";
        Kur(
        [
            Sutun(nameof(HizmetListesiSatiri.Ad), "Hizmet", 280),
            Sutun(nameof(HizmetListesiSatiri.TurAdi), "Tür", 90),
            fiyat,
            Sutun(nameof(HizmetListesiSatiri.UcretSekli), "Ücret şekli", 130, HorzAlignment.Center),
            Sutun(nameof(HizmetListesiSatiri.KullanimSayisi), "Kullanıldığı muayene", 130, HorzAlignment.Center),
        ], _tur);
        Tablo.CustomDrawCell += TurEtiketiniCiz;
    }

    private HizmetTurFiltresi SeciliTur => TurSecenekleri[Math.Max(0, _tur.SelectedIndex)].Deger;

    protected override bool FiltreAcik => SeciliTur != HizmetTurFiltresi.Tumu;

    protected override void FiltreyiTemizle() => _tur.SelectedIndex = 0;

    protected override int IdAl(HizmetListesiSatiri satir) => satir.Id;

    protected override string? SilinecekAd(HizmetListesiSatiri satir) => satir.Silinebilir ? $"\"{satir.Ad}\" adlı hizmet" : null;

    protected override Func<List<HizmetListesiSatiri>> ListelemeIsi(string aranan)
    {
        var tur = SeciliTur;
        return () => _servis.HizmetListesi(aranan, tur);
    }

    protected override async Task<int?> FormuAcAsync(HizmetListesiSatiri? satir)
    {
        var mevcut = satir is null ? null : await Task.Run(() => _servis.Getir(satir.Id));
        using var form = new HizmetFormu(mevcut, satir?.KullanimSayisi ?? 0);
        return form.ShowDialog(FindForm()) == DialogResult.OK ? form.KaydedilenId : null;
    }

    protected override void Sil(int id) => _servis.Sil(id);

    /// <summary>İlaç mor, işlem yeşil etiketle gösterilir; iki alt sınıf listede bir bakışta ayrılır.</summary>
    private void TurEtiketiniCiz(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
    {
        if (e.Column.FieldName != nameof(HizmetListesiSatiri.TurAdi) || Tablo.GetRow(e.RowHandle) is not HizmetListesiSatiri satir)
            return;
        ZeminiBoya(e);
        var (zemin, yazi) = satir.IlacMi ? (AcikMor, Tema.Mor) : (Color.FromArgb(221, 247, 240), Color.FromArgb(16, 135, 107));
        using var font = new Font("Segoe UI Semibold", 8.5f);
        int h = font.Height + 6;
        RozetCiz(e.Graphics, satir.TurAdi, font, new Point(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - h) / 2), zemin, yazi, h);
        e.Handled = true;
    }
}
