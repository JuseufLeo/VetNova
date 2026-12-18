using Microsoft.Extensions.Configuration;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Sahte sağlayıcının davranışı (gerçek Ollama/Gemini'ye istek atılmaz).</summary>
public enum SahteDavranis
{
    CevapVerir,
    CevapVermez,   // Zaman aşımı: iptal edilene kadar bekler
    Kapali,        // Bağlantı kurulamaz (HttpRequestException)
    KotaDolu,      // Sağlayıcı anlaşılır hata döndürür (IslemHatasiException)
}

/// <summary>Ollama ya da Gemini yerine geçen sahte sağlayıcı: çağrıları ve ısıtmayı sayar, istenen davranışı gösterir.</summary>
internal sealed class SahteSaglayici(SahteDavranis davranis, string kaynak = "Yerel yapay zeka", string cevap = "Sahte özet.") : YapayZekaServisiTemeli
{
    public SahteDavranis Davranis { get; set; } = davranis;
    public int CagriSayisi;
    public int IsitmaSayisi;
    public string SonKullaniciMesaji { get; private set; } = string.Empty;

    public override string SaglayiciAdi => kaynak;
    public override string KaynakEtiketi => kaynak;
    protected override string UlasilamadiMesaji => $"{kaynak} kapalı.";

    public override Task HazirlaAsync(CancellationToken iptal = default)
    {
        Interlocked.Increment(ref IsitmaSayisi);
        return Task.CompletedTask;
    }

    protected override async Task<string> TamamlaAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
    {
        Interlocked.Increment(ref CagriSayisi);
        SonKullaniciMesaji = kullaniciMesaji;
        switch (Davranis)
        {
            case SahteDavranis.CevapVermez:
                await Task.Delay(Timeout.Infinite, iptal);
                break;
            case SahteDavranis.Kapali:
                throw new HttpRequestException("Bağlantı reddedildi.");
            case SahteDavranis.KotaDolu:
                throw new IslemHatasiException($"{kaynak} ücretsiz kullanım sınırı doldu.");
        }
        return jsonIste ? Senaryolar.GecerliCevap : cevap;
    }
}

/// <summary>
/// Yedek kuralı: önce yerel yapay zeka (20 sn), olmazsa Gemini (15 sn), o da olmazsa hazır özet/şablon/uyarı.
/// Testlerde süreler kısaltılır (100 ms); gerçek internet isteği atılmaz.
/// </summary>
public class YedekliYapayZekaTestleri
{
    private static readonly TimeSpan Kisa = TimeSpan.FromMilliseconds(100);

    private static YedekliYapayZekaServisi Yedekli(SahteSaglayici ollama, SahteSaglayici? gemini, YedekDurumu? durum = null)
        => new(ollama, gemini, durum ?? new YedekDurumu(), asilSure: Kisa, yedekSure: Kisa);

    private static SahteSaglayici Gemini(SahteDavranis davranis = SahteDavranis.CevapVerir) => new(davranis, "Gemini", "Gemini özeti.");

    [Fact]
    public async Task Ollama_cevap_verirse_yedek_kullanilmaz_ve_kaynak_yerel_yazilir()
    {
        var ollama = new SahteSaglayici(SahteDavranis.CevapVerir);
        var gemini = Gemini();

        var (metin, kaynak) = await Yedekli(ollama, gemini).KaynakliAsync((yz, t) => yz.GunOzetiAsync(new PanoOzeti(), t));

        Assert.Equal("Sahte özet.", metin);
        Assert.Equal("Yerel yapay zeka", kaynak);
        Assert.Equal(0, gemini.CagriSayisi);
    }

    [Fact]
    public async Task Ollama_zaman_asimina_ugrarsa_Gemini_cevaplar_ve_model_isitmasi_baslatilir()
    {
        var ollama = new SahteSaglayici(SahteDavranis.CevapVermez);
        var gemini = Gemini();
        var (bugun, gecmis) = Senaryolar.Duman();

        var taslak = await Yedekli(ollama, gemini).NotuDuzenleAsync(bugun, gecmis);

        Assert.Equal("Gemini (yedek)", taslak.Kaynak);
        Assert.Equal(1, gemini.CagriSayisi);
        await Task.Delay(200);                 // Arka plandaki ısıtma çalışsın
        Assert.Equal(1, ollama.IsitmaSayisi);  // 20 sn'de kesilen istek model yüklemesini yarıda bırakmasın
    }

    [Fact]
    public async Task Ollama_kapaliysa_Gemini_cevaplar_ve_sonraki_istekler_60_sn_dogrudan_Gemini_ye_gider()
    {
        var simdi = new DateTime(2026, 12, 18, 10, 0, 0);
        var durum = new YedekDurumu(() => simdi);
        var ollama = new SahteSaglayici(SahteDavranis.Kapali);
        var gemini = Gemini();
        var yedekli = Yedekli(ollama, gemini, durum);
        var kayitlar = AsiKayitlari();

        // Aşı hatırlatma: üç sahip art arda; yerel yapay zeka yalnızca ilkinde denenir.
        for (int i = 0; i < 3; i++)
            await yedekli.AsiHatirlatmasiAsync(kayitlar, DateTime.Today);

        Assert.Equal(1, ollama.CagriSayisi);
        Assert.Equal(3, gemini.CagriSayisi);

        simdi = simdi.AddSeconds(61);          // 60 sn geçti: yerel yapay zeka yeniden denenir
        ollama.Davranis = SahteDavranis.CevapVerir;
        var (_, kaynak) = await yedekli.KaynakliAsync((yz, t) => yz.GunOzetiAsync(new PanoOzeti(), t));
        Assert.Equal("Yerel yapay zeka", kaynak);
    }

    [Fact]
    public async Task Zaman_asiminda_sonraki_istek_de_20_sn_beklemeden_Gemini_ye_gider()
    {
        var ollama = new SahteSaglayici(SahteDavranis.CevapVermez);
        var gemini = Gemini();
        var yedekli = new YedekliYapayZekaServisi(ollama, gemini, new YedekDurumu(), asilSure: TimeSpan.FromSeconds(2), yedekSure: Kisa);

        await yedekli.GunOzetiAsync(new PanoOzeti());     // İlki 2 sn bekler
        var saat = System.Diagnostics.Stopwatch.StartNew();
        await yedekli.GunOzetiAsync(new PanoOzeti());     // İkincisi beklemez

        Assert.True(saat.Elapsed < TimeSpan.FromSeconds(1), $"İkinci istek {saat.Elapsed.TotalMilliseconds:0} ms bekledi");
        Assert.Equal(1, ollama.CagriSayisi);
        Assert.Equal(2, gemini.CagriSayisi);
    }

    [Theory]
    [InlineData(SahteDavranis.CevapVermez)]
    [InlineData(SahteDavranis.Kapali)]
    [InlineData(SahteDavranis.KotaDolu)]
    public async Task Gemini_de_basarisiz_olursa_anlasilir_hata_verir_cokmez(SahteDavranis geminiDavranisi)
    {
        var yedekli = Yedekli(new SahteSaglayici(SahteDavranis.Kapali), Gemini(geminiDavranisi));

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() => yedekli.HastaOzetiAsync(Senaryolar.Duman().Bugun.Hayvan));

        Assert.Contains("Yerel yapay zeka", hata.Message);
        Assert.Contains("Gemini yedeği de kullanılamadı", hata.Message);
    }

    [Fact]
    public async Task Kullanici_iptal_ederse_Gemini_ye_gecilmez()
    {
        var ollama = new SahteSaglayici(SahteDavranis.CevapVermez);
        var gemini = Gemini();
        var yedekli = new YedekliYapayZekaServisi(ollama, gemini, new YedekDurumu(), asilSure: TimeSpan.FromSeconds(5), yedekSure: Kisa);
        using var iptal = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => yedekli.GunOzetiAsync(new PanoOzeti(), iptal.Token));

        Assert.Equal(0, gemini.CagriSayisi);
        Assert.Equal(0, ollama.IsitmaSayisi);
    }

    [Fact]
    public async Task Yedek_kapaliysa_Ollama_hatasi_dogrudan_doner()
    {
        var yedekli = Yedekli(new SahteSaglayici(SahteDavranis.CevapVermez), gemini: null);

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() => yedekli.GunOzetiAsync(new PanoOzeti()));

        Assert.Contains("cevap vermedi", hata.Message);
        Assert.Equal(Kisa, yedekli.EnFazlaBekleme);
    }

    [Fact]
    public async Task Hekim_notu_bossa_yedege_gecilmez()
    {
        var gemini = Gemini();
        var (bugun, gecmis) = Senaryolar.Duman();
        bugun.HekimNotu = null;
        bugun.Sikayet = null;

        await Assert.ThrowsAsync<GecersizVeriException>(() => Yedekli(new SahteSaglayici(SahteDavranis.CevapVerir), gemini).NotuDuzenleAsync(bugun, gecmis));

        Assert.Equal(0, gemini.CagriSayisi);
    }

    [Fact]
    public async Task Isitmaya_20_sn_siniri_uygulanmaz()
    {
        var ollama = new YavasIsinanSaglayici(TimeSpan.FromMilliseconds(400));
        var yedekli = new YedekliYapayZekaServisi(ollama, Gemini(), new YedekDurumu(), asilSure: Kisa, yedekSure: Kisa);

        await yedekli.HazirlaAsync();

        Assert.True(ollama.IsitmaTamamlandi);
    }

    // ---------- Ayar dosyasından açma / kapatma ----------

    private static IConfiguration Ayarlar(params (string Anahtar, string Deger)[] degerler)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(degerler.Select(d => new KeyValuePair<string, string?>($"YapayZeka:{d.Anahtar}", d.Deger)))
            .Build();

    [Theory]
    [InlineData("true", "anahtar-ornek", true)]
    [InlineData(null, "anahtar-ornek", true)]      // Ayar yazılmamışsa yedek açıktır
    [InlineData("false", "anahtar-ornek", false)]  // Ayardan kapatıldı
    [InlineData("true", "", false)]                // Anahtar yok: yedek sessizce kapalı
    public void Yedek_ayar_dosyasindan_acilip_kapatilir(string? yedekAcik, string anahtar, bool yedekVar)
    {
        var degerler = new List<(string, string)>
        {
            ("Saglayici", "Ollama"), ("OllamaModeli", "ornek-model"), ("GeminiModeli", "ornek-gemini"), ("GeminiAnahtari", anahtar),
            ("AsilSureSaniye", "20"), ("YedekSureSaniye", "15"),
        };
        if (yedekAcik is not null)
            degerler.Add(("YedekAcik", yedekAcik));

        var yedekli = YapayZekaFabrikasi.YedekliOlustur(Ayarlar(degerler.ToArray()), new YedekDurumu());

        Assert.IsType<OllamaServisi>(yedekli.Asil);
        Assert.Equal(yedekVar, yedekli.Yedek is GeminiServisi);
        Assert.Equal(TimeSpan.FromSeconds(yedekVar ? 35 : 20), yedekli.EnFazlaBekleme);
    }

    // ---------- Yardımcılar ----------

    private static List<AsiKaydi> AsiKayitlari()
    {
        var (bugun, _) = Senaryolar.Duman();
        var kuduz = new Asi { Ad = "Kuduz", TekrarGun = 365 };
        return [new AsiKaydi { Hayvan = bugun.Hayvan, Asi = kuduz, UygulamaTarihi = DateTime.Today.AddDays(-360), SonrakiTarih = DateTime.Today.AddDays(5) }];
    }

    /// <summary>Isıtması 20 sn sınırından uzun süren sağlayıcı.</summary>
    private sealed class YavasIsinanSaglayici(TimeSpan isitmaSuresi) : YapayZekaServisiTemeli
    {
        public bool IsitmaTamamlandi { get; private set; }
        public override string SaglayiciAdi => "Yavaş";
        protected override string UlasilamadiMesaji => "Yok.";

        public override async Task HazirlaAsync(CancellationToken iptal = default)
        {
            await Task.Delay(isitmaSuresi, iptal);
            IsitmaTamamlandi = true;
        }

        protected override Task<string> TamamlaAsync(string s, string k, bool j, CancellationToken iptal) => Task.FromResult("Tamam.");
    }
}
