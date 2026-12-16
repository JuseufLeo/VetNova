using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

[Collection(VeritabaniKoleksiyonu.Ad)]
public class AsiVeOzetServisiTestleri : VeritabaniTestiTemeli
{
    private readonly AsiServisi _asilar;

    public AsiVeOzetServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _asilar = new AsiServisi(Fabrika);
    }

    [Fact]
    public void Asi_uygulaninca_sonraki_tarih_otomatik_hesaplanir()
    {
        var kayit = _asilar.AsiUygula(HayvanId("Pamuk"), AsiId("İç parazit uygulaması"), DrElif, DateTime.Today);

        Assert.Equal(DateTime.Today.AddDays(90), kayit.SonrakiTarih);
    }

    [Fact]
    public void Yeniden_asilanan_hayvan_gecikmis_listesinden_cikar()
    {
        bool MiaGecikmisMi() => _asilar.Gecikmisler().Any(a => a.Hayvan.Ad == "Mia" && a.Asi.Ad == "Karma aşı (kedi)");

        Assert.True(MiaGecikmisMi());

        _asilar.AsiUygula(HayvanId("Mia"), AsiId("Karma aşı (kedi)"), DrAhmet);

        Assert.False(MiaGecikmisMi());
    }

    [Fact]
    public void Asisi_yaklasanlar_listelenir()
    {
        var yaklasanlar = _asilar.Yaklasanlar(30);

        Assert.Contains(yaklasanlar, a => a.Hayvan.Ad == "Duman" && a.Asi.Ad == "Kuduz");
        Assert.All(yaklasanlar, a => Assert.InRange(a.SonrakiTarih!.Value, DateTime.Today, DateTime.Today.AddDays(30)));
    }

    [Fact]
    public void Kullanilmis_asi_tanimi_silinemez()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _asilar.Sil(AsiId("Kuduz")));
        Assert.Contains("Kuduz", hata.Message);
    }

    [Fact]
    public void Ayni_adla_ikinci_asi_tanimlanamaz()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _asilar.Ekle(new Asi { Ad = "Kuduz", TekrarGun = 365 }));
        Assert.Equal("Aşı adı", hata.AlanAdi);
    }

    [Fact]
    public void Pano_ozeti_ana_ekran_bilgilerini_hesaplar()
    {
        var pano = new OzetServisi(Fabrika).PanoyuGetir();

        // Örnek veride Duman bugün "Geldi" durumunda: sıradaki hasta o.
        Assert.Equal("Duman", pano.SiradakiHasta?.Hayvan.Ad);
        Assert.True(pano.KayitliHastaSayisi >= 8);
        Assert.True(pano.BekleyenOdemeSayisi >= 1 && pano.BekleyenOdemeTutari > 0);
        Assert.True(pano.AsisiYaklasanSayisi >= 1);

        // Haftalık grafik: son 7 günün hepsi, hasta olmayan günler 0 ile.
        Assert.Equal(7, pano.HaftalikHastaSayisi.Count);
        Assert.Equal(DateTime.Today, pano.HaftalikHastaSayisi.Keys.Max());
        Assert.True(pano.HaftalikHastaSayisi[DateTime.Today] >= 1); // Bugün Boncuk muayene edildi.
    }
}
