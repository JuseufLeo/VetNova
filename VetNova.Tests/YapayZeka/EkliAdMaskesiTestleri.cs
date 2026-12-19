using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Hekim notunda kesme işareti olmadan ek almış sahip adları da maskelenir.</summary>
public class EkliAdMaskesiTestleri
{
    private static string Maskele(string adSoyad, string metin)
        => new KisiselBilgiMaskesi([new Sahip { AdSoyad = adSoyad }], []).Uygula(metin);

    [Theory]
    [InlineData("Zeynep Arslan", "Zeynebin kedisi")]
    [InlineData("Zeynep Arslan", "Arslanların kedisi")]
    [InlineData("Ahmet Işık", "IŞIĞIN kedisi")]
    [InlineData("Ayşe Kılıç", "ayşenin kedisi")]
    [InlineData("Can Yıldız", "Yıldızdan kedisi")]
    public void Ekli_ad_maskelenir(string ad, string metin)
        => Assert.Equal($"{KisiselBilgiMaskesi.AdYeri} kedisi", Maskele(ad, metin));

    [Theory]
    [InlineData("Can Yıldız", "canı yanıyor, cana yakın")]
    [InlineData("Sevgi Ateş", "ateşi 39,2")]
    [InlineData("Ali Deniz", "alin bölgesi temiz")]
    public void Tibbi_metin_bozulmaz(string ad, string metin) => Assert.Equal(metin, Maskele(ad, metin));
}
