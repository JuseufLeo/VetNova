using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Aşı tanımları, aşı uygulama ve "aşısı yaklaşan / gecikmiş" listeleri.</summary>
public class AsiServisi : BaseServis<Asi>
{
    public AsiServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Aşı";

    protected override List<Asi> ListeyiGetir(VetNovaDbContext db, IRepository<Asi> depo)
        => depo.Listele().OrderBy(a => a.Ad).ToList();

    /// <summary>Hayvana aşı uygular; sonraki aşı tarihi aşının tekrar süresinden otomatik hesaplanır.</summary>
    public AsiKaydi AsiUygula(int hayvanId, int asiId, int veterinerId, DateTime? uygulamaTarihi = null)
        => Calistir(db =>
        {
            if (!db.Hayvanlar.Any(h => h.Id == hayvanId))
                throw new GecersizVeriException("Hayvan", "Lütfen aşı yapılacak hastayı seçin.");
            if (!db.Veterinerler.Any(v => v.Id == veterinerId))
                throw new GecersizVeriException("Veteriner", "Lütfen aşıyı yapan veterineri seçin.");
            var asi = db.Asilar.Find(asiId)
                ?? throw new GecersizVeriException("Aşı", "Lütfen uygulanacak aşıyı seçin.");

            var kayit = new AsiKaydi
            {
                HayvanId = hayvanId,
                Asi = asi,
                VeterinerId = veterinerId,
                UygulamaTarihi = uygulamaTarihi ?? DateTime.Today,
            };
            kayit.SonrakiTarihiHesapla();
            new Repository<AsiKaydi>(db).Ekle(kayit);
            return kayit;
        });

    /// <summary>Hayvanın tüm aşı geçmişi, yeniden eskiye (hasta kartındaki "Aşılar" sekmesi).</summary>
    public List<AsiKaydi> HayvaninAsilari(int hayvanId)
        => Calistir(db => KayitSorgusu(db)
            .Where(a => a.HayvanId == hayvanId)
            .OrderByDescending(a => a.UygulamaTarihi)
            .ToList());

    /// <summary>Sonraki aşısına belirtilen günden az kalanlar, en yakını önce.</summary>
    public List<AsiKaydi> Yaklasanlar(int gunIcinde = 30, DateTime? bugun = null)
        => Calistir(db => GuncelKayitlar(db)
            .Where(a => a.YaklasiyorMu(gunIcinde, bugun))
            .OrderBy(a => a.SonrakiTarih)
            .ToList());

    /// <summary>Sonraki aşı tarihi geçmiş olanlar, en çok geciken önce.</summary>
    public List<AsiKaydi> Gecikmisler(DateTime? bugun = null)
        => Calistir(db => GuncelKayitlar(db)
            .Where(a => a.GecikmisMi(bugun))
            .OrderBy(a => a.SonrakiTarih)
            .ToList());

    /// <summary>
    /// Her hayvan + aşı çifti için sadece en son kayıt. Hayvan yeniden aşılandıysa
    /// eski kaydın tarihi geçmiş olsa bile "gecikmiş" sayılmaz.
    /// </summary>
    private static List<AsiKaydi> GuncelKayitlar(VetNovaDbContext db)
        => KayitSorgusu(db)
            .ToList()
            .GroupBy(a => (a.HayvanId, a.AsiId))
            .Select(grup => grup.OrderByDescending(a => a.UygulamaTarihi).First())
            .ToList();

    private static IQueryable<AsiKaydi> KayitSorgusu(VetNovaDbContext db)
        => db.AsiKayitlari.AsNoTracking()
            .Include(a => a.Hayvan).ThenInclude(h => h.Sahip)
            .Include(a => a.Asi)
            .Include(a => a.Veteriner);

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Asi asi, Asi? mevcut)
    {
        if (db.Asilar.Any(a => a.Ad == asi.Ad && a.Id != asi.Id))
            throw new GecersizVeriException("Aşı adı", $"\"{asi.Ad}\" adlı bir aşı zaten tanımlı.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Asi asi)
    {
        int kayit = db.AsiKayitlari.Count(a => a.AsiId == asi.Id);
        if (kayit > 0)
            throw new GecersizVeriException($"\"{asi.Ad}\" silinemez: {kayit} aşı kaydında kullanılmış.");
    }
}
