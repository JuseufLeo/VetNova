using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Klinik tanımları ekranının kuralları: fiyat listesi ve hekimler.</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class HizmetVeVeterinerServisiTestleri : VeritabaniTestiTemeli
{
    private readonly HizmetServisi _hizmetler;
    private readonly VeterinerServisi _hekimler;
    private readonly MuayeneServisi _muayeneler;

    public HizmetVeVeterinerServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _hizmetler = new HizmetServisi(Fabrika);
        _hekimler = new VeterinerServisi(Fabrika);
        _muayeneler = new MuayeneServisi(Fabrika);
    }

    // ---------- Hizmet: liste ----------

    [Fact]
    public void Hizmet_listesi_once_ilaclari_gosterir_ve_ucret_sekli_siniftan_gelir()
    {
        var liste = _hizmetler.HizmetListesi();

        Assert.Equal(liste.OrderByDescending(h => h.IlacMi).Select(h => h.Id), liste.Select(h => h.Id));
        Assert.All(liste, h => Assert.Equal(h.IlacMi ? ("İlaç", "Adetle çarpılır") : ("İşlem", "Sabit ücret"), (h.TurAdi, h.UcretSekli)));
        var rontgen = liste.Single(h => h.Ad == "Röntgen");
        Assert.True(rontgen.KullanimSayisi > 0);
        Assert.False(rontgen.Silinebilir);
    }

    [Fact]
    public void Hizmetler_ture_ve_Turkce_harfe_duyarli_aramaya_gore_suzulur()
    {
        Assert.All(_hizmetler.HizmetListesi(tur: HizmetTurFiltresi.Ilac), h => Assert.True(h.IlacMi));
        Assert.All(_hizmetler.HizmetListesi(tur: HizmetTurFiltresi.Islem), h => Assert.False(h.IlacMi));
        Assert.Contains(_hizmetler.HizmetListesi("KISIRLAŞTIRMA"), h => h.Ad == "Kısırlaştırma operasyonu");
        Assert.Contains(_hizmetler.HizmetListesi("iç PARAZİT"), h => h.Ad == "İç parazit tableti");
        Assert.Empty(_hizmetler.HizmetListesi("röntgen", HizmetTurFiltresi.Ilac));
    }

    // ---------- Hizmet: kurallar ----------

    [Fact]
    public void Hizmet_adi_bos_fiyati_eksi_olamaz()
    {
        Assert.Equal("Hizmet adı", Assert.Throws<GecersizVeriException>(() => _hizmetler.Ekle(new Ilac { BirimFiyat = 10 })).AlanAdi);
        Assert.Equal("Hizmet adı", Assert.Throws<GecersizVeriException>(() => new Ilac { Ad = "  " }).AlanAdi);
        Assert.Equal("Birim fiyat", Assert.Throws<GecersizVeriException>(() => new Islem { Ad = "Deneme", BirimFiyat = -1 }).AlanAdi);
        Assert.Equal("Birim fiyat", Assert.Throws<GecersizVeriException>(
            () => _hizmetler.Ekle(new Islem { Ad = "Çok pahalı", BirimFiyat = 100_000_000 })).AlanAdi);
    }

    [Theory]
    [InlineData("iç parazit TABLETİ")]        // İ / i
    [InlineData("  KISIRLAŞTIRMA OPERASYONU")] // I / ı
    public void Ayni_ad_Turkce_harf_kurallariyla_yakalanir(string ad)
    {
        var hata = Assert.Throws<GecersizVeriException>(() => _hizmetler.Ekle(new Islem { Ad = ad, BirimFiyat = 10 }));
        Assert.Equal("Hizmet adı", hata.AlanAdi);
        Assert.Contains("zaten var", hata.Message);
    }

    [Fact]
    public void Kullanilmis_hizmetin_adi_degismez_fiyati_degisir()
    {
        var rontgen = _hizmetler.Getir(HizmetId("Röntgen"));
        var eskiFiyat = rontgen.BirimFiyat;

        var hata = Assert.Throws<GecersizVeriException>(
            () => _hizmetler.Guncelle(new Islem { Id = rontgen.Id, Ad = "Dijital röntgen", BirimFiyat = eskiFiyat }));
        Assert.Equal("Hizmet adı", hata.AlanAdi);
        Assert.Equal("Röntgen", _hizmetler.Getir(rontgen.Id).Ad);

        _hizmetler.Guncelle(new Islem { Id = rontgen.Id, Ad = "Röntgen", BirimFiyat = eskiFiyat + 100 });
        Assert.Equal(eskiFiyat + 100, _hizmetler.Getir(rontgen.Id).BirimFiyat);
        _hizmetler.Guncelle(new Islem { Id = rontgen.Id, Ad = "Röntgen", BirimFiyat = eskiFiyat }); // Diğer testler için geri al
    }

    [Fact]
    public void Kullanilmamis_hizmetin_adi_degisir_ve_silinebilir()
    {
        var hizmet = new Ilac { Ad = "Deneme şurubu", BirimFiyat = 12.50m };
        _hizmetler.Ekle(hizmet);

        _hizmetler.Guncelle(new Ilac { Id = hizmet.Id, Ad = "DENEME ŞURUBU", BirimFiyat = 12.50m }); // Kendi adıyla çakışmaz
        var satir = Assert.Single(_hizmetler.HizmetListesi("deneme şurubu"));
        Assert.Equal(("DENEME ŞURUBU", 12.50m, true), (satir.Ad, satir.BirimFiyat, satir.Silinebilir));

        _hizmetler.Sil(hizmet.Id);
        Assert.Empty(_hizmetler.HizmetListesi("deneme şurubu"));
    }

    [Fact]
    public void Fiyat_degisince_eski_muayene_ve_fatura_tutari_ayni_kalir()
    {
        var ilac = new Ilac { Ad = "Fiyatı değişen ilaç", BirimFiyat = 100 };
        _hizmetler.Ekle(ilac);
        var eski = _muayeneler.AcilMuayeneBaslat(HayvanId("Duman"), DrAhmet, "Fiyat testi");
        _muayeneler.KalemEkle(eski.Id, ilac.Id, adet: 3);
        var faturalar = new FaturaServisi(Fabrika);
        var fatura = faturalar.FaturaKes(eski.Id);

        _hizmetler.Guncelle(new Ilac { Id = ilac.Id, Ad = ilac.Ad, BirimFiyat = 250 });

        Assert.Equal(300, _muayeneler.DetayGetir(eski.Id).ToplamTutar());
        var detay = faturalar.DetayGetir(fatura.Id);
        Assert.Equal((300m, 100m), (detay.Toplam, Assert.Single(detay.Kalemler).BirimFiyat));

        var yeni = _muayeneler.AcilMuayeneBaslat(HayvanId("Duman"), DrAhmet, "Fiyat testi 2");
        Assert.Equal(500, _muayeneler.KalemEkle(yeni.Id, ilac.Id, adet: 2).Fiyat); // Yeni muayenede yeni fiyat

        var hata = Assert.Throws<GecersizVeriException>(() => _hizmetler.Sil(ilac.Id));
        Assert.Equal("Bu hizmet 2 muayenede kullanılmış, silinemez.", hata.Message);

        // Testler veritabanını paylaşır: Duman'ın geçmişi eski haline dönsün.
        faturalar.Sil(fatura.Id);
        _muayeneler.Sil(eski.Id);
        _muayeneler.Sil(yeni.Id);
        _hizmetler.Sil(ilac.Id);
    }

    // ---------- Veteriner ----------

    [Theory]
    [InlineData("", "0555 111 22 33", null, "Ad soyad")]
    [InlineData("Ali", "0555 111 22 33", null, "Ad soyad")]
    [InlineData("Ali Veli", "", null, "Telefon")]
    [InlineData("Ali Veli", "0555 111 22 33", "ali.example.com", "E-posta")]
    public void Hekimin_ad_soyad_telefon_ve_e_posta_kurallari(string ad, string telefon, string? eposta, string alan)
    {
        var hata = Assert.Throws<GecersizVeriException>(
            () => _hekimler.Ekle(new Veteriner { AdSoyad = ad, Telefon = telefon, Eposta = eposta }));
        Assert.Equal(alan, hata.AlanAdi);
    }

    [Fact]
    public void Yeni_hekim_eklenince_varsayilan_hekim_degismez_ve_kaydi_yoksa_silinebilir()
    {
        Assert.Equal("Ahmet Kaya", _hekimler.VarsayilanHekim()?.AdSoyad);
        var yeni = new Veteriner { AdSoyad = "Abdullah Işık", Telefon = "0555 111 22 33", Uzmanlik = "Cerrahi" };
        _hekimler.Ekle(yeni);

        Assert.Equal(yeni.Id, _hekimler.Listele()[0].Id); // Alfabede ilk sırada
        Assert.Equal("Ahmet Kaya", _hekimler.VarsayilanHekim()?.AdSoyad);
        var satir = Assert.Single(_hekimler.VeterinerListesi("dr. abdullah IŞIK"));
        Assert.True(satir.Silinebilir);

        _hekimler.Sil(yeni.Id);
        Assert.Empty(_hekimler.VeterinerListesi("abdullah"));
    }

    [Fact]
    public void Kaydi_olan_hekim_silinemez_ve_nedeni_sayilarla_yazilir()
    {
        var satir = _hekimler.VeterinerListesi("Ahmet Kaya").Single();
        Assert.False(satir.Silinebilir);

        var hata = Assert.Throws<GecersizVeriException>(() => _hekimler.Sil(satir.Id));
        Assert.Equal($"Bu hekimin {satir.RandevuSayisi} randevusu, {satir.MuayeneSayisi} muayenesi ve {satir.AsiKaydiSayisi} aşı kaydı var, silinemez.",
            hata.Message);
    }

    [Fact]
    public void Yalnizca_randevusu_olan_hekimin_silme_mesaji_sadedir()
    {
        var hekim = new Veteriner { AdSoyad = "Tek Randevulu", Telefon = "0555 111 22 44" };
        _hekimler.Ekle(hekim);
        var randevular = new RandevuServisi(Fabrika);
        var randevu = new Randevu { HayvanId = HayvanId("Duman"), VeterinerId = hekim.Id, Tarih = GunSonra(90, 10), SureDakika = 30 };
        randevular.Ekle(randevu);

        Assert.Equal("Bu hekimin 1 randevusu var, silinemez.",
            Assert.Throws<GecersizVeriException>(() => _hekimler.Sil(hekim.Id)).Message);

        randevular.Sil(randevu.Id);
        _hekimler.Sil(hekim.Id);
    }
}
