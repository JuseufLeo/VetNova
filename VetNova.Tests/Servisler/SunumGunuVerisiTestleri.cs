using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Business;
using VetNova.Data;
using VetNova.Data.OrnekVeri;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// Demo verisini "bugün 31 Aralık 2026" (sunum günü) varsayımıyla ayrı bir veritabanına kurar.
/// Testler bu veriyi yalnızca okur; bitince veritabanı silinir. Uygulamanın veritabanına dokunulmaz.
/// </summary>
public sealed class SunumVeritabani : IDisposable
{
    public static readonly DateTime Bugun = new(2026, 12, 31);

    public Func<VetNovaDbContext> Fabrika { get; } = FabrikaOlustur("VetNovaSunumTestDb");

    public SunumVeritabani() => Kur(Fabrika, Bugun);

    public void Dispose() => Sil(Fabrika);

    public static Func<VetNovaDbContext> FabrikaOlustur(string ad)
    {
        // AttachDBFilename boş: uygulamanın veritabanı dosyasına (VetNovaDb.mdf) asla bağlanmasın.
        var baglanti = new SqlConnectionStringBuilder(VeritabaniBaglantisi.BaglantiDizesi()) { InitialCatalog = ad, AttachDBFilename = string.Empty };
        var secenekler = new DbContextOptionsBuilder<VetNovaDbContext>().UseSqlServer(baglanti.ConnectionString).Options;
        return () => new VetNovaDbContext(secenekler);
    }

    public static void Kur(Func<VetNovaDbContext> fabrika, DateTime bugun)
    {
        using var db = fabrika();
        db.Database.EnsureDeleted();
        db.Database.Migrate();
        OrnekVeriYukleyici.Yukle(db, bugun);
    }

    public static void Sil(Func<VetNovaDbContext> fabrika)
    {
        using var db = fabrika();
        db.Database.EnsureDeleted();
    }
}

[Collection(VeritabaniKoleksiyonu.Ad)]
public class SunumGunuVerisiTestleri(SunumVeritabani vt) : IClassFixture<SunumVeritabani>
{
    private static readonly DateTime Bugun = SunumVeritabani.Bugun;
    private readonly Func<VetNovaDbContext> _fabrika = vt.Fabrika;

    [Theory]
    [InlineData(IstatistikDonemi.BuAy)]
    [InlineData(IstatistikDonemi.Son3Ay)]
    [InlineData(IstatistikDonemi.BuYil)]
    public void Uc_donem_de_doludur(IstatistikDonemi donem)
    {
        var o = new IstatistikServisi(_fabrika).Getir(donem, Bugun);

        Assert.True(o.Muayene.Simdiki >= 50);
        Assert.True(o.YeniHasta.Simdiki >= 3);
        Assert.True(o.Kalan > 0 && o.Odenen.Simdiki > o.Kesilen.Simdiki * 0.8m); // Çoğu ödenmiş
        Assert.True(o.TureGoreHasta.Count >= 4);
        Assert.Equal(IstatistikServisi.EnFazlaIslem, o.EnSikIslemler.Count);
        Assert.Equal(2, o.HekimeGoreMuayene.Count);
        if (donem == IstatistikDonemi.BuYil)
        {
            Assert.Equal(0, o.Muayene.OncekiKayitSayisi); // 2025'te kayıt yok: yüzde de yok
            Assert.Null(o.Muayene.Yuzde);
        }
        else
        {
            Assert.All(o.ParaDilimleri, d => Assert.True(d.Kesilen > 0));
            Assert.InRange(o.Muayene.Yuzde!.Value, 1, 45); // Hafif artış
            Assert.NotNull(o.Kesilen.Yuzde);
            if (donem == IstatistikDonemi.BuAy)
                Assert.InRange(o.YeniHasta.Yuzde!.Value, -10, 30); // Önceki aya yakın ya da biraz fazla
            else
                Assert.InRange(o.YeniHasta.Yuzde!.Value, -20, 60); // Yeni kayıtlar ilk haftalara yığılmaz
        }
    }

