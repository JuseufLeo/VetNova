using System.Net;
using System.Text;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// Gizlilik: hekim sahibin bilgilerini serbest metne (not, şikayet, randevu nedeni) yazsa bile
/// yapay zekaya (Ollama ya da Gemini) giden metinde sahibin adı, telefonu, e-postası, adresi ve mikroçip no bulunmaz.
/// </summary>
public class KisiselBilgiMaskesiTestleri
{
    // Senaryolar.Duman(): sahip Can Yıldız, 0555 000 20 01, can.yildiz@example.com, Lale Sok. No: 5, çip 900123456789001
    private static readonly string[] SahipBilgileri =
        ["Yıldız", "0555", "000 20 01", "can.yildiz", "example.com", "Lale Sok", "900123456789001", "900 123"];

    private static void KisiselBilgiYok(string gonderilen)
    {
        foreach (var bilgi in SahipBilgileri)
            Assert.DoesNotContain(bilgi, gonderilen, StringComparison.OrdinalIgnoreCase);
        // Adın tek başına geçtiği yer ("Can Bey"): kelime olarak aranır ("canlı" gibi kelimeler sayılmaz).
        Assert.DoesNotMatch(@"(?<![\p{L}])[Cc][Aa][Nn](?![\p{L}])", gonderilen);
    }

    [Fact]
    public async Task Hekim_notuna_yazilan_sahip_bilgileri_gondermeden_once_maskelenir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        bugun.HekimNotu = "Can Yıldız aradı, tel 0555 000 20 01, mail can.yildiz@example.com. " +
                          "Adres: Lale Sok. No: 5. Çip 900123456789001 okundu. Karprofen 50 mg 2x1, 5 gün.";
        bugun.Sikayet = "Sahibi CAN YILDIZ topallama diyor";
        var yz = new SahteYapayZeka(Senaryolar.GecerliCevap);

        await yz.NotuDuzenleAsync(bugun, gecmis);

