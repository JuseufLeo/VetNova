using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Hayvan sahipleriyle ilgili işlemler ve kurallar.</summary>
public class SahipServisi : BaseServis<Sahip>
{
    public SahipServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Sahip";

    /// <summary>Sahipler, hayvanlarıyla birlikte ve ada göre sıralı.</summary>
    protected override List<Sahip> ListeyiGetir(VetNovaDbContext db, IRepository<Sahip> depo)
        => depo.Listele(null, s => s.Hayvanlar).OrderBy(s => s.AdSoyad).ToList();

    /// <summary>Ad soyad veya telefona göre arar (hızlı arama kutusu için).</summary>
    public List<Sahip> Ara(string metin)
        => Calistir(db =>
        {
            var aranan = (metin ?? string.Empty).Trim();
            return db.Sahipler.AsNoTracking()
                .Include(s => s.Hayvanlar)
                .Where(s => s.AdSoyad.Contains(aranan) || (s.Telefon != null && s.Telefon.Contains(aranan)))
                .OrderBy(s => s.AdSoyad)
                .ToList();
        });

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Sahip sahip, Sahip? mevcut)
    {
        if (string.IsNullOrWhiteSpace(sahip.Telefon))
            throw new GecersizVeriException("Telefon", "Sahibin telefon numarası boş bırakılamaz; klinik sahibe ulaşabilmelidir.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Sahip sahip)
    {
        int hayvanSayisi = db.Hayvanlar.Count(h => h.SahipId == sahip.Id);
        if (hayvanSayisi > 0)
            throw new GecersizVeriException(
                $"{sahip.GosterimAdi()} silinemez: {hayvanSayisi} kayıtlı hayvanı var. " +
                "Önce hayvanları silin ya da başka bir sahibe aktarın.");
    }
}