    [Fact]
    public void Aylar_dalgalanir_ve_hafif_artar()
    {
        using var db = _fabrika();
        var aylar = db.Muayeneler.Where(m => m.Tarih >= new DateTime(2026, 7, 1)).Select(m => m.Tarih.Month).ToList()
            .GroupBy(a => a).OrderBy(g => g.Key).Select(g => g.Count()).ToList();
        var yazi = string.Join(", ", aylar);

        Assert.Equal(6, aylar.Count);
        Assert.True(aylar.Distinct().Count() >= 5, yazi);
        Assert.True(aylar.Skip(3).Sum() > aylar.Take(3).Sum(), yazi);
        Assert.True(aylar.Zip(aylar.Skip(1)).Any(c => c.Second < c.First), yazi); // Dümdüz artmaz
    }

    [Fact]
    public void Faturalarin_cogu_odenmis_birkaci_kismen_ya_da_hic_odenmemis()
    {
        using var db = _fabrika();
        var durumlar = db.Faturalar.Select(f => f.Durum).ToList();

        Assert.InRange(durumlar.Count(d => d == FaturaDurumu.Odenmedi), 2, 15);
        Assert.InRange(durumlar.Count(d => d == FaturaDurumu.KismenOdendi), 2, 20);
        Assert.True(durumlar.Count(d => d == FaturaDurumu.Odendi) > durumlar.Count * 0.9);
    }

    [Fact]
    public void Mia_ve_Duman_senaryolari_bozulmaz()
    {
        using var db = _fabrika();
        List<Muayene> Gecmis(string ad) => db.Muayeneler.Include(m => m.Hayvan).Where(m => m.Hayvan.Ad == ad).ToList();

        var miaGecmisi = Gecmis("Mia");
        Assert.Equal(3, miaGecmisi.Count);
        var bugunku = new Muayene
        {
            Id = -1, Hayvan = miaGecmisi[0].Hayvan, Tarih = Bugun.AddHours(11.5), Sikayet = "Yine kusuyor, gastrit kontrolü",
            Kalemler = { new MuayeneKalemi { Hizmet = db.Hizmetler.Single(h => h.Ad.StartsWith("Amoksisilin")) } },
        };
        var uyarilar = KlinikUyarilar.Hepsi(bugunku, miaGecmisi);
        Assert.Contains(uyarilar, u => u.Tur == UyariTuru.AlerjiCakismasi && u.Mesaj.Contains("Penisilin"));
        Assert.Equal(2, uyarilar.Count(u => u.Tur == UyariTuru.TekrarlayanSikayet));

        var dumanGecmisi = Gecmis("Duman");
        Assert.Equal(new DateTime(2026, 5, 12), Assert.Single(dumanGecmisi).Tarih.Date);
        var topallama = new Muayene { Id = -2, Hayvan = dumanGecmisi[0].Hayvan, Tarih = Bugun.AddHours(10.5), Sikayet = "Sol arka bacakta topallama" };
        Assert.Contains("sol arka bacak", Assert.Single(KlinikUyarilar.TekrarlayanSikayetler(topallama, dumanGecmisi)).Mesaj);
    }

    [Fact]
    public void Mia_ve_Duman_bugunun_bekleyen_listesindedir()
    {
        var adlar = new MuayeneServisi(_fabrika).BekleyenHastalar(Bugun).Select(b => b.HastaAdi).ToList();
        Assert.Contains("Mia", adlar);
        Assert.Contains("Duman", adlar);
    }