        KisiselBilgiYok(yz.SonKullaniciMesaji);
        foreach (var yer in new[] { KisiselBilgiMaskesi.AdYeri, KisiselBilgiMaskesi.TelefonYeri, KisiselBilgiMaskesi.EpostaYeri,
                                     KisiselBilgiMaskesi.AdresYeri, KisiselBilgiMaskesi.MikrocipYeri })
            Assert.Contains(yer, yz.SonKullaniciMesaji);
        Assert.Contains("Karprofen 50 mg 2x1, 5 gün", yz.SonKullaniciMesaji); // Tıbbi bilgi ve dozlar bozulmaz
        Assert.Contains("Duman", yz.SonKullaniciMesaji);                      // Hayvanın adı kalır
    }

    [Theory]
    [InlineData("05550002001")]
    [InlineData("+90 555 000 20 01")]
    [InlineData("(0555) 000-20-01")]
    [InlineData("555 000 2001")]
    public void Telefon_farkli_yazimlarla_da_maskelenir(string yazim)
    {
        var (bugun, _) = Senaryolar.Duman();
        var maske = new KisiselBilgiMaskesi([bugun.Hayvan.Sahip], [bugun.Hayvan]);

        var sonuc = maske.Uygula($"Sahibi aradı: {yazim}, yarın kontrol.");

        Assert.Equal($"Sahibi aradı: {KisiselBilgiMaskesi.TelefonYeri}, yarın kontrol.", sonuc);
    }

    [Fact]
    public void Ad_kucuk_buyuk_harf_ve_ek_ile_yazilsa_da_maskelenir_ama_benzer_kelimeler_bozulmaz()
    {
        var sahip = new Sahip { AdSoyad = "İlknur Işık" };
        var maske = new KisiselBilgiMaskesi([sahip], []);

        var sonuc = maske.Uygula("ilknur ışık aradı; İLKNUR Hanım'a bilgi verildi, Işık'ın onayı alındı. Göz ışık refleksi normal.");

        Assert.DoesNotContain("lknur", sonuc, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[sahip adı] aradı", sonuc);
        Assert.Contains("[sahip adı] Hanım'a", sonuc);
        // Soyadı aynı zamanda sıradan bir kelime ("ışık"): sahibin bilgisi olduğu için o da maskelenir (güvenli taraf).
        Assert.Contains("refleksi normal", sonuc);
    }

    [Fact]
    public void Baska_kisilerin_e_postasi_cep_telefonu_ve_mikrocip_numarasi_da_gonderilmez()
    {
        var sonuc = KisiselBilgiMaskesi.Bos.Uygula("Komşusu ayse@ornek.com, 0532 111 22 33 aradı. Çip: 900 111 222 333 444. Doz 250 mg.");

        Assert.Equal($"Komşusu {KisiselBilgiMaskesi.EpostaYeri}, {KisiselBilgiMaskesi.TelefonYeri} aradı. " +
                     $"Çip: {KisiselBilgiMaskesi.MikrocipYeri}. Doz 250 mg.", sonuc);
    }

    [Fact]
    public async Task Gunun_ozetinde_randevu_nedenine_yazilan_sahip_bilgisi_maskelenir()
    {
        var (bugun, _) = Senaryolar.Duman();
        var pano = new PanoOzeti
        {
            BugununAkisi = [new Randevu { Hayvan = bugun.Hayvan, Tarih = DateTime.Today.AddHours(10), Neden = "Can Bey 05550002001'den aradı, topallama" }],
        };
        var yz = new SahteYapayZeka("Bugün sakin bir gün.");

        await yz.GunOzetiAsync(pano);

        KisiselBilgiYok(yz.SonKullaniciMesaji);
        Assert.Contains("topallama", yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Gemini_yedegine_giden_istek_govdesi_de_maskelidir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        bugun.HekimNotu = "Can Yıldız (0555 000 20 01, can.yildiz@example.com) Lale Sok. No: 5 adresinden getirdi.";
        var baglanti = new SahteGeminiBaglantisi(HttpStatusCode.OK,
            """{"candidates":[{"content":{"parts":[{"text":"{\"tibbiKayit\":\"Anamnez: -\",\"sahipMesaji\":\"Sayın {SAHIP_ADI}\",\"uyarilar\":[]}"}]}}]}""");
        var gemini = new GeminiServisi("TEST-ANAHTARI-123", "deneme-model", TimeSpan.FromSeconds(5), baglanti);
        var yedekli = new YedekliYapayZekaServisi(new SahteSaglayici(SahteDavranis.Kapali), gemini, new YedekDurumu());

        var taslak = await yedekli.NotuDuzenleAsync(bugun, gecmis);

        Assert.Equal("Gemini (yedek)", taslak.Kaynak);
        KisiselBilgiYok(baglanti.SonGovde);
        Assert.Contains("TEST-ANAHTARI-123", baglanti.SonAnahtar); // Anahtar yalnızca istek başlığında
        Assert.DoesNotContain("TEST-ANAHTARI-123", baglanti.SonGovde);
    }

    [Theory]
    [InlineData("minimal", true)]
    [InlineData("", false)] // Ayar boşsa hiç gönderilmez: bazı modeller bu alanı kabul etmez
    [InlineData(null, false)]
    public async Task Gemini_dusunme_seviyesi_yalnizca_ayarda_varsa_gonderilir(string? seviye, bool gonderilir)
    {
        var baglanti = new SahteGeminiBaglantisi(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Sakin bir gün."}]}}]}""");
        var gemini = new GeminiServisi("TEST-ANAHTARI", "deneme-model", TimeSpan.FromSeconds(5), baglanti, seviye);

        await gemini.GunOzetiAsync(new PanoOzeti());

        Assert.Equal(gonderilir, baglanti.SonGovde.Contains("\"thinkingConfig\":{\"thinkingLevel\":\"minimal\"}"));
        Assert.Equal(gonderilir, baglanti.SonGovde.Contains("thinking"));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "API key not valid")]
    [InlineData(HttpStatusCode.Forbidden, "denied")]
    [InlineData(HttpStatusCode.TooManyRequests, "quota exceeded")]
    [InlineData(HttpStatusCode.InternalServerError, "internal")]
    public async Task Gemini_hata_mesajlari_anahtari_icermez(HttpStatusCode kod, string govde)
    {
        var gemini = new GeminiServisi("GIZLI-ANAHTAR-987", "deneme-model", TimeSpan.FromSeconds(5), new SahteGeminiBaglantisi(kod, govde));

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() => gemini.GunOzetiAsync(new PanoOzeti()));

        Assert.DoesNotContain("GIZLI-ANAHTAR-987", hata.ToString());
    }
}

/// <summary>İnternete çıkmadan Gemini cevabı veren sahte HTTP bağlantısı; gönderilen gövdeyi ve anahtar başlığını saklar.</summary>
internal sealed class SahteGeminiBaglantisi(HttpStatusCode kod, string cevap) : HttpMessageHandler
{
    public string SonGovde { get; private set; } = string.Empty;
    public string SonAnahtar { get; private set; } = string.Empty;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
    {
        SonGovde = istek.Content is null ? string.Empty : await istek.Content.ReadAsStringAsync(iptal);
        SonAnahtar = istek.Headers.TryGetValues("x-goog-api-key", out var degerler) ? string.Join(",", degerler) : string.Empty;
        return new HttpResponseMessage(kod) { Content = new StringContent(cevap, Encoding.UTF8, "application/json") };
    }
}
