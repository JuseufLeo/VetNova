using VetNova.Business;

namespace VetNova.Tests;

/// <summary>Asistanın veritabanındaki gerçek geçmişi kullandığını, sahte sağlayıcıyla kontrol eder.</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class YapayZekaAsistaniTestleri : VeritabaniTestiTemeli
{
    public YapayZekaAsistaniTestleri(TestVeritabani vt) : base(vt) { }

    [Fact]
    public async Task Asistan_veritabanindaki_gecmisi_kullanir_ama_sahip_bilgisi_gondermez()
    {
        var muayeneler = new MuayeneServisi(Fabrika);
        var acik = muayeneler.AcilMuayeneBaslat(HayvanId("Duman"), DrAhmet, "Sol arka bacakta topallama");
        var guncel = muayeneler.Getir(acik.Id);
        guncel.HekimNotu = "3 gündür sol arka topallıyor, diz hassas";
        muayeneler.Guncelle(guncel);

        var yz = new SahteYapayZeka(Senaryolar.GecerliCevap);
        var taslak = await new YapayZekaAsistani(yz, Fabrika).MuayeneTaslagiHazirlaAsync(acik.Id);

        Assert.Contains("12.05.2026", yz.SonKullaniciMesaji);
        Assert.DoesNotContain("Can Yıldız", yz.SonKullaniciMesaji);
        Assert.DoesNotContain("0555 000 20 01", yz.SonKullaniciMesaji);
        Assert.Contains(taslak.Uyarilar, u => u.Tur == UyariTuru.TekrarlayanSikayet && u.Mesaj.Contains("12.05.2026"));
        Assert.StartsWith("Sayın Can Yıldız,", taslak.SahipMesaji);

        // Taslak kendiliğinden kaydedilmedi.
        Assert.Null(muayeneler.DetayGetir(acik.Id).YzTibbiKayit);
    }

    [Fact]
    public void Kural_uyarilari_yapay_zeka_olmadan_da_alinabilir()
    {
        var muayeneler = new MuayeneServisi(Fabrika);
        var acik = muayeneler.AcilMuayeneBaslat(HayvanId("Duman"), DrAhmet, "Sol arka bacakta topallama");

        var uyarilar = new YapayZekaAsistani(new SahteYapayZeka("kullanılmamalı"), Fabrika).KuralUyarilari(acik.Id);

        Assert.Contains(uyarilar, u => u.Tur == UyariTuru.TekrarlayanSikayet);
    }
}
