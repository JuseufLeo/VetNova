using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// Sütuna sığmayan değerler: kullanıcı "veritabanına bağlanılamadı" ya da İngilizce bir hata yerine
/// hangi alanın uzun / büyük olduğunu söyleyen Türkçe bir uyarı görmeli.
/// </summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class KayitSinirlariTestleri : VeritabaniTestiTemeli
{
    public KayitSinirlariTestleri(TestVeritabani testVeritabani) : base(testVeritabani)
    {
    }

    private Hayvan YeniHayvan(string ad) => new() { SahipId = SahipId("Can Yıldız"), Ad = ad, Tur = HayvanTuru.Kedi };

    [Fact]
    public void Cok_uzun_hayvan_adi_alan_adiyla_reddedilir()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => new HayvanServisi(Fabrika).Ekle(YeniHayvan(new string('a', 51))));

        Assert.Equal("Hayvanın adı", hata.AlanAdi); // Formda doğru kutu işaretlenir
        Assert.Equal("Hayvanın adı en fazla 50 karakter olabilir (yazılan: 51).", hata.Message);
    }

    [Fact]
    public void Sinirdaki_degerler_kaydedilir()
    {
        var hayvan = YeniHayvan(new string('s', 50));
        hayvan.Kilo = 9999.999m;
        var servis = new HayvanServisi(Fabrika);

        servis.Ekle(hayvan);

        Assert.Equal(9999.999m, Bul(db => db.Hayvanlar.Single(h => h.Id == hayvan.Id).Kilo));
        servis.Sil(hayvan.Id); // Veritabanını paylaşan diğer testler etkilenmesin
    }

    [Theory]
    [InlineData(99999)]
    [InlineData(9999.9996)] // 3 haneye yuvarlanınca 10000 olur
    public void Cok_buyuk_kilo_alan_adiyla_reddedilir(double kilo)
    {
        var hayvan = YeniHayvan("Dev");
        hayvan.Kilo = (decimal)kilo;

        var hata = Assert.Throws<GecersizVeriException>(() => new HayvanServisi(Fabrika).Ekle(hayvan));

        Assert.Equal("Kilo", hata.AlanAdi);
        Assert.Contains("çok büyük", hata.Message);
    }

    [Fact]
    public void Guncellemede_de_kontrol_edilir_ve_kayit_degismez()
    {
        var sahip = Bul(db => db.Sahipler.Single(s => s.AdSoyad == "Can Yıldız"));
        var eskiAdres = sahip.Adres;
        sahip.Adres = new string('x', 251);

        var hata = Assert.Throws<GecersizVeriException>(() => new SahipServisi(Fabrika).Guncelle(sahip));

        Assert.Equal("Adres", hata.AlanAdi);
        Assert.Equal(eskiAdres, Bul(db => db.Sahipler.Single(s => s.Id == sahip.Id).Adres));
    }
}
