using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Varlık sınıflarındaki kurallar (veritabanı gerekmez).</summary>
public class VarlikTestleri
{
    [Fact]
    public void Kilo_muhabbet_kusu_icin_cok_kucuk_ondalik_degeri_kabul_eder()
    {
        var kus = new Hayvan { Ad = "Limon", Tur = HayvanTuru.Kus, Kilo = 0.035m };
        Assert.Equal(0.035m, kus.Kilo);
    }

    [Fact]
    public void Kilo_bos_birakilabilir()
    {
        var hayvan = new Hayvan { Ad = "Tosbi", Kilo = 1m };
        hayvan.Kilo = null;
        Assert.Null(hayvan.Kilo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2.5)]
    public void Kilo_sifir_veya_negatif_olamaz(decimal kilo)
    {
        var hayvan = new Hayvan { Ad = "Duman" };
        var hata = Assert.Throws<GecersizVeriException>(() => hayvan.Kilo = kilo);
        Assert.Equal("Kilo", hata.AlanAdi);
    }

    [Fact]
    public void Yeni_hayvanin_cinsiyeti_varsayilan_olarak_bilinmiyor()
        => Assert.Equal(Cinsiyet.Bilinmiyor, new Hayvan().Cinsiyet);

    [Fact]
    public void Bir_yasindan_kucuk_hayvanin_yasi_ay_olarak_yazilir()
    {
        var yavru = new Hayvan { Ad = "Pamuk", DogumTarihi = new DateTime(2026, 6, 15) };
        Assert.Equal("5 aylık", yavru.YasMetni(new DateTime(2026, 11, 29)));
    }

    [Fact]
    public void Gosterim_adi_kisi_turune_gore_degisir()
    {
        // Aynı türden (Kisi) iki değişken, aynı metot, farklı sonuç: çok biçimlilik.
        Kisi sahip = new Sahip { AdSoyad = "Zeynep Arslan" };
        Kisi veteriner = new Veteriner { AdSoyad = "Ahmet Kaya" };

        Assert.Equal("Zeynep Arslan", sahip.GosterimAdi());
        Assert.Equal("Dr. Ahmet Kaya", veteriner.GosterimAdi());
    }

    [Fact]
    public void Ilac_adetle_carpilir_islem_sabit_fiyatli()
    {
        Hizmet ilac = new Ilac { Ad = "Karprofen", BirimFiyat = 45 };
        Hizmet islem = new Islem { Ad = "Röntgen", BirimFiyat = 1200 };

        Assert.Equal(180, ilac.FiyatHesapla(4));
        Assert.Equal(1200, islem.FiyatHesapla(4));
    }

    [Fact]
    public void Muayene_toplami_kalemlerin_toplamidir()
    {
        var muayene = new Muayene();
        foreach (var (hizmet, adet) in new (Hizmet, int)[] { (new Islem { Ad = "Muayene", BirimFiyat = 750 }, 1), (new Ilac { Ad = "Karprofen", BirimFiyat = 45 }, 10) })
        {
            var kalem = new MuayeneKalemi { Hizmet = hizmet, Adet = adet };
            kalem.FiyatiHesapla();
            muayene.Kalemler.Add(kalem);
        }

        Assert.Equal(1200, muayene.ToplamTutar());
    }

    [Fact]
    public void Fatura_numarasi_yil_ve_alti_haneli_sirayla_uretilir()
    {
        Assert.Equal("VN-2026-000042", Fatura.NumaraUret(new DateTime(2026, 12, 18), 42));
        Assert.Equal("VN-2025-123456", Fatura.NumaraUret(new DateTime(2025, 1, 1), 123456));
    }

    [Fact]
    public void Fatura_borctan_fazla_odeme_almaz_ve_durumunu_kendisi_gunceller()
    {
        var fatura = new Fatura { Toplam = 1000 };
        Assert.Equal(FaturaDurumu.Odenmedi, fatura.Durum);

        fatura.OdemeAl(400);
        Assert.Equal(FaturaDurumu.KismenOdendi, fatura.Durum);
        Assert.Equal(600, fatura.Kalan);

        Assert.Throws<GecersizVeriException>(() => fatura.OdemeAl(700));

        fatura.OdemeAl(600);
        Assert.Equal(FaturaDurumu.Odendi, fatura.Durum);
    }

    [Fact]
    public void Enum_degerleri_ekranda_dogru_turkce_yazilir()
    {
        Assert.Equal("Sürüngen", HayvanTuru.Surungen.GorunenAd());
        Assert.Equal("Kısmen ödendi", FaturaDurumu.KismenOdendi.GorunenAd());
    }
}
