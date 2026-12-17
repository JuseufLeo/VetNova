using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Vital kutularındaki bilgi amaçlı etiketler (veritabanı gerekmez).</summary>
public class VitalKurallariTestleri
{
    [Theory]
    [InlineData(HayvanTuru.Kopek, VitalTuru.Ates, 38.5, "Normal")]
    [InlineData(HayvanTuru.Kopek, VitalTuru.Ates, 38.9, "Normal")]
    [InlineData(HayvanTuru.Kopek, VitalTuru.Ates, 39.6, "Hafif yüksek")]
    [InlineData(HayvanTuru.Kopek, VitalTuru.Ates, 40.5, "Yüksek")]
    [InlineData(HayvanTuru.Kedi, VitalTuru.Nabiz, 120, "Düşük")]
    [InlineData(HayvanTuru.Kedi, VitalTuru.Solunum, 24, "Normal")]
    public void Ture_gore_etiket_verir(HayvanTuru tur, VitalTuru vital, double deger, string beklenen)
        => Assert.Equal(beklenen, VitalKurallari.Degerlendir(tur, vital, (decimal)deger));

    [Fact]
    public void Deger_yoksa_ya_da_aralik_bilinmiyorsa_etiket_yoktur()
    {
        Assert.Null(VitalKurallari.Degerlendir(HayvanTuru.Kopek, VitalTuru.Ates, null));
        Assert.Null(VitalKurallari.Degerlendir(HayvanTuru.Kus, VitalTuru.Nabiz, 300));
    }

    [Fact]
    public void Kilo_degisimi_onceki_olcume_gore_yazilir()
    {
        Assert.Equal("Stabil", VitalKurallari.KiloDegisimi(4.2m, 4.25m));
        Assert.Equal("−%10", VitalKurallari.KiloDegisimi(3.6m, 4.0m));
        Assert.Equal("+%10", VitalKurallari.KiloDegisimi(4.4m, 4.0m));
        Assert.Null(VitalKurallari.KiloDegisimi(4.0m, null));
    }
}