    [Fact]
    public void Ana_ekran_anlamlidir_ve_istatistiklerle_tutar()
    {
        var pano = new OzetServisi(_fabrika).PanoyuGetir(Bugun);
        var servis = new IstatistikServisi(_fabrika);

        // Bugünün randevuları
        Assert.Equal(8, pano.BugununAkisi.Count);
        Assert.Equal("Duman", pano.SiradakiHasta?.Hayvan.Ad);
        Assert.Contains(pano.BugununAkisi, r => r.Hayvan.Ad == "Mia");

        Assert.Equal((30, 27), (pano.HaftalikHastaSayisi.Values.Sum(), pano.GecenHaftaHastaSayisi));
        Assert.Equal((5, 8), (pano.AsisiGecikmisSayisi, pano.AsisiYaklasanSayisi)); // Geçmiş aylar aşı uyarılarını şişirmez
        Assert.Equal(pano.BuAyYeniHastaSayisi, servis.Getir(IstatistikDonemi.BuAy, Bugun).YeniHasta.Simdiki);
        // Bu verideki bütün faturalar 2026'da kesildiği için yılın kalanı = ana ekrandaki bekleyen ödeme.
        Assert.Equal(pano.BekleyenOdemeTutari, servis.Getir(IstatistikDonemi.BuYil, Bugun).Kalan);
    }

    [Fact]
    public void Fatura_numaralari_kesim_tarihiyle_birlikte_artar() => FaturaSirasiniKontrolEt(_fabrika, Bugun);

    [Fact]
    public void Yaklasan_ve_geciken_asilar_farkli_hasta_ve_sahiplerdedir_Mia_ve_Duman_degismez()
    {
        var satirlar = new AsiServisi(_fabrika).ListeGetir(null, [AsiDurumu.Gecikti, AsiDurumu.Yaklasiyor], Bugun).Satirlar;

        // Yalnızca Mia iki kez geçer (biri gecikmiş, biri yaklaşan); geri kalan her satır ayrı hasta ve ayrı sahiptir.
        var digerleri = satirlar.Where(s => s.HastaAdi != "Mia").ToList();
        Assert.Equal(digerleri.Count, digerleri.Select(s => s.HayvanId).Distinct().Count());
        Assert.Equal(digerleri.Count, digerleri.Select(s => s.SahipId).Distinct().Count());

        Assert.Equal([("İç parazit uygulaması", 10), ("Karma aşı (kedi)", -5)],
            satirlar.Where(s => s.HastaAdi == "Mia").Select(s => (s.AsiAdi, s.KalanGun!.Value)).OrderByDescending(s => s.Item2));
        Assert.Equal(("Kuduz", 15), satirlar.Where(s => s.HastaAdi == "Duman").Select(s => (s.AsiAdi, s.KalanGun!.Value)).Single());

        using var db = _fabrika();
        Assert.All(db.AsiKayitlari.Include(a => a.Hayvan).ToList(),
            a => Assert.True(a.Hayvan.OlusturmaTarihi.Date <= a.UygulamaTarihi.Date, $"{a.Hayvan.Ad}: aşısı kayıttan önce"));
    }

    [Theory]
    [InlineData(19)]
    [InlineData(28)]
    public void Sunumdan_onceki_gunlerde_de_yeni_hasta_ve_asi_sayilari_dengelidir(int gun)
    {
        var bugun = new DateTime(2026, 12, gun);
        IkinciVeritabaniyla(bugun, fabrika =>
        {
            Assert.InRange(new IstatistikServisi(fabrika).Getir(IstatistikDonemi.BuAy, bugun).YeniHasta.Yuzde!.Value, -10, 30);
            var pano = new OzetServisi(fabrika).PanoyuGetir(bugun);
            Assert.Equal((5, 8), (pano.AsisiGecikmisSayisi, pano.AsisiYaklasanSayisi));
            FaturaSirasiniKontrolEt(fabrika, bugun);
            TarihleriKontrolEt(fabrika);
        });
    }

