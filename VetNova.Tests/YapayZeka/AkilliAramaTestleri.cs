using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using VetNova.Business;
using VetNova.Data;
using VetNova.Entities;
using Xunit.Abstractions;

namespace VetNova.Tests;

/// <summary>
/// Akıllı aramanın baştan sona akışı, sahte yapay zekayla: cümle → ayıklama → öneri → doğrulama → sorgu.
/// "Bugün" sabittir: 19 Aralık ve 31 Aralık (sunum günü).
/// </summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class AkilliAramaTestleri(SunumVeritabani sunum, AramaVeritabani19 bugunku, ITestOutputHelper cikti)
    : IClassFixture<SunumVeritabani>, IClassFixture<AramaVeritabani19>
{
    private const string BosCevap = """{"turler": [], "sikayetler": [], "tarih": null, "asi": [], "odeme": null}""";
    private const string UydurmaCevap =
        """{"turler": ["Balık", "Ejderha"], "sikayetler": ["kulak", "uyuz"], "tarih": "gecen_yil", "asi": ["yaklasiyor"], "odeme": "odenmis"}""";

    private static readonly DateTime Bugun = SunumVeritabani.Bugun;

    private static YapayZekaAsistani Asistan(IYapayZekaServisi yz, Func<VetNovaDbContext> fabrika) => new(yz, fabrika);

    private Task<AkilliAramaSonucu> Ara(string cumle, string cevap = BosCevap)
        => Asistan(new SahteYapayZeka(cevap), sunum.Fabrika).AkilliAraAsync(cumle, bugun: Bugun);

    private static string Etiketler(AkilliAramaSonucu s) => string.Join(" | ", s.Suzgec.Etiketler.Select(e => e.Metin));

    /// <summary>Yapay zeka boş cevap da verse, olmayan ölçütler de uydursa aynı doğru süzgeç çıkmalıdır.</summary>
    [Theory]
    [InlineData("geçen ay kusma şikayetiyle gelen kediler", "Tür: Kedi | Şikayet: kusma | Kasım 2026")]
    [InlineData("ödenmemiş faturası olan hastalar", "Ödenmemiş borç")]
    [InlineData("aşısı geciken köpekler", "Tür: Köpek | Aşı: Gecikti")]
    [InlineData("bu hafta gelen kuşlar", "Tür: Kuş | Bu hafta")]
    [InlineData("borcu olan kedi sahipleri", "Tür: Kedi | Ödenmemiş borç")]
    [InlineData("topallayan köpekler", "Tür: Köpek | Şikayet: topallama")]
    [InlineData("Zeynep Arslan'ın hayvanları", "Sahip: Zeynep Arslan")]
    [InlineData("son 10 günde öksürükle gelenler", "Şikayet: öksürük | Son 10 gün")]
    [InlineData("kasımda ishal olan köpek ve kediler", "Tür: Köpek | Tür: Kedi | Şikayet: ishal | Kasım 2026")]
    public async Task Ornek_cumleler_iki_tarihte_de_dogru_suzgeci_ve_sonuc_verir(string cumle, string etiketler)
    {
        foreach (var (fabrika, gun) in new[] { (bugunku.Fabrika, AramaVeritabani19.Bugun), (sunum.Fabrika, Bugun) })
            foreach (var cevap in new[] { BosCevap, UydurmaCevap })
            {
                var sonuc = await Asistan(new SahteYapayZeka(cevap), fabrika).AkilliAraAsync(cumle, bugun: gun);
                Assert.Equal(AramaDurumu.Anlasildi, sonuc.Durum);
                Assert.Equal(etiketler, Etiketler(sonuc));
                Assert.Empty(sonuc.Anlasilmayanlar);
                Assert.NotEmpty(sonuc.Satirlar);
                if (cevap == BosCevap)
                    cikti.WriteLine($"OLCUM {gun:dd.MM} | {cumle} | {sonuc.Satirlar.Count} | {string.Join(", ", sonuc.Satirlar.Select(s => s.Ad))}");
            }
    }

    [Theory]
    [InlineData("bugün hava nasıl", BosCevap)]
    [InlineData("bugün hava nasıl", """{"turler": ["Kedi"], "sikayetler": ["hava"], "tarih": "bugun"}""")]
    [InlineData("merhaba", BosCevap)]
    [InlineData("kusmayan kediler", UydurmaCevap)] // Tersini (kusan kedileri) göstermektense anlaşılmadı denir
    [InlineData("", BosCevap)]
    public async Task Anlasilmayan_cumlede_sonuc_uydurulmaz(string cumle, string cevap)
    {
        var sonuc = await Ara(cumle, cevap);
        Assert.Equal(AramaDurumu.Anlasilmadi, sonuc.Durum);
        Assert.True(sonuc.Suzgec.Bos);
        Assert.Empty(sonuc.Satirlar);
    }

    [Theory]
    [InlineData("kusan kediler", "kusma")]
    [InlineData("geçen ay kustu kedi", "kusma")]
    [InlineData("aksayan köpekler", "topallama")]
    public async Task Es_anlamli_fiiller_kavrama_cevrilir(string cumle, string sikayet)
        => Assert.Equal([sikayet], (await Ara(cumle)).Suzgec.Sikayetler);

    [Theory]
    [InlineData("borcu olanlar", OdemeOlcutu.Odenmemis)]
    [InlineData("ödememiş kediler", OdemeOlcutu.Odenmemis)]
    [InlineData("borçlu hastalar", OdemeOlcutu.Odenmemis)]
    [InlineData("borcu olmayan hastalar", OdemeOlcutu.Odenmis)]
    [InlineData("faturası ödenmiş köpekler", OdemeOlcutu.Odenmis)]
    public async Task Odeme_farkli_sozlerle_anlasilir(string cumle, OdemeOlcutu odeme)
        => Assert.Equal(odeme, (await Ara(cumle)).Suzgec.Odeme);

    [Theory]
    [InlineData("kdi kusma", "Kedi", "", "Tür: Kedi | Şikayet: kusma")]
    [InlineData("topallayan kopke", "Köpek", "", "Tür: Köpek | Şikayet: topallama")]
    [InlineData("tavşnlar", "Tavşan", "", "Tür: Tavşan")]
    [InlineData("isal olan kediler", "Kedi", "ishal", "Tür: Kedi | Şikayet: ishal")]
    [InlineData("öksrüen köpek", "Köpek", "öksürük", "Tür: Köpek | Şikayet: öksürük")]
    public async Task Yazim_hatasi_yapay_zeka_onerisiyle_birlikte_anlasilir(string cumle, string tur, string sikayet, string etiketler)
    {
        var sonuc = await Ara(cumle, JsonSerializer.Serialize(new { turler = new[] { tur }, sikayetler = new[] { sikayet } }));
        Assert.Equal(etiketler, Etiketler(sonuc));
        Assert.Empty(sonuc.Anlasilmayanlar);
    }

    [Theory]
    [InlineData("kdi kusma", """{"turler": []}""")]                        // Yapay zeka önermedi: benzerlik tek başına yetmez
    [InlineData("zıplayan kusma", """{"turler": ["Kedi", "Kuş"]}""")]      // Öneri var ama cümlede benzeri yok
    public async Task Yazim_hatasi_tek_kanitla_kabul_edilmez(string cumle, string cevap)
        => Assert.Equal("Şikayet: kusma", Etiketler(await Ara(cumle, cevap)));

    [Fact]
    public async Task Kismen_anlasilan_cumlede_arama_yapilir_ve_anlasilmayan_soylenir()
    {
        var sonuc = await Ara("zıplayan kediler");
        Assert.Equal("Tür: Kedi", Etiketler(sonuc));
        Assert.Equal(["zıplayan"], sonuc.Anlasilmayanlar);
        Assert.NotEmpty(sonuc.Satirlar);
    }

    [Fact]
    public async Task Sonuc_yoksa_etiketler_kalir()
    {
        var sonuc = await Ara("bugün topallayan balıklar");
        Assert.Equal(AramaDurumu.Anlasildi, sonuc.Durum);
        Assert.Equal("Tür: Balık | Şikayet: topallama | Bugün", Etiketler(sonuc));
        Assert.Empty(sonuc.Satirlar);
    }

    [Fact]
    public async Task Yalnizca_kisi_aranirsa_yapay_zekaya_hic_sorulmaz()
    {
        var yz = new SahteYapayZeka(BosCevap);
        var sonuc = await Asistan(yz, sunum.Fabrika).AkilliAraAsync("Zeynep Arslan'ın hayvanları", bugun: Bugun);
        Assert.Equal(0, yz.CagriSayisi);
        Assert.Null(sonuc.Kaynak);
        Assert.All(sonuc.Satirlar, s => Assert.Equal("Zeynep Arslan", s.SahipAdi));
    }

    [Fact]
    public async Task Yapay_zeka_cevap_vermezse_kelime_aramasi_yapilir_ve_soylenir()
    {
        var sonuc = await Asistan(new SahteSaglayici(SahteDavranis.Kapali), sunum.Fabrika)
            .AkilliAraAsync("geçen ay kusan kediler", bugun: Bugun);
        Assert.Equal(AramaDurumu.KelimeAramasi, sonuc.Durum);
        Assert.Contains("normal kelime araması", sonuc.Aciklama);
        Assert.Equal(["tarih"], sonuc.Anlasilmayanlar);
        Assert.Contains(sonuc.Satirlar, s => s.Ad == "Mia");
    }

    [Fact]
    public async Task Yapay_zeka_kapaliyken_aranacak_kelime_yoksa_nedeni_soylenir()
    {
        var sonuc = await Asistan(new SahteSaglayici(SahteDavranis.Kapali), sunum.Fabrika)
            .AkilliAraAsync("ödenmemiş faturası olan hastalar", bugun: Bugun);
        Assert.Equal(AramaDurumu.Anlasilmadi, sonuc.Durum);
        Assert.Contains("bulunabilecek bir kelime yok", sonuc.Aciklama);
    }

    [Theory]
    [InlineData("kusan kediler", 1)]
    [InlineData("hasanın kusan kedisi", 0)] // "hasanın" kayıtlı olmayan bir isim olabilir
    [InlineData("Hasan Bey'in kusan kedisi", 0)]
    public async Task Taninmayan_kelime_varsa_Gemini_yedegi_kullanilmaz(string cumle, int geminiCagrisi)
    {
        var gemini = new SahteSaglayici(SahteDavranis.CevapVerir, "Gemini");
        var yz = new YedekliYapayZekaServisi(new SahteSaglayici(SahteDavranis.Kapali), gemini, new YedekDurumu());
        await Asistan(yz, sunum.Fabrika).AkilliAraAsync(cumle, bugun: Bugun);
        Assert.Equal(geminiCagrisi, gemini.CagriSayisi);
    }

    [Fact]
    public async Task Gemini_asil_saglayici_olsa_da_taninmayan_kelimeli_cumle_gonderilmez()
    {
        var baglanti = new SahteGeminiBaglantisi(HttpStatusCode.OK, "{}");
        var gemini = new GeminiServisi("sahte-anahtar", "model", TimeSpan.FromSeconds(5), baglanti);
        var sonuc = await Asistan(gemini, sunum.Fabrika).AkilliAraAsync("hasanın kusan kedisi", bugun: Bugun);
        Assert.Equal(string.Empty, baglanti.SonGovde);
        Assert.Equal(AramaDurumu.KelimeAramasi, sonuc.Durum);
    }

    /// <summary>Sağlayıcılara giden gerçek HTTP gövdesinde ad, soyad, ekli halleri ve telefon aranır.</summary>
    [Theory]
    [InlineData("Zeynep Arslan'ın geçen ay kusan kedisi", "zeyne", "arslan")]
    [InlineData("geçen ay kusan zeynebin kedisi", "zeyne")]
    [InlineData("Arslanların kusan kedisi", "arslan")]
    [InlineData("ZEYNEP ARSLANDAN kusan kedi", "zeyne", "arslan")]
    [InlineData("can yıldızın topallayan köpeği 0555 000 20 01", "can y", "yıldız", "555", "2001", "20 01")]
    [InlineData("telefonu +90 (555) 000-20-01 olan topallayan köpek", "555", "20-01", "2001")]
    [InlineData("çipi 900123456789001 olan topallayan köpek", "900123", "9001")]
    public async Task Kisisel_bilgi_gercek_istek_govdesinde_yok(string cumle, params string[] yasaklar)
    {
        var ollamaBaglantisi = new SahteGeminiBaglantisi(HttpStatusCode.OK,
            JsonSerializer.Serialize(new { message = new { content = BosCevap } }));
        var geminiBaglantisi = new SahteGeminiBaglantisi(HttpStatusCode.OK,
            JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new[] { new { text = BosCevap } } } } } }));
        var sure = TimeSpan.FromSeconds(5);

        foreach (var (yz, baglanti) in new (IYapayZekaServisi, SahteGeminiBaglantisi)[]
        {
            (new OllamaServisi("http://localhost:11434", "model", sure, ollamaBaglantisi), ollamaBaglantisi),
            (new GeminiServisi("sahte-anahtar", "model", sure, geminiBaglantisi), geminiBaglantisi),
        })
        {
            var sonuc = await Asistan(yz, sunum.Fabrika).AkilliAraAsync(cumle, bugun: Bugun);
            Assert.Equal(AramaDurumu.Anlasildi, sonuc.Durum);
            Assert.NotEmpty(sonuc.Satirlar);

            // JSON'da Türkçe harfler \u0131 gibi yazılır; çözülmeden aranırsa test hiçbir şeyi yakalamazdı.
            using var belge = JsonDocument.Parse(baglanti.SonGovde);
            var govde = JsonSerializer.Serialize(belge.RootElement, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })
                .ToLower(new System.Globalization.CultureInfo("tr-TR"));
            Assert.Contains("köpe", govde); // Gövde gerçekten okunuyor (istem metni içinde)
            Assert.All(yasaklar, y => Assert.DoesNotContain(y, govde));
        }
    }

    [Fact]
    public async Task Yeni_arama_baslayinca_eskisi_iptal_edilir()
    {
        using var iptal = new CancellationTokenSource();
        var arama = Asistan(new SahteSaglayici(SahteDavranis.CevapVermez), sunum.Fabrika).AkilliAraAsync("kusan kediler", iptal.Token, Bugun);
        iptal.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => arama);
    }

    [Fact]
    public async Task Arama_veritabanini_degistirmez()
    {
        (int, int, int, int) Say()
        {
            using var db = sunum.Fabrika();
            return (db.Hayvanlar.Count(), db.Sahipler.Count(), db.Muayeneler.Count(), db.Faturalar.Count());
        }
        var once = Say();
        await Ara("ödenmemiş faturası olan hastalar");
        Assert.Equal(once, Say());
        // Servisin dışarıya açık metotları yalnızca arama yapar.
        Assert.Equal(["Ara", "KelimeAra"], typeof(AramaServisi)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
            .Select(m => m.Name).Order());
    }
}
