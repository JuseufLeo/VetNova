using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Ana ekran (pano) için tüm sayıları tek seferde hesaplar.</summary>
public class OzetServisi : ServisTemeli
{
    public OzetServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    public PanoOzeti PanoyuGetir(DateTime? simdi = null)
    {
        var bugun = (simdi ?? DateTime.Now).Date;

        // Aşı listelerinin kuralları AsiServisi'nde; aynısını burada tekrar yazmak yerine onu kullanıyoruz.
        var asiServisi = new AsiServisi(ContextFabrikasi);
        int yaklasan = asiServisi.Yaklasanlar(bugun: bugun).Count;
        int gecikmis = asiServisi.Gecikmisler(bugun).Count;

        return Calistir(db =>
        {
            var bugunku = db.Randevular.AsNoTracking()
                .Include(r => r.Hayvan).ThenInclude(h => h.Sahip)
                .Include(r => r.Veteriner)
                .Where(r => r.Tarih >= bugun && r.Tarih < bugun.AddDays(1))
                .OrderBy(r => r.Tarih)
                .ToList();

            var siradaki = bugunku.FirstOrDefault(r => r.Durum == RandevuDurumu.Geldi)
                        ?? bugunku.FirstOrDefault(r => r.Durum == RandevuDurumu.Bekliyor);

            var bekleyenler = db.Faturalar.AsNoTracking()
                .Where(f => f.Durum != FaturaDurumu.Odendi)
                .Select(f => new { f.Toplam, f.Odenen })
                .ToList();

            var ayBasi = new DateTime(bugun.Year, bugun.Month, 1);
            var haftalik = HaftalikSayilar(db, bugun);
            int gecenHafta = db.Muayeneler.Count(m => m.Tarih >= bugun.AddDays(-13) && m.Tarih < bugun.AddDays(-6));

            return new PanoOzeti
            {
                SiradakiHasta = siradaki,
                BugununAkisi = bugunku,
                BugunkuRandevuSayisi = bugunku.Count(r => r.Durum != RandevuDurumu.Iptal),
                TamamlananRandevuSayisi = bugunku.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                AsisiYaklasanSayisi = yaklasan,
                AsisiGecikmisSayisi = gecikmis,
                BekleyenOdemeSayisi = bekleyenler.Count,
                BekleyenOdemeTutari = bekleyenler.Sum(f => f.Toplam - f.Odenen),
                KayitliHastaSayisi = db.Hayvanlar.Count(),
                BuAyYeniHastaSayisi = db.Hayvanlar.Count(h => h.OlusturmaTarihi >= ayBasi),
                HaftalikHastaSayisi = haftalik,
                GecenHaftaHastaSayisi = gecenHafta,
                HaftalikDegisimYuzdesi = DegisimYuzdesi(haftalik.Values.Sum(), gecenHafta),
            };
        });
    }

    /// <summary>Bu hafta ile geçen hafta arasındaki yüzde değişim (ör. 18 → "+18%"). Geçen hafta hiç hasta yoksa hesaplanamaz (null).</summary>
    public static int? DegisimYuzdesi(int buHafta, int gecenHafta)
        => gecenHafta == 0 ? null : (int)Math.Round((buHafta - gecenHafta) * 100.0 / gecenHafta);

    /// <summary>Son 7 gün (bugün dahil); hiç muayene olmayan günler de 0 ile listede yer alır.</summary>
    private static Dictionary<DateTime, int> HaftalikSayilar(VetNovaDbContext db, DateTime bugun)
    {
        var ilkGun = bugun.AddDays(-6);

        var sayilar = new Dictionary<DateTime, int>();
        for (int i = 0; i < 7; i++)
            sayilar[ilkGun.AddDays(i)] = 0;

        var tarihler = db.Muayeneler.AsNoTracking()
            .Where(m => m.Tarih >= ilkGun && m.Tarih < bugun.AddDays(1))
            .Select(m => m.Tarih)
            .ToList();

        foreach (var tarih in tarihler)
            sayilar[tarih.Date]++;

        return sayilar;
    }
}
