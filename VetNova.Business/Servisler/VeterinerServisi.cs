using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Klinikteki veteriner hekimlerle ilgili işlemler.</summary>
public class VeterinerServisi : BaseServis<Veteriner>
{
    public VeterinerServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Veteriner";

    protected override List<Veteriner> ListeyiGetir(VetNovaDbContext db, IRepository<Veteriner> depo)
        => depo.Listele().OrderBy(v => v.AdSoyad).ToList();

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Veteriner veteriner)
    {
        int muayene = db.Muayeneler.Count(m => m.VeterinerId == veteriner.Id);
        int randevu = db.Randevular.Count(r => r.VeterinerId == veteriner.Id);
        int asi = db.AsiKayitlari.Count(a => a.VeterinerId == veteriner.Id);
        if (muayene + randevu + asi == 0)
            return;

        var parcalar = new List<string>();
        if (muayene > 0) parcalar.Add($"{muayene} muayene");
        if (randevu > 0) parcalar.Add($"{randevu} randevu");
        if (asi > 0) parcalar.Add($"{asi} aşı kaydı");

        throw new GecersizVeriException(
            $"{veteriner.GosterimAdi()} silinemez: {string.Join(", ", parcalar)} kaydında adı geçiyor.");
    }
}