    /// <summary>Numaralar (Id) kesim tarihiyle artar; Faturalar ekranının listesi de aynı gün içinde dahil tam ters sıradadır.</summary>
    private static void FaturaSirasiniKontrolEt(Func<VetNovaDbContext> fabrika, DateTime bugun)
    {
        using var db = fabrika();
        var numarayaGore = db.Faturalar.OrderBy(f => f.Id).Select(f => new { f.Id, f.Tarih }).ToList();
        Assert.All(numarayaGore.Zip(numarayaGore.Skip(1)),
            c => Assert.True(c.First.Tarih <= c.Second.Tarih, $"{c.First.Id} ({c.First.Tarih}) / {c.Second.Id} ({c.Second.Tarih})"));

        var liste = new FaturaServisi(fabrika).Ara(bugun: bugun);
        Assert.Equal(numarayaGore.Select(f => f.Id).Reverse(), liste.Select(s => s.Id));
    }

    [Fact]
    public void Sunum_gununde_tarihler_tutarlidir() => TarihleriKontrolEt(_fabrika);

    [Fact]
    public void Ayin_ilk_gunlerinde_de_tarihler_tutarlidir()
        => IkinciVeritabaniyla(new DateTime(2027, 1, 4), TarihleriKontrolEt);

    [Fact]
    public void Ayni_gun_icin_veri_her_seferinde_aynidir()
        => IkinciVeritabaniyla(Bugun, ikinci => Assert.Equal(Imza(_fabrika), Imza(ikinci)));

    private static void IkinciVeritabaniyla(DateTime bugun, Action<Func<VetNovaDbContext>> islem)
    {
        var fabrika = SunumVeritabani.FabrikaOlustur("VetNovaSunumTestDb2");
        try
        {
            SunumVeritabani.Kur(fabrika, bugun);
            islem(fabrika);
        }
        finally
        {
            SunumVeritabani.Sil(fabrika);
        }
    }

    private static List<string> Imza(Func<VetNovaDbContext> fabrika)
    {
        using var db = fabrika();
        return db.Muayeneler
            .Select(m => new { m.Tarih, m.Hayvan.Ad, m.VeterinerId, m.Tani, m.Fatura!.Toplam, m.Fatura.Odenen, Kayit = m.Hayvan.OlusturmaTarihi })
            .ToList().Select(m => m.ToString()!).Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>Doğum ≤ kayıt ≤ ilk muayene; bir hekimin muayeneleri, bir hekimin ve bir hastanın randevuları çakışmaz.</summary>
    private static void TarihleriKontrolEt(Func<VetNovaDbContext> fabrika)
    {
        using var db = fabrika();
        foreach (var h in db.Hayvanlar.Include(h => h.Sahip).Include(h => h.Muayeneler).ToList())
        {
            Assert.True(h.DogumTarihi is null || h.DogumTarihi <= h.OlusturmaTarihi, $"{h.Ad}: doğum tarihi kayıttan sonra");
            Assert.True(h.Sahip.OlusturmaTarihi <= h.OlusturmaTarihi, $"{h.Ad}: sahibi daha sonra kaydedilmiş");
            Assert.All(h.Muayeneler, m => Assert.True(h.OlusturmaTarihi <= m.Tarih, $"{h.Ad}: muayenesi kayıttan önce"));
        }

        foreach (var hekim in db.Muayeneler.ToList().GroupBy(m => m.VeterinerId))
        {
            var saatler = hekim.Select(m => m.Tarih).Order().ToList();
            Assert.All(saatler.Zip(saatler.Skip(1)), c => Assert.True((c.Second - c.First).TotalMinutes >= 15, $"Muayeneler: {c.First} / {c.Second}"));
        }
        var gecerliRandevular = db.Randevular.Where(r => r.Durum != RandevuDurumu.Iptal).ToList();
        var gruplar = gecerliRandevular.GroupBy(r => r.VeterinerId).Concat(gecerliRandevular.GroupBy(r => r.HayvanId));
        foreach (var grup in gruplar)
        {
            var sirali = grup.OrderBy(r => r.Tarih).ToList();
            Assert.All(sirali.Zip(sirali.Skip(1)), c => Assert.True(c.First.BitisZamani <= c.Second.Tarih, $"Randevular: {c.First.Tarih} / {c.Second.Tarih}"));
        }
    }
}
