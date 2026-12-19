using VetNova.Business;

namespace VetNova.Tests;

/// <summary>Arama cümlesinden sahip adı, telefon ve hasta adının bu bilgisayarda ayrılması.</summary>
public class AramaCumlesiTestleri
{
    private static readonly string[] Sahipler = ["Zeynep Arslan", "Can Yıldız", "Sevgi Ateş", "Oğuz Tan", "Ayşe Kılıç", "Ahmet Işık", "Kasım Er"];
    private static readonly string[] Hastalar = ["Mia", "Duman", "Pamuk"];

    private static AramaCumlesi Ayikla(string cumle) => AramaCumlesi.Ayikla(cumle, Sahipler, Hastalar);

    [Theory]
    [InlineData("Zeynep Arslan'ın hayvanları", "[sahip] hayvanları", "Zeynep Arslan")]
    [InlineData("zeynep arslanın kusan kedisi", "[sahip] kusan kedisi", "Zeynep Arslan")]
    [InlineData("ZEYNEP ARSLAN kedisi", "[sahip] kedisi", "Zeynep Arslan")]
    [InlineData("Zeynebin kusan kedisi", "[sahip] kusan kedisi", "Zeynep")]
    [InlineData("kusan kedisi olan zeynepten", "kusan kedisi olan [sahip]", "Zeynep")]
    [InlineData("arslanların kedisi", "[sahip] kedisi", "Arslan")]
    [InlineData("Ahmedin köpeği", "[sahip] köpeği", "Ahmet")]
    [InlineData("ayse kilic'in kedisi", "[sahip] kedisi", "Ayşe Kılıç")]
    [InlineData("Ahmet Işığın kedisi", "[sahip] kedisi", "Ahmet Işık")]
    [InlineData("sevgi ateşin köpeği", "[sahip] köpeği", "Sevgi Ateş")]
    [InlineData("Ateş Hanım'ın köpeği", "[sahip] Hanım'ın köpeği", "Ateş")]
    [InlineData("geçen ay gelen Kasım Bey", "geçen ay gelen [sahip] Bey", "Kasım")]
    public void Sahip_adi_ekli_de_olsa_ayrilir(string cumle, string gidecek, string sahip)
    {
        var sonuc = Ayikla(cumle);
        Assert.Equal(gidecek, sonuc.GidecekMetin);
        Assert.Equal([sahip], sonuc.Kisiler.Sahipler);
        Assert.True(sonuc.InterneteGidebilir);
    }

    [Theory]
    [InlineData("ateşi olan köpekler")]
    [InlineData("tanısı gastrit olan kediler")] // "Oğuz Tan" + ı değil
    [InlineData("kasımda ishal olan köpek ve kediler")]
    [InlineData("geçen ay kusma şikayetiyle gelen kediler")]
    [InlineData("son 10 günde öksürükle gelenler")]
    [InlineData("12.11.2026 tarihinde gelen kuşlar")]
    [InlineData("kasım 2026 kusan kediler")]
    [InlineData("borcu olan kedi sahipleri")]
    [InlineData("aşısı geciken köpekler")]
    [InlineData("ödenmemiş faturası olan hastalar")]
    [InlineData("topallayan köpekler")]
    [InlineData("bu hafta gelen kuşlar")]
    public void Gunluk_kelimeler_ad_sanilmaz_ve_bilinir(string cumle)
    {
        var sonuc = Ayikla(cumle);
        Assert.Equal(cumle, sonuc.GidecekMetin);
        Assert.True(sonuc.Kisiler.Bos);
        Assert.True(sonuc.InterneteGidebilir, string.Join(", ", sonuc.Bilinmeyenler));
    }

    [Theory]
    [InlineData("0555 000 20 01 numaralı", "05550002001")]
    [InlineData("+90 (555) 000-20-01 kusma", "905550002001")]
    [InlineData("telefonu 2001 olan", "2001")]
    [InlineData("çipi 900 123 456 789 001", "900123456789001")]
    [InlineData("2001 2002", "20012002")]
    public void Telefon_ve_mikrocip_ayrilir(string cumle, string numara)
    {
        // "2001" tek başına yıl da olabilir; "telefon" sözcüğü yanındaysa numaradır.
        var sonuc = Ayikla(cumle);
        Assert.Equal([numara], sonuc.Kisiler.Numaralar);
        Assert.DoesNotMatch(@"\d", sonuc.GidecekMetin);
    }

    [Theory]
    [InlineData("Hasan Bey'in köpeği", "[sahip] Bey'in köpeği", "Hasan")]
    [InlineData("hasan kara beyin köpeği", "[sahip] beyin köpeği", "hasan kara")]
    public void Kayitli_olmayan_kisi_de_gizlenir(string cumle, string gidecek, string sahip)
    {
        var sonuc = Ayikla(cumle);
        Assert.Equal(gidecek, sonuc.GidecekMetin);
        Assert.Equal([sahip], sonuc.Kisiler.Sahipler);
        Assert.False(sonuc.InterneteGidebilir);
    }

    [Theory]
    [InlineData("geçen ay gelen Hasan köpeği", "Hasan")]
    [InlineData("Hasan'ın köpeği", "Hasan")]
    [InlineData("zeynep kocabaşın kedisi", "kocabaşın")]
    [InlineData("ayse@ornek.com kedisi", "ornek")]
    public void Ad_olabilecek_kelime_hicbir_yapay_zekaya_gitmez(string cumle, string gizli)
    {
        var sonuc = Ayikla(cumle);
        Assert.DoesNotContain(gizli, sonuc.GidecekMetin);
        Assert.NotEmpty(sonuc.Gizlenenler);
        Assert.False(sonuc.InterneteGidebilir);
    }

    [Theory]
    [InlineData("hasanın köpeği")] // Küçük harfli, kayıtsız isim: yalnızca bu bilgisayardaki yapay zeka görür
    [InlineData("aylanın kedisi")]
    [InlineData("burnu akan kediler")]
    public void Taninmayan_kelime_varsa_cumle_internete_gidemez(string cumle) => Assert.False(Ayikla(cumle).InterneteGidebilir);

    [Fact]
    public void Hasta_adi_ayrilir()
    {
        var sonuc = Ayikla("Mia'nın kusma kaydı");
        Assert.Equal("[hasta] kusma kaydı", sonuc.GidecekMetin);
        Assert.Equal(["Mia"], sonuc.Kisiler.Hastalar);
        Assert.Equal(["Duman"], Ayikla("dumanın kusması").Kisiler.Hastalar);
    }
}
