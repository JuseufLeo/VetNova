using DevExpress.Utils;
using VetNova.Business;

namespace VetNova.UI;

/// <summary>Klinik tanımları → Veterinerler: hekimlerin iletişim bilgileri, uzmanlığı ve kayıt sayıları.</summary>
public class VeterinerListesiGorunumu : TanimListesiGorunumu<VeterinerListesiSatiri>
{
    private readonly VeterinerServisi _servis = new();

    public VeterinerListesiGorunumu() : base("Veterinerler", "veteriner", "Ad, telefon, e-posta veya uzmanlık ara")
        => Kur(
        [
            Sutun(nameof(VeterinerListesiSatiri.Ad), "Veteriner", 170),
            Sutun(nameof(VeterinerListesiSatiri.Telefon), "Telefon", 110),
            Sutun(nameof(VeterinerListesiSatiri.Eposta), "E-posta", 210),
            Sutun(nameof(VeterinerListesiSatiri.Uzmanlik), "Uzmanlık", 250),
            Sutun(nameof(VeterinerListesiSatiri.RandevuSayisi), "Randevu", 75, HorzAlignment.Center),
            Sutun(nameof(VeterinerListesiSatiri.MuayeneSayisi), "Muayene", 75, HorzAlignment.Center),
        ]);

    protected override int IdAl(VeterinerListesiSatiri satir) => satir.Id;

    protected override string? SilinecekAd(VeterinerListesiSatiri satir) => satir.Silinebilir ? $"{satir.Ad} adlı veteriner" : null;

    protected override Func<List<VeterinerListesiSatiri>> ListelemeIsi(string aranan) => () => _servis.VeterinerListesi(aranan);

    protected override async Task<int?> FormuAcAsync(VeterinerListesiSatiri? satir)
    {
        var mevcut = satir is null ? null : await Task.Run(() => _servis.Getir(satir.Id));
        using var form = new VeterinerFormu(mevcut);
        return form.ShowDialog(FindForm()) == DialogResult.OK ? form.KaydedilenId : null;
    }

    protected override void Sil(int id) => _servis.Sil(id);
}
