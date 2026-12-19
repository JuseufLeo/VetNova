using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// Demo verisini yenileme aracı ve dosya yoluyla bağlanma (AttachDbFilename).
/// Kendi geçici veritabanı dosyasında çalışır (VetNovaYenilemeTestDb.mdf); uygulamanın veritabanına dokunmaz
/// ve sonunda geçici dosyayı siler.
/// </summary>
public class DemoVerisiYenilemeTestleri
{
    private const string GeciciVeritabani = "VetNovaYenilemeTestDb";

    [Fact]
    public void Ortam_degiskenli_dosya_yolu_kodda_gercek_yola_cevrilir()
    {
        var cozulmus = VeritabaniBaglantisi.DosyaYolunuCoz(
            @"Server=(localdb)\MSSQLLocalDB;AttachDbFilename=%USERPROFILE%\VetNovaDb.mdf;Database=VetNovaDb");

        var yol = new SqlConnectionStringBuilder(cozulmus).AttachDBFilename;
        Assert.DoesNotContain("%", yol);
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "VetNovaDb.mdf"), yol);
    }

    [Fact]
    public void Demo_verisi_ayni_dosya_ve_adla_bugune_gore_yeniden_olusturulur()
    {
        var dosya = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), $"{GeciciVeritabani}.mdf");
        var baglanti = new SqlConnectionStringBuilder(VeritabaniBaglantisi.BaglantiDizesi())
        {
            InitialCatalog = GeciciVeritabani,
            AttachDBFilename = dosya,
        };
        Assert.Equal(GeciciVeritabani, baglanti.InitialCatalog); // Güvenlik: asıl veritabanı asla silinmesin.
        var secenekler = new DbContextOptionsBuilder<VetNovaDbContext>().UseSqlServer(baglanti.ConnectionString).Options;
        VetNovaDbContext Fabrika() => new(secenekler);

        try
        {
            VeritabaniHazirlayici.DemoVerisiniYenile(Fabrika);

            // Eskimiş demo veritabanı taklidi: randevular 5 gün geride kalmış, kullanıcı da bir kayıt eklemiş.
            using (var db = Fabrika())
            {
                db.Database.ExecuteSqlRaw("UPDATE Randevular SET Tarih = DATEADD(day, -5, Tarih)");
                db.Sahipler.Add(new Sahip { AdSoyad = "Silinmesi Gereken Kayıt", Telefon = "0555 111 11 11" });
                db.SaveChanges();
            }

            VeritabaniHazirlayici.DemoVerisiniYenile(Fabrika);

            using var sonra = Fabrika();
            var bugun = DateTime.Today;
            Assert.False(sonra.Sahipler.Any(s => s.AdSoyad == "Silinmesi Gereken Kayıt"));
            Assert.True(sonra.Sahipler.Count() > 21); // Elle yazılmış 21 sahip + geçmiş ayların sahipleri
            Assert.True(sonra.Randevular.Any(r => r.Hayvan.Ad == "Duman" && r.Durum == RandevuDurumu.Geldi
                                               && r.Tarih >= bugun && r.Tarih < bugun.AddDays(1)));
            Assert.True(sonra.Asilar.Single(a => a.Ad == "İç parazit uygulaması").ParazitUygulamasi);
            Assert.Equal(0, IdentityCacheTestleri.IdentityCacheDegeri(sonra)); // Yeniden kurulunca da numaralar atlamasın.

            // Yeniden kurulan veritabanı aynı adla ve aynı dosya yolunda.
            var (ad, fizikselYol) = sonra.Database
                .SqlQueryRaw<VeritabaniDosyasi>("SELECT DB_NAME() AS Ad, physical_name AS Yol FROM sys.database_files WHERE type = 0")
                .AsEnumerable().Select(d => (d.Ad, d.Yol)).Single();
            Assert.Equal(GeciciVeritabani, ad);
            Assert.Equal(dosya, fizikselYol, ignoreCase: true);
        }
        finally
        {
            using var db = Fabrika();
            db.Database.EnsureDeleted();
        }

        Assert.False(File.Exists(dosya)); // Silinince dosyası da gider.
    }

    private record VeritabaniDosyasi(string Ad, string Yol);
}
