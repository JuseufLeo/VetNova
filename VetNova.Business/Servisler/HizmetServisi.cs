using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Fiyat listesi (ilaçlar ve işlemler) ile ilgili işlemler.</summary>
public class HizmetServisi : BaseServis<Hizmet>
{
    public HizmetServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Hizmet";

    /// <summary>Önce türe (İlaç / İşlem), sonra ada göre sıralı fiyat listesi.</summary>
    protected override List<Hizmet> ListeyiGetir(VetNovaDbContext db, IRepository<Hizmet> depo)
        => depo.Listele().OrderBy(h => h.TurAdi).ThenBy(h => h.Ad).ToList();

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Hizmet hizmet, Hizmet? mevcut)
    {
        if (db.Hizmetler.Any(h => h.Ad == hizmet.Ad && h.Id != hizmet.Id))
            throw new GecersizVeriException("Hizmet adı", $"\"{hizmet.Ad}\" adlı bir hizmet zaten var.");

        if (mevcut is not null && mevcut.GetType() != hizmet.GetType())
            throw new GecersizVeriException("Tür", "Hizmetin türü (İlaç / İşlem) sonradan değiştirilemez. Gerekirse yeni bir hizmet ekleyin.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Hizmet hizmet)
    {
        int kullanim = db.MuayeneKalemleri.Count(k => k.HizmetId == hizmet.Id);
        if (kullanim > 0)
            throw new GecersizVeriException(
                $"\"{hizmet.Ad}\" silinemez: {kullanim} muayenede kullanılmış. " +
                "Silmek yerine fiyatını güncelleyebilirsiniz.");
    }
}
