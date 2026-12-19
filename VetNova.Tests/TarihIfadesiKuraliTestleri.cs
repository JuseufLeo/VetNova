using VetNova.Business;

namespace VetNova.Tests;

/// <summary>Arama cümlesindeki tarih ifadeleri: günleri yapay zeka değil, bizim kodumuz hesaplar.</summary>
public class TarihIfadesiKuraliTestleri
{
    private static readonly DateTime Cumartesi = new(2026, 12, 19);

    [Theory]
    [InlineData("geçen ay kusma şikayetiyle gelen kediler", "Kasım 2026", "2026-11-01", "2026-12-01")]
    [InlineData("gecen ay gelen kopekler", "Kasım 2026", "2026-11-01", "2026-12-01")]
    [InlineData("bu hafta gelen kuşlar", "Bu hafta", "2026-12-14", "2026-12-20")]
    [InlineData("geçen hafta gelenler", "Geçen hafta", "2026-12-07", "2026-12-14")]
    [InlineData("son 10 günde öksürükle gelenler", "Son 10 gün", "2026-12-10", "2026-12-20")]
    [InlineData("son iki haftada gelenler", "Son 2 hafta", "2026-12-06", "2026-12-20")]
    [InlineData("kasımda ishal olan köpek ve kediler", "Kasım 2026", "2026-11-01", "2026-12-01")]
    [InlineData("geçen yıl kasımda gelenler", "Kasım 2025", "2025-11-01", "2025-12-01")]
    [InlineData("ekim 2025 ishal", "Ekim 2025", "2025-10-01", "2025-11-01")]
    [InlineData("bu ay gelenler", "Aralık 2026", "2026-12-01", "2026-12-20")]
    [InlineData("bugünkü hastalar", "Bugün", "2026-12-19", "2026-12-20")]
    [InlineData("dün gelenler", "Dün", "2026-12-18", "2026-12-19")]
    [InlineData("12.11.2026 tarihinde gelenler", "12.11.2026", "2026-11-12", "2026-11-13")]
    public void Ifade_dogru_gunlere_cevrilir(string cumle, string ad, string baslangic, string bitis)
    {
        var tarih = TarihIfadesiKurali.Coz(TarihIfadesiKurali.CumledenBul(cumle), Cumartesi);

        Assert.Equal(new AramaTarihi(ad, new(DateTime.Parse(baslangic), DateTime.Parse(bitis))), tarih);
    }

    [Fact]
    public void Ocakta_gecen_ay_onceki_yilin_aralik_ayidir_ve_yilsiz_ay_gelecekte_kalmaz()
    {
        var ocak = new DateTime(2027, 1, 4); // Pazartesi
        Assert.Equal("Aralık 2026", TarihIfadesiKurali.Coz("gecen_ay", ocak)!.Ad);
        Assert.Equal("Kasım 2026", TarihIfadesiKurali.Coz("ay:11", ocak)!.Ad);
        Assert.Equal(new(ocak, ocak.AddDays(1)), TarihIfadesiKurali.Coz("bu_hafta", ocak)!.Aralik);
    }

    [Theory]
    [InlineData("topallayan köpekler")]
    [InlineData("2 gündür ishal olanlar")] // Şikayetin süresi, tarih aralığı değil
    [InlineData("ayla hanımın kedisi")]
    public void Tarih_yoksa_uydurulmaz(string cumle) => Assert.Null(TarihIfadesiKurali.CumledenBul(cumle));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ay:13")]
    [InlineData("son_gun:0")]
    [InlineData("gecen_bahar")]
    [InlineData("gun:2026-2-31")]
    public void Taninmayan_kod_kabul_edilmez(string? kod) => Assert.Null(TarihIfadesiKurali.Coz(kod, Cumartesi));

    [Fact]
    public void Etiketler_tek_tek_kaldirilabilir()
    {
        var suzgec = new AramaSuzgeci
        {
            Turler = [Entities.HayvanTuru.Kedi, Entities.HayvanTuru.Kopek], Sikayetler = ["kusma"], Odeme = OdemeOlcutu.Odenmemis,
            Tarih = TarihIfadesiKurali.Coz("gecen_ay", Cumartesi), Sahipler = ["Zeynep"], AsiDurumlari = [Entities.AsiDurumu.Gecikti],
            Hastalar = ["Mia"], Numaralar = ["0555"],
        };
        Assert.Contains("Tür: Kedi", suzgec.Etiketler.Select(e => e.Metin));
        Assert.Contains("Kasım 2026", suzgec.Etiketler.Select(e => e.Metin));

        while (!suzgec.Bos)
        {
            var etiket = suzgec.Etiketler[0];
            var sonra = suzgec.Kaldir(etiket);
            Assert.Equal(suzgec.Etiketler.Skip(1), sonra.Etiketler);
            suzgec = sonra;
        }
    }
}
