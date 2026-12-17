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
    public void Hasta_listesi_sahip_ve_ziyaret_bilgisiyle_gelir()
    {
        var duman = Assert.Single(_hayvanlar.HastaListesi("Duman"));

        Assert.Equal("Can Yıldız", duman.SahipAdi);
        Assert.Equal("Golden Retriever", duman.IrkVeyaTur);
        Assert.True(duman.ZiyaretSayisi >= 1);
        Assert.NotNull(duman.SonZiyaret);
    }

    [Theory]
    [InlineData("duman")]          // Küçük harfle hayvan adı
    [InlineData("CAN YILDIZ")]     // Büyük harfle, Türkçe I/ı ile sahip adı
    [InlineData("0555 000 20 01")] // Sahibin telefonu
    [InlineData("900123456789001")] // Mikroçip numarası
    public void Hasta_listesinde_ad_sahip_telefon_ve_mikrocipe_gore_aranir(string arama)
        => Assert.Contains(_hayvanlar.HastaListesi(arama), s => s.Ad == "Duman");

    [Fact]
    public void Hasta_listesi_aramasiz_tum_hastalari_ada_gore_sirali_getirir()
    {
        var liste = _hayvanlar.HastaListesi();

        Assert.Equal(Bul(db => db.Hayvanlar.Count()), liste.Count);
        Assert.Equal(liste.Select(s => s.Ad).OrderBy(a => a, StringComparer.Create(new("tr-TR"), true)), liste.Select(s => s.Ad));
    }

    [Fact]
    public void Hasta_karti_sahibin_diger_hayvanlarini_ve_ziyaret_turunu_getirir()
    {
        var mia = _hayvanlar.HastaKartiGetir(HayvanId("Mia"));

        Assert.Contains(mia.Sahip.Hayvanlar, h => h.Ad == "Limon");
        Assert.Contains(mia.Muayeneler, m => m.Randevu is not null);
    }

    [Fact]
    public void Hasta_karti_bilgileri_bos_kilo_ve_dogum_tarihinde_hata_vermez()
    {
        var bilgi = new HastaKartiBilgileri(new Hayvan { Ad = "Tosbi", Tur = HayvanTuru.Surungen });

        Assert.Equal("—", bilgi.KiloMetni);
        Assert.Equal("Bilinmiyor", bilgi.YasMetni);
        Assert.Equal("—", bilgi.SonZiyaretMetni);
        Assert.Equal("Henüz ziyaret yok", bilgi.SonZiyaretAciklamasi);
        Assert.Contains("Yaş bilinmiyor", bilgi.KimlikSatiri);
        Assert.Empty(bilgi.AsiUyarilari);
    }

    [Fact]
    public void Hasta_karti_gecikmis_ve_yaklasan_asilari_once_gecikmis_olarak_siralar()
    {
        var bugun = new DateTime(2026, 12, 17);
        var kuduz = new Asi { Id = 1, Ad = "Kuduz", TekrarGun = 365 };
        var karma = new Asi { Id = 2, Ad = "Karma aşı", TekrarGun = 365 };
        var bronsin = new Asi { Id = 3, Ad = "Bronşin", TekrarGun = 180 };
        var hayvan = new Hayvan
        {
            Ad = "Duman", Kilo = 32.4m, DogumTarihi = new DateTime(2021, 3, 14),
            AsiKayitlari =
            [
                new() { AsiId = 1, Asi = kuduz, UygulamaTarihi = bugun.AddDays(-350), SonrakiTarih = bugun.AddDays(15) },
                new() { AsiId = 2, Asi = karma, UygulamaTarihi = bugun.AddDays(-370), SonrakiTarih = bugun.AddDays(-5) },
                new() { AsiId = 3, Asi = bronsin, UygulamaTarihi = bugun.AddDays(-30), SonrakiTarih = bugun.AddDays(150) }, // Uzak: uyarı yok
                // Eski kuduz dozu: daha yeni kayıt olduğu için dikkate alınmaz.
                new() { AsiId = 1, Asi = kuduz, UygulamaTarihi = bugun.AddDays(-800), SonrakiTarih = bugun.AddDays(-435) },
            ],
            Muayeneler = [new() { Tarih = bugun.AddDays(-42) }, new() { Tarih = bugun.AddDays(-100) }],
        };

        var bilgi = new HastaKartiBilgileri(hayvan, bugun);

        Assert.Equal(["Karma aşı: 5 gün gecikti", "Kuduz: 15 gün kaldı"], bilgi.AsiUyarilari.Select(u => u.Metin));
        Assert.True(bilgi.AsiUyarilari[0].Gecikmis);
        Assert.Equal("32,4 kg", bilgi.KiloMetni);
        Assert.Equal("5 yaş", bilgi.YasMetni);
        Assert.Equal("42 gün önce", bilgi.SonZiyaretAciklamasi);
        Assert.Equal(2, bilgi.ZiyaretSayisi);
    }

    [Theory]
    [InlineData(2026, "2026'dan beri")]
    [InlineData(2025, "2025'ten beri")]
    [InlineData(2023, "2023'ten beri")]
    [InlineData(2022, "2022'den beri")]
    [InlineData(2020, "2020'den beri")]
    [InlineData(2019, "2019'dan beri")]
    [InlineData(2040, "2040'tan beri")]
    [InlineData(2000, "2000'den beri")]
    public void Yil_eki_okunusa_gore_secilir(int yil, string beklenen)
        => Assert.Equal(beklenen, HastaKartiBilgileri.YildanBeri(yil));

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
    public void Sahip_listesi_hayvan_adlarini_ve_silinebilirligi_verir()
    {
        var liste = _sahipler.SahipListesi();
        var zeynep = Assert.Single(liste, s => s.AdSoyad == "Zeynep Arslan");
        Assert.Contains("Mia", zeynep.HayvanAdlari);
        Assert.False(zeynep.Silinebilir);
        Assert.Equal(liste.Count, _sahipler.Listele().Count);
    }

    [Theory]
    [InlineData("zeynep", "Zeynep Arslan")]
    [InlineData("YILDIZ", "Can Yıldız")]
    [InlineData("000 20 02", "Zeynep Arslan")]
    [InlineData("duman", "Can Yıldız")]
    public void Sahip_listesinde_ad_telefon_ve_hayvan_adiyla_aranir(string aranan, string beklenen)
        => Assert.Contains(_sahipler.SahipListesi(aranan), s => s.AdSoyad == beklenen);

    [Fact]
    public void Hayvani_olmayan_sahip_silinebilir()
    {
        var sahip = new Sahip { AdSoyad = "Silinecek Deneme", Telefon = "0555 999 99 99" };
        _sahipler.Ekle(sahip);
        var satir = Assert.Single(_sahipler.SahipListesi("Silinecek Deneme"));
        Assert.True(satir.Silinebilir);

        _sahipler.Sil(satir.Id);
        Assert.Empty(_sahipler.SahipListesi("Silinecek Deneme"));
    }

    [Fact]
    public void Asi_kaydi_olmayan_hayvanin_hazir_ozeti_bunu_soyler()
    {
        var hayvan = new Hayvan { Ad = "Deneme", Tur = HayvanTuru.Kus };
        Assert.Contains("Aşı kaydı yok", new HastaKartiBilgileri(hayvan).HazirOzet());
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
