using VetNova.Business;

namespace VetNova.Tests;

/// <summary>İstatistik dönemleri: hangi günler sayılır, neyle karşılaştırılır, yüzde ne zaman gösterilir.</summary>
public class DonemKuraliTestleri
{
    private static TarihAraligi A(string ilk, string sonGun) => new(DateTime.Parse(ilk), DateTime.Parse(sonGun).AddDays(1));

    [Theory]
    // Ay ortası: geçen ayın aynı günleri
    [InlineData(IstatistikDonemi.BuAy, "2026-12-19", "2026-12-01", "2026-11-01", "2026-11-19")]
    // Sunum günü, 31 Aralık: Kasım 30 gün
    [InlineData(IstatistikDonemi.BuAy, "2026-12-31", "2026-12-01", "2026-11-01", "2026-11-30")]
    // 31 Mart: Şubat kısa, bu aya taşmaz
    [InlineData(IstatistikDonemi.BuAy, "2027-03-31", "2027-03-01", "2027-02-01", "2027-02-28")]
    // Ocak: önceki ay geçen yılda
    [InlineData(IstatistikDonemi.BuAy, "2027-01-05", "2027-01-01", "2026-12-01", "2026-12-05")]
    [InlineData(IstatistikDonemi.Son3Ay, "2026-12-19", "2026-09-19", "2026-06-19", "2026-09-18")]
    [InlineData(IstatistikDonemi.Son3Ay, "2026-12-31", "2026-09-30", "2026-06-30", "2026-09-29")]
    [InlineData(IstatistikDonemi.BuYil, "2026-12-19", "2026-01-01", "2025-01-01", "2025-12-19")]
    [InlineData(IstatistikDonemi.BuYil, "2028-02-29", "2028-01-01", "2027-01-01", "2027-02-28")]
    public void Donem_ve_onceki_donem(IstatistikDonemi donem, string bugun, string bas, string oncekiBas, string oncekiSon)
    {
        var gun = DateTime.Parse(bugun).AddHours(15);

        Assert.Equal(A(bas, bugun), DonemKurali.Aralik(donem, gun));
        Assert.Equal(A(oncekiBas, oncekiSon), DonemKurali.OncekiAralik(donem, gun));
    }

    [Fact]
    public void Dilimler_her_gun_icin_donemi_bosluksuz_boler()
    {
        for (var gun = new DateTime(2026, 1, 1); gun < new DateTime(2028, 3, 5); gun = gun.AddDays(1))
        {
            foreach (var donem in Enum.GetValues<IstatistikDonemi>())
            {
                var aralik = DonemKurali.Aralik(donem, gun);
                var dilimler = DonemKurali.Dilimler(donem, gun).Select(d => d.Aralik).ToList();

                Assert.Equal(aralik.Baslangic, dilimler[0].Baslangic);
                Assert.Equal(aralik.Bitis, dilimler[^1].Bitis);
                Assert.All(dilimler.Zip(dilimler.Skip(1)), c => Assert.Equal(c.First.Bitis, c.Second.Baslangic));
                Assert.All(dilimler, d => Assert.True(d.Baslangic < d.Bitis));
            }
        }
    }

    [Fact]
    public void Dilim_adlari()
    {
        var bugun = new DateTime(2026, 12, 31);

        Assert.Equal(["1–7 Ara", "8–14 Ara", "15–21 Ara", "22–28 Ara", "29–31 Ara"],
            DonemKurali.Dilimler(IstatistikDonemi.BuAy, bugun).Select(d => d.Ad));
        Assert.Equal(["30 Eyl–29 Eki", "30 Eki–29 Kas", "30 Kas–31 Ara"],
            DonemKurali.Dilimler(IstatistikDonemi.Son3Ay, bugun).Select(d => d.Ad));
        Assert.Equal(12, DonemKurali.Dilimler(IstatistikDonemi.BuYil, bugun).Count);
    }

    [Theory]
    [InlineData(57, 0, 0, "önceki dönemde kayıt yok")]
    [InlineData(57, 1, 1, "önceki: 1")]   // "%5600 ↑" değil
    [InlineData(57, 4, 4, "önceki: 4")]
    [InlineData(6, 5, 5, "%20 ↑")]
    [InlineData(8, 10, 10, "%20 ↓")]
    [InlineData(10, 10, 10, "önceki dönemle aynı")]
    [InlineData(500, 0, 8, "önceki: 0")] // 8 fatura var ama hiç ödeme yok: yüzde hesaplanamaz
    public void Yuzde_yalnizca_anlamliysa_gosterilir(int simdiki, int onceki, int kayit, string beklenen)
        => Assert.Equal(beklenen, new DonemKarsilastirmasi(simdiki, onceki, kayit).Metin(s => s.ToString("0")));
}
