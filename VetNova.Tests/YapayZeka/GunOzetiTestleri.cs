using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Günün özeti: günde bir kez hazırlanma, yapay zekasız hazır özet ve gizlilik.</summary>
public class GunOzetiTestleri
{
    [Theory]
    [InlineData(118, 100, 18)]
    [InlineData(8, 10, -20)]
    [InlineData(5, 5, 0)]
    public void Haftalik_degisim_yuzdesi_hesaplanir(int buHafta, int gecenHafta, int beklenen)
        => Assert.Equal(beklenen, OzetServisi.DegisimYuzdesi(buHafta, gecenHafta));

    [Fact]
    public void Gecen_hafta_hasta_yoksa_degisim_hesaplanmaz()
        => Assert.Null(OzetServisi.DegisimYuzdesi(5, 0));

    [Fact]
    public async Task Gun_ozeti_isteminde_hekim_ve_sahip_adi_yoktur()
    {
        var (bugun, _) = Senaryolar.Duman();
        var pano = new PanoOzeti
        {
            BugununAkisi = [new Randevu { Hayvan = bugun.Hayvan, Veteriner = Senaryolar.DrAhmet, Tarih = DateTime.Today.AddHours(10), Neden = "Topallama" }],
        };
        var yz = new SahteYapayZeka("- Özet");

        await yz.GunOzetiAsync(pano);

        Assert.Contains("Duman (Köpek)", yz.SonKullaniciMesaji);
        Assert.Contains("Topallama", yz.SonKullaniciMesaji);
        foreach (var kisisel in new[] { "Ahmet Kaya", "Dr.", "Can Yıldız", "0555" })
            Assert.DoesNotContain(kisisel, yz.SonKullaniciMesaji);
    }

    [Fact]
    public async Task Gun_ozeti_isteminde_randevular_durumlarina_gore_ayri_basliklarda_verilir()
    {
        var (bugun, _) = Senaryolar.Duman();
        Randevu R(string ad, double saat, RandevuDurumu durum)
            => new() { Hayvan = new Hayvan { Ad = ad, Tur = HayvanTuru.Kedi }, Tarih = DateTime.Today.AddHours(saat), Neden = "Kontrol", Durum = durum };
        var pano = new PanoOzeti
        {
            BugununAkisi =
            [
                R("Boncuk", 9, RandevuDurumu.Tamamlandi),
                new Randevu { Hayvan = bugun.Hayvan, Tarih = DateTime.Today.AddHours(10.5), Neden = "Topallama", Durum = RandevuDurumu.Geldi },
                R("Mia", 11.5, RandevuDurumu.Bekliyor),
                R("Zorro", 13, RandevuDurumu.Iptal),
            ],
        };
        var yz = new SahteYapayZeka("- Özet");

        await yz.GunOzetiAsync(pano);

        // Her hasta kendi durum başlığının altında: Duman "geldi" bölümünde, "henüz gelmedi" bölümünde değil.
        string Bolum(string baslik)
        {
            var metin = yz.SonKullaniciMesaji!;
            int bas = metin.IndexOf(baslik, StringComparison.Ordinal);
            Assert.True(bas >= 0, $"'{baslik}' başlığı yok");
            int son = metin.IndexOf(Environment.NewLine + Environment.NewLine, bas, StringComparison.Ordinal);
            return son < 0 ? metin[bas..] : metin[bas..son];
        }
        Assert.Contains("Duman (Köpek)", Bolum("KLİNİĞE GELDİ"));
        Assert.DoesNotContain("Duman", Bolum("HENÜZ KLİNİĞE GELMEDİ"));
        Assert.Contains("Mia", Bolum("HENÜZ KLİNİĞE GELMEDİ"));
        Assert.Contains("Boncuk", Bolum("MUAYENESİ TAMAMLANDI"));
        Assert.Contains("Zorro", Bolum("İPTAL EDİLDİ"));
        Assert.DoesNotContain("MUAYENEDE", yz.SonKullaniciMesaji); // Boş grup başlığı yazılmaz.
    }

