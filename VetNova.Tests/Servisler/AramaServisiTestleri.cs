using Microsoft.EntityFrameworkCore;
using VetNova.Business;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// Akıllı aramanın sorgusu, demo verisi üzerinde. "Bugün" sabittir: 19 Aralık (geliştirme günü) ve 31 Aralık (sunum günü).
/// </summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class AramaServisiTestleri(SunumVeritabani sunum, AramaVeritabani19 bugunku)
    : IClassFixture<SunumVeritabani>, IClassFixture<AramaVeritabani19>
{
    public static readonly TheoryData<string, AramaSuzgeci, string> Ornekler = new()
    {
        { "geçen ay kusma kediler", new() { Turler = [HayvanTuru.Kedi], Sikayetler = ["kusma"] }, "gecen_ay" },
        { "ödenmemiş", new() { Odeme = OdemeOlcutu.Odenmemis }, "" },
        { "aşısı geciken köpekler", new() { Turler = [HayvanTuru.Kopek], AsiDurumlari = [AsiDurumu.Gecikti] }, "" },
        { "bu hafta kuşlar", new() { Turler = [HayvanTuru.Kus] }, "bu_hafta" },
        { "borçlu kedi", new() { Turler = [HayvanTuru.Kedi], Odeme = OdemeOlcutu.Odenmemis }, "" },
        { "topallayan köpekler", new() { Turler = [HayvanTuru.Kopek], Sikayetler = ["topallama"] }, "" },
        { "Zeynep Arslan", new() { Sahipler = ["Zeynep Arslan"] }, "" },
        { "son 10 gün öksürük", new() { Sikayetler = ["öksürük"] }, "son_gun:10" },
        { "kasımda ishal", new() { Turler = [HayvanTuru.Kedi, HayvanTuru.Kopek], Sikayetler = ["ishal"] }, "ay:11" },
    };

    [Theory]
    [MemberData(nameof(Ornekler))]
    public void Ornek_aramalar_hem_bugun_hem_sunum_gununde_sonuc_verir(string ad, AramaSuzgeci suzgec, string tarih)
    {
        foreach (var (fabrika, gun) in new[] { (bugunku.Fabrika, AramaVeritabani19.Bugun), (sunum.Fabrika, SunumVeritabani.Bugun) })
        {
            var sonuc = new AramaServisi(fabrika).Ara(suzgec with { Tarih = TarihIfadesiKurali.Coz(tarih, gun) }, gun);
            Assert.True(sonuc.Count > 0, $"{gun:dd.MM}: \"{ad}\" sonuç vermedi");
            Assert.All(sonuc, s => Assert.True(suzgec.Turler.Count == 0 || suzgec.Turler.Contains(s.Tur)));
        }
    }

    private static readonly DateTime Bugun = SunumVeritabani.Bugun;
    private readonly AramaServisi _arama = new(sunum.Fabrika);

    [Fact]
    public void Sikayet_tarih_ve_odeme_ayni_ziyarette_aranir()
    {
        // Mia 40 gün önce (21 Kasım) kusmayla geldi ve faturası kısmen ödendi; 150 gün önceki kusmanın faturası ödendi.
        var suzgec = new AramaSuzgeci { Hastalar = ["Mia"], Sikayetler = ["kusma"], Odeme = OdemeOlcutu.Odenmemis };
        var mia = Assert.Single(_arama.Ara(suzgec with { Tarih = TarihIfadesiKurali.Coz("gecen_ay", Bugun) }, Bugun));
        Assert.StartsWith("21.11.2026 · 2 gündür iştahsızlık, 3 kez kusma · borç", mia.EslesenKayit);
        Assert.Empty(_arama.Ara(suzgec with { Tarih = TarihIfadesiKurali.Coz("ay:8", Bugun) }, Bugun));
    }

    [Fact]
    public void Odenmemis_ve_geciken_sayilari_diger_ekranlarla_aynidir()
    {
        using var db = sunum.Fabrika();
        var borclular = db.Faturalar.Where(f => f.Durum != FaturaDurumu.Odendi).Select(f => f.Muayene.HayvanId).Distinct().Order().ToList();
        Assert.Equal(borclular, _arama.Ara(new() { Odeme = OdemeOlcutu.Odenmemis }, Bugun).Select(s => s.Id).Order());

        var geciken = new AsiServisi(sunum.Fabrika).Gecikmisler(Bugun).Select(a => a.HayvanId).Distinct().Order();
        Assert.Equal(geciken, _arama.Ara(new() { AsiDurumlari = [AsiDurumu.Gecikti] }, Bugun).Select(s => s.Id).Order());
    }

    [Theory]
    [InlineData("2001")]
    [InlineData("05550002001")]
    [InlineData("905550002001")]
    [InlineData("900123456789001")]
    public void Telefon_ve_mikrocip_ile_bulunur(string numara)
        => Assert.Contains(_arama.Ara(new() { Numaralar = [numara] }, Bugun), s => s.Ad == "Duman");

    [Fact]
    public void Ad_tam_kelime_olarak_aranir_ve_bos_suzgec_sonuc_vermez()
    {
        Assert.All(_arama.Ara(new() { Sahipler = ["Can"] }, Bugun), s => Assert.Contains("Can", s.SahipAdi.Split(' ')));
        Assert.Empty(_arama.Ara(new() { Sahipler = ["Olmayan Kişi"] }, Bugun));
        Assert.Empty(_arama.Ara(new(), Bugun));
    }

    [Fact]
    public void Kelime_aramasi_kelimelerin_hepsini_arar()
    {
        var sonuc = _arama.KelimeAra(["kusan", "kediler"], new());
        Assert.Contains(sonuc, s => s.Ad == "Mia");
        Assert.All(sonuc, s => Assert.Equal(HayvanTuru.Kedi, s.Tur));
        Assert.Empty(_arama.KelimeAra([], new()));
    }
}

/// <summary>19 Aralık 2026 varsayımıyla kurulan demo verisi.</summary>
public sealed class AramaVeritabani19 : IDisposable
{
    public static readonly DateTime Bugun = new(2026, 12, 19);
    public Func<VetNovaDbContext> Fabrika { get; } = SunumVeritabani.FabrikaOlustur("VetNovaAramaTestDb");
    public AramaVeritabani19() => SunumVeritabani.Kur(Fabrika, Bugun);
    public void Dispose() => SunumVeritabani.Sil(Fabrika);
}
