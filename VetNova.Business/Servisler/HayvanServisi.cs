using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Hastalarla (hayvanlarla) ilgili işlemler ve kurallar.</summary>
public class HayvanServisi : BaseServis<Hayvan>
{
    public HayvanServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Hayvan";

    /// <summary>Hayvanlar, sahipleriyle birlikte ve ada göre sıralı.</summary>
    protected override List<Hayvan> ListeyiGetir(VetNovaDbContext db, IRepository<Hayvan> depo)
        => depo.Listele(null, h => h.Sahip).OrderBy(h => h.Ad).ToList();

    public List<Hayvan> SahibininHayvanlari(int sahipId)
        => Calistir(db => new Repository<Hayvan>(db).Listele(h => h.SahipId == sahipId).OrderBy(h => h.Ad).ToList());

    /// <summary>
    /// Hasta kartı için hayvanın tüm geçmişini tek seferde getirir:
    /// sahibi, muayeneleri (hekim, işlemler, fatura), aşıları ve randevuları. Listeler yeniden eskiye sıralıdır.
    /// </summary>
    public Hayvan HastaKartiGetir(int id)
        => Calistir(db =>
        {
            var hayvan = db.Hayvanlar.AsNoTracking()
                .AsSplitQuery() // Çok sayıda ilişkili liste var; tek dev sorgu yerine birkaç küçük sorgu daha hızlıdır.
                .Include(h => h.Sahip)
                .Include(h => h.Muayeneler).ThenInclude(m => m.Veteriner)
                .Include(h => h.Muayeneler).ThenInclude(m => m.Kalemler).ThenInclude(k => k.Hizmet)
                .Include(h => h.Muayeneler).ThenInclude(m => m.Fatura)
                .Include(h => h.AsiKayitlari).ThenInclude(a => a.Asi)
                .Include(h => h.AsiKayitlari).ThenInclude(a => a.Veteriner)
                .Include(h => h.Randevular).ThenInclude(r => r.Veteriner)
                .FirstOrDefault(h => h.Id == id)
                ?? throw Bulunamadi();

            hayvan.Muayeneler = hayvan.Muayeneler.OrderByDescending(m => m.Tarih).ToList();
            hayvan.AsiKayitlari = hayvan.AsiKayitlari.OrderByDescending(a => a.UygulamaTarihi).ToList();
            hayvan.Randevular = hayvan.Randevular.OrderByDescending(r => r.Tarih).ToList();
            return hayvan;
        });

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Hayvan hayvan, Hayvan? mevcut)
    {
        if (!db.Sahipler.Any(s => s.Id == hayvan.SahipId))
            throw new GecersizVeriException("Sahip", "Lütfen hayvanın sahibini seçin.");

        if (hayvan.MikrocipNo is not null)
        {
            var ayniCipli = db.Hayvanlar.AsNoTracking()
                .FirstOrDefault(h => h.MikrocipNo == hayvan.MikrocipNo && h.Id != hayvan.Id);
            if (ayniCipli is not null)
                throw new GecersizVeriException("Mikroçip", $"Bu mikroçip numarası başka bir hayvana ({ayniCipli.Ad}) kayıtlı.");
        }
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Hayvan hayvan)
    {
        int muayene = db.Muayeneler.Count(m => m.HayvanId == hayvan.Id);
        int asi = db.AsiKayitlari.Count(a => a.HayvanId == hayvan.Id);
        if (muayene == 0 && asi == 0)
            return; // Tıbbi kaydı yok; randevuları varsa onlarla birlikte silinir.

        var parcalar = new List<string>();
        if (muayene > 0) parcalar.Add($"{muayene} muayene");
        if (asi > 0) parcalar.Add($"{asi} aşı kaydı");

        throw new GecersizVeriException(
            $"{hayvan.Ad} silinemez: {string.Join(" ve ", parcalar)} var. Tıbbi kayıtlar korunmalıdır.");
    }
}
