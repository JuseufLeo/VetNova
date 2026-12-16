using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Aşı hatırlatma mesajı: gizlilik, biçim ve şablon yedeği (veritabanı ve internet gerekmez).</summary>
public class AsiHatirlatmaTestleri
{
    private static readonly DateTime Bugun = DateTime.Today;

    /// <summary>Zeynep Arslan'ın kedisi Mia: karma aşısı 7 gün gecikmiş, iç parazit uygulaması 8 gün sonra.</summary>
    private static List<AsiKaydi> MianinAsilari()
    {
        var sahip = new Sahip { Id = 7, AdSoyad = "Zeynep Arslan", Telefon = "0555 000 20 02", Eposta = "zeynep.arslan@example.com", Adres = "Menekşe Cad. No: 12/3" };
        var mia = new Hayvan { Id = 2, SahipId = 7, Sahip = sahip, Ad = "Mia", Tur = HayvanTuru.Kedi, MikrocipNo = "900123456789002" };
        return
        [
            new AsiKaydi { Hayvan = mia, Asi = new Asi { Ad = "Karma aşı (kedi)" }, UygulamaTarihi = Bugun.AddDays(-372), SonrakiTarih = Bugun.AddDays(-7) },
            new AsiKaydi { Hayvan = mia, Asi = new Asi { Ad = "İç parazit uygulaması", ParazitUygulamasi = true }, UygulamaTarihi = Bugun.AddDays(-82), SonrakiTarih = Bugun.AddDays(8) },
        ];
    }

    [Fact]
    public async Task Hatirlatma_istemi_sahibin_kisisel_bilgilerini_icermez()
    {
        var yz = new SahteYapayZeka("Mia'nın aşı zamanı geldi.");

        await yz.AsiHatirlatmasiAsync(MianinAsilari(), Bugun);

        var gonderilen = yz.SonSistemMesaji + yz.SonKullaniciMesaji;
        foreach (var kisisel in new[] { "Zeynep", "Arslan", "0555", "example.com", "Menekşe", "900123456789002" })
            Assert.DoesNotContain(kisisel, gonderilen);
    }

