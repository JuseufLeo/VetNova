using Microsoft.Extensions.Configuration;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Yapay zeka katmanı: gizlilik, cevap okuma, hata mesajları ve sağlayıcı seçimi (internet gerekmez).</summary>
public class YapayZekaTestleri
{
    [Fact]
    public async Task Istem_sahibin_kisisel_bilgilerini_icermez()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        var yz = new SahteYapayZeka(Senaryolar.GecerliCevap);

        await yz.NotuDuzenleAsync(bugun, gecmis);

        var gonderilen = yz.SonSistemMesaji + yz.SonKullaniciMesaji;
        foreach (var kisisel in new[] { "Can Yıldız", "0555", "example.com", "Lale Sok", "900123456789001" })
            Assert.DoesNotContain(kisisel, gonderilen);
    }

    [Fact]
    public async Task Hasta_ozeti_istemi_sahibin_kisisel_bilgilerini_ve_mikrocipi_icermez()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        var hayvan = bugun.Hayvan;
        hayvan.Muayeneler = [.. gecmis];
        var yz = new SahteYapayZeka("Duman iyi durumda.");

        await yz.HastaOzetiAsync(hayvan);

        var gonderilen = yz.SonSistemMesaji + yz.SonKullaniciMesaji;
        Assert.Contains("Golden Retriever", gonderilen);
        foreach (var kisisel in new[] { "Can Yıldız", "0555", "example.com", "Lale Sok", "900123456789001" })
            Assert.DoesNotContain(kisisel, gonderilen);
    }

    [Fact]
    public async Task Hasta_ozeti_kilo_ve_dogum_tarihi_bosken_de_hazirlanir()
    {
        var hayvan = new Hayvan { Ad = "Tosbi", Tur = HayvanTuru.Surungen, Kilo = null, DogumTarihi = null };
        var yz = new SahteYapayZeka("Tosbi için kayıt az.");

        var ozet = await yz.HastaOzetiAsync(hayvan);

        Assert.Equal("Tosbi için kayıt az.", ozet);
        Assert.DoesNotContain("Kilo:", yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Istem_hastayi_gecmis_ziyareti_ve_kural_uyarisini_icerir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        var yz = new SahteYapayZeka(Senaryolar.GecerliCevap);

        await yz.NotuDuzenleAsync(bugun, gecmis);

        Assert.Contains("Golden Retriever", yz.SonKullaniciMesaji);
        Assert.Contains("12.05.2026", yz.SonKullaniciMesaji);
        Assert.Contains("Tekrarlayan şikayet", yz.SonKullaniciMesaji);
        Assert.Contains("32,4 kg", yz.SonKullaniciMesaji); // Türkçe ondalık biçimi
    }

    [Fact]
    public async Task Sahip_ve_hekim_adi_cevap_geldikten_sonra_bilgisayarda_eklenir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();

        var taslak = await new SahteYapayZeka(Senaryolar.GecerliCevap).NotuDuzenleAsync(bugun, gecmis);

        Assert.StartsWith("Sayın Can Yıldız,", taslak.SahipMesaji);
        Assert.EndsWith("Dr. Ahmet Kaya", taslak.SahipMesaji);
        Assert.StartsWith("Anamnez:", taslak.TibbiKayit);
    }

    [Fact]
    public async Task Kural_uyarilari_yapay_zeka_uyarilarindan_once_gelir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();

        var taslak = await new SahteYapayZeka(Senaryolar.GecerliCevap).NotuDuzenleAsync(bugun, gecmis);

        Assert.True(taslak.Uyarilar[0].KuralKaynakli);
        Assert.Equal(UyariTuru.TekrarlayanSikayet, taslak.Uyarilar[0].Tur);
        Assert.False(taslak.Uyarilar[^1].KuralKaynakli);
        Assert.Equal("Röntgen düşünülebilir.", taslak.Uyarilar[^1].Mesaj);
    }

    [Fact]
    public async Task Kod_blogu_icinde_ve_baslik_nesnesi_olarak_gelen_cevap_da_okunur()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        const string cevap = """
            ```json
            {"TibbiKayit": {"anamnez": "3 gündür topallama", "on_tani": "Zorlanma"},
             "sahipMesaji": "Merhaba",
             "uyarilar": "- birinci\n- ikinci"}
            ```
            """;

        var taslak = await new SahteYapayZeka(cevap).NotuDuzenleAsync(bugun, gecmis);

        Assert.Contains("Anamnez: 3 gündür topallama", taslak.TibbiKayit);
        Assert.Contains("Ön tanı: Zorlanma", taslak.TibbiKayit);
        Assert.Equal(["birinci", "ikinci"], taslak.Uyarilar.Where(u => !u.KuralKaynakli).Select(u => u.Mesaj));
    }

    [Fact]
    public async Task Beklenmeyen_cevap_anlasilir_hata_verir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() =>
            new SahteYapayZeka("Üzgünüm, bu konuda yardımcı olamam.").NotuDuzenleAsync(bugun, gecmis));

        Assert.Contains("beklenen biçimde değil", hata.Message);
    }

    [Fact]
    public async Task Ag_hatasi_turkce_mesaja_cevrilir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        var yz = new SahteYapayZeka(() => throw new HttpRequestException("Connection refused"));

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() => yz.NotuDuzenleAsync(bugun, gecmis));

        Assert.Equal("Sahte sağlayıcıya ulaşılamadı.", hata.Message);
    }

    [Fact]
    public async Task Hekim_notu_bossa_yapay_zekaya_istek_gonderilmez()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        bugun.HekimNotu = null;
        bugun.Sikayet = null;
        var yz = new SahteYapayZeka(Senaryolar.GecerliCevap);

        await Assert.ThrowsAsync<GecersizVeriException>(() => yz.NotuDuzenleAsync(bugun, gecmis));
        Assert.Equal(0, yz.CagriSayisi);
    }

    [Fact]
    public async Task Gun_ozeti_istemi_sahip_adini_icermez()
    {
        var (bugun, _) = Senaryolar.Duman();
        var pano = new PanoOzeti
        {
            BugununAkisi = [new Randevu { Hayvan = bugun.Hayvan, Veteriner = Senaryolar.DrAhmet, Tarih = DateTime.Today.AddHours(10.5), Neden = "Topallama", Durum = RandevuDurumu.Geldi }],
            KayitliHastaSayisi = 8,
        };
        var yz = new SahteYapayZeka("  - Duman 10:30'da geldi.  ");

        var ozet = await yz.GunOzetiAsync(pano);

        Assert.Equal("- Duman 10:30'da geldi.", ozet);
        Assert.Contains("Duman (Köpek)", yz.SonKullaniciMesaji);
        Assert.DoesNotContain("Can Yıldız", yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Ollama_kapaliysa_anlasilir_turkce_mesaj_verilir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        var ollama = new OllamaServisi("http://127.0.0.1:1", "deneme-modeli", TimeSpan.FromSeconds(5)); // Kapalı port

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() => ollama.NotuDuzenleAsync(bugun, gecmis));

        Assert.Contains("Ollama'ya ulaşılamadı", hata.Message);
    }

    [Fact]
    public async Task Kodun_buldugu_uyariyi_tekrarlayan_yapay_zeka_uyarisi_iki_kez_gosterilmez()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        const string cevap = """
            {"tibbiKayit":"Anamnez: ...","sahipMesaji":"...",
             "uyarilar":["Tekrarlayan şikayet: 12.05.2026 tarihinde de topallama var.", "Röntgen çekilmesi önerilir."]}
            """;

        var taslak = await new SahteYapayZeka(cevap).NotuDuzenleAsync(bugun, gecmis);

        Assert.Single(taslak.Uyarilar, u => u.Mesaj.StartsWith("Tekrarlayan şikayet"));
        Assert.Equal("Röntgen çekilmesi önerilir.", Assert.Single(taslak.Uyarilar, u => !u.KuralKaynakli).Mesaj);
    }

    [Fact]
    public async Task Modelin_kendi_selamlama_ve_imzasi_programinkiyle_degistirilir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        const string cevap = """
            {"tibbiKayit":"Anamnez: ...","sahipMesaji":"Sayın Duman sahibim, Duman bir hafta dinlenmeli.\nSaygılarımla,\nDr. Ahmet Kaya","uyarilar":[]}
            """;

        var taslak = await new SahteYapayZeka(cevap).NotuDuzenleAsync(bugun, gecmis);

        Assert.Equal("Sayın Can Yıldız,\n\nDuman bir hafta dinlenmeli.\n\nSağlıklı günler dileriz,\nDr. Ahmet Kaya", taslak.SahipMesaji);
    }

    [Fact]
    public async Task Hekim_tani_yazmadiysa_istemde_belirtilmedi_yazilmasi_istenir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        var yz = new SahteYapayZeka(Senaryolar.GecerliCevap);

        await yz.NotuDuzenleAsync(bugun, gecmis);

        Assert.Contains("Hekimin tanısı: YAZILMADI", yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Gun_ozetinin_basindaki_baslik_satiri_ve_bos_satirlar_atilir()
    {
        var yz = new SahteYapayZeka("Klinik Ekibi Günlük Özeti:\n\n- Karamel'in operasyonu 15:30'da.\n\n- Duman klinikte bekliyor.");

        var ozet = await yz.GunOzetiAsync(new PanoOzeti());

        Assert.Equal("- Karamel'in operasyonu 15:30'da.\n- Duman klinikte bekliyor.", ozet);
    }

    [Fact]
    public async Task Duz_metin_ozetlerden_bicimlendirme_isaretleri_temizlenir()
    {
        var (bugun, _) = Senaryolar.Duman();
        var yz = new SahteYapayZeka("# Duman - Golden Retriever\n\n**Özet:** Duman iyi durumda.");

        var ozet = await yz.HastaOzetiAsync(bugun.Hayvan);

        Assert.Equal("Özet: Duman iyi durumda.", ozet);
    }

    [Fact]
    public async Task Ollama_kapaliyken_isitma_hata_firlatmaz()
    {
        var ollama = new OllamaServisi("http://127.0.0.1:1", "deneme-modeli", TimeSpan.FromSeconds(5));

        await ollama.HazirlaAsync(); // Hata fırlatmamalı; uygulama açılışı durmamalı.
    }

    // ---------- Sağlayıcı seçimi ----------

    private static IConfiguration Ayarlar(params (string Anahtar, string Deger)[] degerler)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(degerler.Select(d => new KeyValuePair<string, string?>($"YapayZeka:{d.Anahtar}", d.Deger)))
            .Build();

    [Fact]
    public void Saglayici_ayar_dosyasindaki_tek_satirla_secilir()
    {
        var yz = YapayZekaFabrikasi.Olustur(Ayarlar(("Saglayici", "ollama"), ("OllamaModeli", "ornek-model")));

        Assert.IsType<OllamaServisi>(yz);
        Assert.Equal("Ollama (ornek-model)", yz.SaglayiciAdi);
    }

    [Fact]
    public void Bilinmeyen_saglayici_anlasilir_hata_verir()
    {
        var hata = Assert.Throws<IslemHatasiException>(() => YapayZekaFabrikasi.Olustur(Ayarlar(("Saglayici", "BaskaBirAI"))));
        Assert.Contains("Bilinmeyen yapay zeka sağlayıcısı", hata.Message);
    }

    [Fact]
    public void Gemini_anahtari_girilmemisse_nasil_girilecegi_soylenir()
    {
        var hata = Assert.Throws<IslemHatasiException>(() =>
            YapayZekaFabrikasi.Olustur(Ayarlar(("Saglayici", "Gemini"), ("GeminiModeli", "ornek"), ("GeminiAnahtari", ""))));
        Assert.Contains("GeminiAnahtari", hata.Message);
    }
}
