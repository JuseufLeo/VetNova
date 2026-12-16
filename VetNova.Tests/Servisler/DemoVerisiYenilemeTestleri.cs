using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// Demo verisini yenileme aracı. Kendi geçici veritabanında çalışır (VetNovaYenilemeTestDb);
/// asıl demo veritabanına ve diğer testlerin veritabanına dokunmaz, sonunda geçici veritabanını siler.
/// </summary>
public class DemoVerisiYenilemeTestleri
{
    private const string GeciciVeritabani = "VetNovaYenilemeTestDb";

    [Fact]
    public void Demo_verisi_silinip_bugune_gore_yeniden_olusturulur()
    {
        var baglanti = new SqlConnectionStringBuilder(VeritabaniBaglantisi.BaglantiDizesi()) { InitialCatalog = GeciciVeritabani };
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
            Assert.Equal(5, sonra.Sahipler.Count());
            Assert.True(sonra.Randevular.Any(r => r.Hayvan.Ad == "Duman" && r.Durum == RandevuDurumu.Geldi
                                               && r.Tarih >= bugun && r.Tarih < bugun.AddDays(1)));
            Assert.True(sonra.Asilar.Single(a => a.Ad == "İç parazit uygulaması").ParazitUygulamasi);
        }
        finally
        {
            using var db = Fabrika();
            db.Database.EnsureDeleted();
        }
    }
}