    [Fact]
    public async Task Istemde_gecikme_ve_kalan_gun_kodda_hesaplanip_verilir()
    {
        var yz = new SahteYapayZeka("...");

        await yz.AsiHatirlatmasiAsync(MianinAsilari(), Bugun);

        Assert.Contains("Mia (Kedi): Karma aşı (kedi)", yz.SonKullaniciMesaji);
        Assert.Contains("GECİKTİ (7 gün geçti)", yz.SonKullaniciMesaji);
        Assert.Contains("YAKLAŞIYOR (8 gün kaldı)", yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Parazit_uygulamasi_istemde_asi_degil_diye_isaretlenir()
    {
        var yz = new SahteYapayZeka("...");

        await yz.AsiHatirlatmasiAsync(MianinAsilari(), Bugun);

        Assert.Contains("İç parazit uygulaması (ilaç uygulaması, aşı DEĞİL)", yz.SonKullaniciMesaji);
        Assert.Contains("bu uygulamanın tarihini", yz.SonKullaniciMesaji);
        Assert.Contains("Karma aşı (kedi) (aşı)", yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Model_parazit_uygulamasina_asi_derse_metin_duzeltilir()
    {
        var yz = new SahteYapayZeka("Mia'nın iç parazit aşısının tarihi 9 Aralık. İç parazit uygulaması aşısı için randevu alabilirsiniz.");

        var mesaj = await yz.AsiHatirlatmasiAsync(MianinAsilari(), Bugun);

        Assert.DoesNotContain("parazit aşı", mesaj);
        Assert.DoesNotContain("uygulaması aşısı", mesaj);
        Assert.Contains("Mia'nın iç parazit uygulamasının tarihi", mesaj);
    }

    [Fact]
    public async Task Mesaj_sahibin_adi_ve_klinik_imzasiyla_bilgisayarda_tamamlanir()
    {
        var yz = new SahteYapayZeka("Sayın Mia'nın sahibi, Mia'nın karma aşısının zamanı geçti.\nSaygılarımızla,\nVetNova");

        var mesaj = await yz.AsiHatirlatmasiAsync(MianinAsilari(), Bugun);

        Assert.Equal("Sayın Zeynep Arslan,\n\nMia'nın karma aşısının zamanı geçti.\n\nSağlıklı günler dileriz,\nVetNova Veteriner Kliniği", mesaj);
    }

    [Fact]
    public async Task Paragraf_sonundaki_kapanis_cumlesi_imzayla_tekrarlanmaz()
    {
        var yz = new SahteYapayZeka("Mia'nın aşısının zamanı geçti, randevu almanızı rica ederiz. Sağlıklı günler dileriz.");

        var mesaj = await yz.AsiHatirlatmasiAsync(MianinAsilari(), Bugun);

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(mesaj, "Sağlıklı günler dileriz"));
        Assert.Contains("randevu almanızı rica ederiz.\n\nSağlıklı günler dileriz,", mesaj);
    }

    [Fact]
    public async Task Farkli_sahiplerin_asilari_tek_mesajda_birlestirilemez()
    {
        var kayitlar = MianinAsilari();
        kayitlar.Add(new AsiKaydi { Hayvan = new Hayvan { SahipId = 99, Ad = "Duman" }, Asi = new Asi { Ad = "Kuduz" }, SonrakiTarih = Bugun.AddDays(5) });
        var yz = new SahteYapayZeka("...");

        await Assert.ThrowsAsync<GecersizVeriException>(() => yz.AsiHatirlatmasiAsync(kayitlar, Bugun));
        Assert.Equal(0, yz.CagriSayisi);
    }

    [Fact]
    public void Sablon_gecikmis_ve_yaklasan_asilari_ayri_cumlelerle_yazar()
    {
        var mesaj = HatirlatmaSablonu.Olustur(MianinAsilari(), Bugun);

        Assert.StartsWith("Sayın Zeynep Arslan,", mesaj);
        Assert.Contains("zamanı geçmiş aşı: Mia – Karma aşı (kedi)", mesaj);
        Assert.Contains("Zamanı yaklaşan uygulama: Mia – İç parazit uygulaması", mesaj);
        Assert.EndsWith("VetNova Veteriner Kliniği", mesaj);
    }
}

/// <summary>Hatırlatma servisi ve asistan: gruplama, kayıt, tekrar önerilmeme (test veritabanında).</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class AsiHatirlatmaServisiTestleri : VeritabaniTestiTemeli
{
    private readonly AsiHatirlatmaServisi _hatirlatmalar;

    public AsiHatirlatmaServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _hatirlatmalar = new AsiHatirlatmaServisi(Fabrika);
    }

    /// <summary>
    /// Teste özel bir sahip: 1. hayvanın kuduzu 35 gün gecikmiş ve iç paraziti 10 gün sonra; 2. hayvanın kuduzu 15 gün sonra.
    /// Her test kendi sahibini kullandığı için testler birbirini etkilemez.
    /// </summary>
    private (int SahipId, int Hayvan1, int Hayvan2, List<int> KayitIdleri) SahipVeAsilariOlustur(string ad)
    {
        var sahip = new Sahip { AdSoyad = $"Hatırlatma Testi {ad}", Telefon = "0555 999 00 00", Eposta = "test@example.com" };
        new SahipServisi(Fabrika).Ekle(sahip);

        var hayvanlar = new HayvanServisi(Fabrika);
        var h1 = new Hayvan { SahipId = sahip.Id, Ad = $"Pati {ad}", Tur = HayvanTuru.Kopek };
        var h2 = new Hayvan { SahipId = sahip.Id, Ad = $"Minnoş {ad}", Tur = HayvanTuru.Kedi };
        hayvanlar.Ekle(h1);
        hayvanlar.Ekle(h2);

        var asilar = new AsiServisi(Fabrika);
        var idler = new List<int>
        {
            asilar.AsiUygula(h1.Id, AsiId("Kuduz"), DrAhmet, DateTime.Today.AddDays(-400)).Id,      // 35 gün gecikmiş
            asilar.AsiUygula(h1.Id, AsiId("İç parazit uygulaması"), DrAhmet, DateTime.Today.AddDays(-80)).Id,  // 10 gün kaldı
            asilar.AsiUygula(h2.Id, AsiId("Kuduz"), DrAhmet, DateTime.Today.AddDays(-350)).Id,      // 15 gün kaldı
        };
        return (sahip.Id, h1.Id, h2.Id, idler);
    }

    [Fact]
    public void Adaylar_sahip_basina_gruplanir()
    {
        var test = SahipVeAsilariOlustur("Gruplama");

        var adaylar = _hatirlatmalar.SahipBazindaAdaylar();

        var kayitlar = adaylar[test.SahipId];
        Assert.Equal(3, kayitlar.Count);
        Assert.Equal(2, kayitlar.Select(k => k.HayvanId).Distinct().Count());
        Assert.Equal(kayitlar.OrderBy(k => k.SonrakiTarih).Select(k => k.Id), kayitlar.Select(k => k.Id));
    }

    [Fact]
    public async Task Asistan_sahip_basina_tek_mesaj_hazirlar()
    {
        var test = SahipVeAsilariOlustur("Asistan");
        var yz = new SahteYapayZeka("Aşı zamanı geldi.");

        var taslaklar = await new YapayZekaAsistani(yz, Fabrika).AsiHatirlatmalariHazirlaAsync();

        var taslak = Assert.Single(taslaklar, t => t.SahipId == test.SahipId);
        Assert.Equal(3, taslak.AsiKayitlari.Count);
        Assert.True(taslak.GecikmisVar);
        Assert.True(taslak.YapayZekaIleHazirlandi);
        Assert.Equal("0555 999 00 00", taslak.Telefon);
        Assert.StartsWith("Sayın Hatırlatma Testi Asistan,", taslak.Metin);
        Assert.Equal(taslaklar.Count, yz.CagriSayisi); // Her sahip için tek istek
    }

    [Fact]
    public async Task Yapay_zeka_calismazsa_sablon_kullanilir_ve_bir_kez_denenir()
    {
        var test = SahipVeAsilariOlustur("Sablon");
        var yz = new SahteYapayZeka(() => throw new HttpRequestException("Connection refused"));

        var taslaklar = await new YapayZekaAsistani(yz, Fabrika).AsiHatirlatmalariHazirlaAsync();

        Assert.All(taslaklar, t => Assert.False(t.YapayZekaIleHazirlandi));
        var taslak = Assert.Single(taslaklar, t => t.SahipId == test.SahipId);
        Assert.Equal("Sahte sağlayıcıya ulaşılamadı.", taslak.SablonNedeni);
        Assert.Contains("zamanı geçmiş aşı", taslak.Metin);
        Assert.Equal(1, yz.CagriSayisi); // İlk hatadan sonra kalan sahipler için yapay zeka beklenmedi.
    }

    [Fact]
    public void Gonderilen_hatirlatma_kaydedilir_ve_ayni_donemde_tekrar_onerilmez()
    {
        var test = SahipVeAsilariOlustur("Kayit");

        var kayit = _hatirlatmalar.GonderildiOlarakKaydet(test.SahipId, test.KayitIdleri, "Sayın ..., aşı zamanı.", HatirlatmaKanali.Sms, yapayZekaIleHazirlandi: true);

        Assert.True(kayit.Id > 0);
        Assert.DoesNotContain(test.SahipId, _hatirlatmalar.SahipBazindaAdaylar().Keys);
        Assert.Contains(test.SahipId, _hatirlatmalar.SahipBazindaAdaylar(hatirlatilanlariDahilEt: true).Keys);

        var gecmis = Assert.Single(_hatirlatmalar.HayvaninHatirlatmalari(test.Hayvan1));
        Assert.Equal(3, gecmis.AsiKayitlari.Count); // Ara tablo: tek mesaj, 3 aşı kaydı
        Assert.Equal(HatirlatmaKanali.Sms, gecmis.Kanal);
    }

    [Fact]
    public void Yeniden_asilanan_hayvanin_eski_dozu_hatirlatilmaz()
    {
        var test = SahipVeAsilariOlustur("Yeniden");
        new AsiServisi(Fabrika).AsiUygula(test.Hayvan1, AsiId("Kuduz"), DrAhmet); // Bugün yeniden aşılandı

        var kayitlar = _hatirlatmalar.SahipBazindaAdaylar()[test.SahipId];

        Assert.DoesNotContain(kayitlar, k => k.HayvanId == test.Hayvan1 && k.Asi.Ad == "Kuduz");
        Assert.Equal(2, kayitlar.Count);
    }

    [Fact]
    public void Baska_sahibin_asisi_icin_hatirlatma_kaydedilemez()
    {
        var a = SahipVeAsilariOlustur("SahipA");
        var b = SahipVeAsilariOlustur("SahipB");

        var hata = Assert.Throws<GecersizVeriException>(() =>
            _hatirlatmalar.GonderildiOlarakKaydet(a.SahipId, [b.KayitIdleri[0]], "Metin", HatirlatmaKanali.Sms, false));
        Assert.Contains("bu sahibin hayvanlarına ait değil", hata.Message);
    }

    [Fact]
    public void Bos_metinle_hatirlatma_kaydedilemez()
    {
        var test = SahipVeAsilariOlustur("BosMetin");

        var hata = Assert.Throws<GecersizVeriException>(() =>
            _hatirlatmalar.GonderildiOlarakKaydet(test.SahipId, test.KayitIdleri, "   ", HatirlatmaKanali.Eposta, false));
        Assert.Equal("Hatırlatma metni", hata.AlanAdi);
    }
}
