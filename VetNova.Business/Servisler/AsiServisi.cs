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
    public List<AsiKaydi> Yaklasanlar(int gunIcinde = AsiDurumKurali.YaklasanGun, DateTime? bugun = null)
        => Calistir(db => GuncelKayitlar(db)
            .Where(a => AsiDurumKurali.Hesapla(a, bugun ?? DateTime.Today, gunIcinde) == AsiDurumu.Yaklasiyor)
            .OrderBy(a => a.SonrakiTarih)
            .ToList());

    /// <summary>Sonraki aşı tarihi geçmiş olanlar, en çok geciken önce.</summary>
    public List<AsiKaydi> Gecikmisler(DateTime? bugun = null)
        => Calistir(db => GuncelKayitlar(db)
            .Where(a => AsiDurumKurali.Hesapla(a, bugun ?? DateTime.Today) == AsiDurumu.Gecikti)
            .OrderBy(a => a.SonrakiTarih)
            .ToList());

    /// <summary>
    /// Aşılar ekranının listesi: her hayvan + aşı için en son kayıt; önce gecikenler, sonra yaklaşanlar.
    /// Arama hasta, sahip ve aşı adında yapılır.
    /// </summary>
    /// <param name="durumlar">Gösterilecek durumlar; verilmezse ya da boşsa hepsi.</param>
    /// <param name="bugun">Testler "bugün"ü sabitleyebilsin diye; verilmezse gerçek bugün.</param>
    public AsiListesi ListeGetir(string? aranan = null, IReadOnlyCollection<AsiDurumu>? durumlar = null, DateTime? bugun = null)
        => Calistir(db =>
        {
            var gun = (bugun ?? DateTime.Today).Date;
            var sonHatirlatmalar = db.AsiKayitlari.AsNoTracking()
                .Where(a => a.Hatirlatmalar.Any())
                .Select(a => new { a.Id, Son = a.Hatirlatmalar.Max(h => h.HazirlanmaTarihi) })
                .ToDictionary(x => x.Id, x => x.Son);

            var hepsi = GuncelKayitlar(db).Select(a => new AsiListesiSatiri
            {
                AsiKaydiId = a.Id,
                HayvanId = a.HayvanId,
                AsiId = a.AsiId,
                HastaAdi = a.Hayvan.Ad,
                HastaTuru = a.Hayvan.Tur,
                SahipId = a.Hayvan.SahipId,
                SahipAdi = a.Hayvan.Sahip.AdSoyad,
                AsiAdi = a.Asi.Ad,
                UygulamaTarihi = a.UygulamaTarihi,
                SonrakiTarih = a.SonrakiTarih,
                KalanGun = AsiDurumKurali.KalanGun(a, gun),
                Durum = AsiDurumKurali.Hesapla(a, gun),
                SonHatirlatma = sonHatirlatmalar.TryGetValue(a.Id, out var son) ? son : null,
            }).ToList();

            var metin = Kucult(aranan);
            return new AsiListesi
            {
                Sayilar = Enum.GetValues<AsiDurumu>().ToDictionary(d => d, d => hepsi.Count(s => s.Durum == d)),
                Satirlar = hepsi
                    .Where(s => durumlar is null or { Count: 0 } || durumlar.Contains(s.Durum))
                    .Where(s => metin.Length == 0 || new[] { s.HastaAdi, s.SahipAdi, s.AsiAdi }.Any(a => Kucult(a).Contains(metin)))
                    .OrderBy(s => s.Durum).ThenBy(s => s.SonrakiTarih ?? DateTime.MaxValue).ThenBy(s => s.HastaAdi)
                    .ToList(),
            };
        });

    private static readonly System.Globalization.CultureInfo Turkce = new("tr-TR");

    private static string Kucult(string? metin) => (metin ?? string.Empty).Trim().ToLower(Turkce);

    /// <summary>Her hayvan + aşı çiftinin en son kaydı (bkz. <see cref="AsiDurumKurali.EnSonKayitlar"/>).</summary>
    private static List<AsiKaydi> GuncelKayitlar(VetNovaDbContext db)
        => AsiDurumKurali.EnSonKayitlar(KayitSorgusu(db).ToList());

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
