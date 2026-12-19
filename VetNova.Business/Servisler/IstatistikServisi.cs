using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// İstatistikler ekranının sayıları. Faturalar fatura tarihine, muayeneler muayene tarihine, yeni hastalar kayıt
/// tarihine göre sayılır; Faturalar ekranı ve ana ekran da aynı tarihleri kullandığı için sayılar birbirini tutar.
/// </summary>
public class IstatistikServisi : ServisTemeli
{
    public const int EnFazlaIslem = 5;

    /// <summary>Bundan fazla hekim varsa kalanlar "Diğer" çubuğunda toplanır (grafik okunur kalsın, toplam değişmesin).</summary>
    public const int EnFazlaHekim = 5;

    public IstatistikServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    /// <param name="bugun">Testler "bugün"ü sabitleyebilsin diye; verilmezse gerçek bugün.</param>
    public IstatistikOzeti Getir(IstatistikDonemi donem, DateTime? bugun = null)
        => Calistir(db =>
        {
            var gun = (bugun ?? DateTime.Today).Date;
            var aralik = DonemKurali.Aralik(donem, gun);
            var onceki = DonemKurali.OncekiAralik(donem, gun);

            var faturalar = Faturalar(db, aralik);
            var oncekiFaturalar = Faturalar(db, onceki);
            int muayene = Muayeneler(db, aralik).Count();
            int oncekiMuayene = Muayeneler(db, onceki).Count();
            int yeniHasta = YeniHasta(db, aralik);
            int oncekiYeniHasta = YeniHasta(db, onceki);

            return new IstatistikOzeti
            {
                Donem = donem,
                Aralik = aralik,
                FaturaSayisi = faturalar.Count,
                Kesilen = new(faturalar.Sum(f => f.Toplam), oncekiFaturalar.Sum(f => f.Toplam), oncekiFaturalar.Count),
                Odenen = new(faturalar.Sum(f => f.Odenen), oncekiFaturalar.Sum(f => f.Odenen), oncekiFaturalar.Count),
                Muayene = new(muayene, oncekiMuayene, oncekiMuayene),
                YeniHasta = new(yeniHasta, oncekiYeniHasta, oncekiYeniHasta),
                ParaDilimleri = DonemKurali.Dilimler(donem, gun).Select(d =>
                {
                    var dilim = faturalar.Where(f => d.Aralik.Icerir(f.Tarih)).ToList();
                    return new ParaDilimi(d.Ad, dilim.Sum(f => f.Toplam), dilim.Sum(f => f.Odenen));
                }).ToList(),
                TureGoreHasta = TureGore(db, aralik),
                EnSikIslemler = Islemler(db, aralik),
                HekimeGoreMuayene = HekimeGore(db, aralik),
            };
        });

    private sealed record FaturaTutari(DateTime Tarih, decimal Toplam, decimal Odenen);

    private static List<FaturaTutari> Faturalar(VetNovaDbContext db, TarihAraligi a)
        => db.Faturalar.AsNoTracking()
            .Where(f => f.Tarih >= a.Baslangic && f.Tarih < a.Bitis)
            .Select(f => new FaturaTutari(f.Tarih, f.Toplam, f.Odenen))
            .ToList();

    private static IQueryable<Muayene> Muayeneler(VetNovaDbContext db, TarihAraligi a)
        => db.Muayeneler.AsNoTracking().Where(m => m.Tarih >= a.Baslangic && m.Tarih < a.Bitis);

    private static int YeniHasta(VetNovaDbContext db, TarihAraligi a)
        => db.Hayvanlar.Count(h => h.OlusturmaTarihi >= a.Baslangic && h.OlusturmaTarihi < a.Bitis);

    private static List<GrafikSatiri> TureGore(VetNovaDbContext db, TarihAraligi a)
        => Muayeneler(db, a)
            .Select(m => new { m.HayvanId, m.Hayvan.Tur })
            .Distinct()
            .ToList()
            .GroupBy(h => h.Tur)
            .Select(g => new GrafikSatiri(g.Key.GorunenAd(), g.Count()))
            .OrderByDescending(s => s.Sayi).ThenBy(s => s.Ad, StringComparer.CurrentCulture)
            .ToList();

    private static List<GrafikSatiri> Islemler(VetNovaDbContext db, TarihAraligi a)
        => Muayeneler(db, a)
            .SelectMany(m => m.Kalemler)
            .Where(k => k.Hizmet is Islem)
            .GroupBy(k => new { k.HizmetId, k.Hizmet.Ad })
            .Select(g => new { g.Key.Ad, Sayi = g.Count() })
            .ToList()
            .OrderByDescending(s => s.Sayi).ThenBy(s => s.Ad, StringComparer.CurrentCulture)
            .Take(EnFazlaIslem)
            .Select(s => new GrafikSatiri(s.Ad, s.Sayi))
            .ToList();

    private static List<GrafikSatiri> HekimeGore(VetNovaDbContext db, TarihAraligi a)
    {
        var sayilar = Muayeneler(db, a)
            .GroupBy(m => m.VeterinerId)
            .Select(g => new { VeterinerId = g.Key, Sayi = g.Count() })
            .ToList();
        var hekimler = db.Veterinerler.AsNoTracking().ToList().ToDictionary(v => v.Id, v => v.GosterimAdi());

        var satirlar = sayilar
            .Select(s => new GrafikSatiri(hekimler[s.VeterinerId], s.Sayi))
            .OrderByDescending(s => s.Sayi).ThenBy(s => s.Ad, StringComparer.CurrentCulture)
            .ToList();
        if (satirlar.Count <= EnFazlaHekim + 1)
            return satirlar;
        var diger = satirlar.Skip(EnFazlaHekim).Sum(s => s.Sayi);
        return [.. satirlar.Take(EnFazlaHekim), new GrafikSatiri("Diğer", diger)];
    }
}