    [Fact]
    public void Hazir_ozet_sayilari_ve_siradaki_hastayi_icerir()
    {
        var (bugun, _) = Senaryolar.Duman();
        var randevu = new Randevu { Hayvan = bugun.Hayvan, Tarih = DateTime.Today.AddHours(10.5), Neden = "Sol arka bacakta topallama", Durum = RandevuDurumu.Geldi };
        var pano = new PanoOzeti
        {
            SiradakiHasta = randevu, BugununAkisi = [randevu], BugunkuRandevuSayisi = 5, TamamlananRandevuSayisi = 1,
            AsisiYaklasanSayisi = 3, AsisiGecikmisSayisi = 1, BekleyenOdemeSayisi = 3, BekleyenOdemeTutari = 2890,
        };

        var metin = GunOzetiSablonu.Olustur(pano);

        Assert.Contains("Bugün 5 randevu var; 1 tanesi tamamlandı.", metin);
        Assert.Contains("Sıradaki hasta: Duman (Köpek), 10:30, Sol arka bacakta topallama.", metin);
        Assert.Contains("3 fatura, 2.890 TL", metin);
    }
}

[Collection(VeritabaniKoleksiyonu.Ad)]
public class GunOzetiAsistanTestleri : VeritabaniTestiTemeli, IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "VetNovaTest-" + Guid.NewGuid().ToString("N"));

    public GunOzetiAsistanTestleri(TestVeritabani vt) : base(vt) { }

    public void Dispose()
    {
        if (Directory.Exists(_klasor))
            Directory.Delete(_klasor, recursive: true);
    }

    [Fact]
    public async Task Gun_ozeti_gunde_bir_kez_hazirlanir_yenile_ile_tekrar_hazirlanir()
    {
        var yz = new SahteYapayZeka("- Bugün sakin bir gün.");
        var asistan = new YapayZekaAsistani(yz, Fabrika, new GunOzetiOnbellegi(_klasor));

        var ilk = await asistan.GunOzetiAsync();
        var ikinci = await asistan.GunOzetiAsync();          // Ana ekrana tekrar girildi
        Assert.Equal(1, yz.CagriSayisi);                       // Yapay zeka yeniden çağrılmadı
        Assert.Equal(ilk.Metin, ikinci.Metin);
        Assert.True(ikinci.YapayZekaIle);

        await asistan.GunOzetiAsync(yenidenHazirla: true);   // "Yenile" düğmesi
        Assert.Equal(2, yz.CagriSayisi);

        // Uygulama kapanıp açılsa da (yeni asistan nesnesi) aynı gün yeniden çağrılmaz.
        await new YapayZekaAsistani(yz, Fabrika, new GunOzetiOnbellegi(_klasor)).GunOzetiAsync();
        Assert.Equal(2, yz.CagriSayisi);
    }

    [Fact]
    public async Task Yapay_zeka_calismazsa_hazir_ozet_doner_ve_saklanmaz()
    {
        var bozuk = new SahteYapayZeka(() => throw new HttpRequestException("kapalı"));
        var onbellek = new GunOzetiOnbellegi(_klasor);

        var sonuc = await new YapayZekaAsistani(bozuk, Fabrika, onbellek).GunOzetiAsync();

        Assert.False(sonuc.YapayZekaIle);
        Assert.Equal("Sahte sağlayıcıya ulaşılamadı.", sonuc.SablonNedeni);
        Assert.StartsWith("- Bugün", sonuc.Metin);
        Assert.Null(onbellek.Oku(DateTime.Today)); // Sonraki girişte yapay zeka yeniden denenir

        var calisan = new SahteYapayZeka("- Yapay zeka özeti");
        var ikinci = await new YapayZekaAsistani(calisan, Fabrika, onbellek).GunOzetiAsync();
        Assert.True(ikinci.YapayZekaIle);
        Assert.Equal(1, calisan.CagriSayisi);
    }

    [Fact]
    public void Pano_yeni_sayilari_hesaplar()
    {
        var pano = new OzetServisi(Fabrika).PanoyuGetir();

        // Örnek veride 6 hasta geçmiş aylarda, 2'si (Tosbi, Fındık) bu ay kaydedildi; diğer testler bu ay yeni hasta ekleyebilir.
        Assert.InRange(pano.BuAyYeniHastaSayisi, 2, pano.KayitliHastaSayisi - 6);
        Assert.True(pano.TamamlananRandevuSayisi >= 1);      // Boncuk bugün tamamlandı
        Assert.True(pano.TamamlananRandevuSayisi <= pano.BugunkuRandevuSayisi);
    }
}
