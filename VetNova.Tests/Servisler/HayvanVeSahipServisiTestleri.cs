using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

[Collection(VeritabaniKoleksiyonu.Ad)]
public class HayvanVeSahipServisiTestleri : VeritabaniTestiTemeli
{
    private readonly HayvanServisi _hayvanlar;
    private readonly SahipServisi _sahipler;

    public HayvanVeSahipServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _hayvanlar = new HayvanServisi(Fabrika);
        _sahipler = new SahipServisi(Fabrika);
    }

    [Fact]
    public void Muayenesi_ve_asisi_olan_hayvan_silinemez()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _hayvanlar.Sil(HayvanId("Duman")));
        Assert.StartsWith("Duman silinemez", hata.Message);
        Assert.Contains("muayene", hata.Message);
        Assert.Contains("aşı kaydı", hata.Message);
    }

    [Fact]
    public void Tibbi_kaydi_olmayan_hayvan_silinebilir()
    {
        var hayvan = new Hayvan { SahipId = SahipId("Mehmet Öztürk"), Ad = "Silinecek", Tur = HayvanTuru.Kemirgen };
        _hayvanlar.Ekle(hayvan);

        _hayvanlar.Sil(hayvan.Id);

        Assert.False(Bul(db => db.Hayvanlar.Any(h => h.Id == hayvan.Id)));
    }

    [Fact]
    public void Ayni_mikrocip_numarasi_ikinci_hayvana_verilemez()
    {
        var hayvan = new Hayvan { SahipId = SahipId("Ayşe Kılıç"), Ad = "Çakma", Tur = HayvanTuru.Kopek, MikrocipNo = "900123456789001" };

        var hata = Assert.Throws<GecersizVeriException>(() => _hayvanlar.Ekle(hayvan));
        Assert.Contains("Duman", hata.Message);
    }

    [Fact]
    public void Sahibi_secilmemis_hayvan_eklenemez()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _hayvanlar.Ekle(new Hayvan { Ad = "Sahipsiz" }));
        Assert.Equal("Sahip", hata.AlanAdi);
    }

    [Fact]
    public void Hasta_karti_hayvanin_tum_gecmisini_getirir()
    {
        var duman = _hayvanlar.HastaKartiGetir(HayvanId("Duman"));

        Assert.Equal("Can Yıldız", duman.Sahip.AdSoyad);
        var eskiMuayene = Assert.Single(duman.Muayeneler, m => m.Tarih.Date == new DateTime(2026, 5, 12));
        Assert.Equal("Dr. Ahmet Kaya", eskiMuayene.Veteriner.GosterimAdi());
        Assert.Contains(eskiMuayene.Kalemler, k => k.Hizmet is Ilac && k.Hizmet.Ad.StartsWith("Karprofen"));
        Assert.NotNull(eskiMuayene.Fatura);
        Assert.Contains(duman.AsiKayitlari, a => a.Asi.Ad == "Kuduz");
    }

    [Fact]
    public void Guncelleme_iliskili_kayitlari_degistirmez()
    {
        var limon = _hayvanlar.Listele().Single(h => h.Ad == "Limon");
        limon.Kilo = 0.036m;
        limon.Sahip.AdSoyad = "Bu değişmemeli"; // Sahip nesnesindeki değişiklik kaydedilmemeli.

        _hayvanlar.Guncelle(limon);

        Assert.Equal(0.036m, Bul(db => db.Hayvanlar.Single(h => h.Ad == "Limon").Kilo));
        Assert.True(Bul(db => db.Sahipler.Any(s => s.AdSoyad == "Zeynep Arslan")));
    }

    [Fact]
    public void Telefonu_olmayan_sahip_eklenemez()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _sahipler.Ekle(new Sahip { AdSoyad = "Telefonsuz Kişi" }));
        Assert.Equal("Telefon", hata.AlanAdi);
    }

    [Fact]
    public void Hayvani_olan_sahip_silinemez()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _sahipler.Sil(SahipId("Zeynep Arslan")));
        Assert.Contains("kayıtlı hayvanı var", hata.Message);
    }

    [Fact]
    public void Sahip_adina_veya_telefonuna_gore_aranabilir()
    {
        Assert.Contains(_sahipler.Ara("Yıldız"), s => s.AdSoyad == "Can Yıldız");
        Assert.Contains(_sahipler.Ara("000 20 02"), s => s.AdSoyad == "Zeynep Arslan");
    }

    [Fact]
    public void Muayenede_kullanilmis_hizmet_silinemez()
    {
        var hizmetler = new HizmetServisi(Fabrika);
        var hata = Assert.Throws<GecersizVeriException>(() => hizmetler.Sil(HizmetId("Röntgen")));
        Assert.Contains("muayenede kullanılmış", hata.Message);
    }

    [Fact]
    public void Hizmetin_turu_sonradan_degistirilemez()
    {
        var hizmetler = new HizmetServisi(Fabrika);
        var rontgen = hizmetler.Getir(HizmetId("Röntgen"));
        var ilacOlarak = new Ilac { Id = rontgen.Id, Ad = rontgen.Ad, BirimFiyat = rontgen.BirimFiyat };

        var hata = Assert.Throws<GecersizVeriException>(() => hizmetler.Guncelle(ilacOlarak));
        Assert.Equal("Tür", hata.AlanAdi);
    }
}
