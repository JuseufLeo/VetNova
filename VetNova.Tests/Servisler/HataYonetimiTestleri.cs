using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Business;
using VetNova.Data;

namespace VetNova.Tests;

/// <summary>Teknik hataların kullanıcıya anlaşılır Türkçe mesaj olarak ulaştığını kontrol eder.</summary>
public class HataYonetimiTestleri
{
    [Fact]
    public void Veritabanina_ulasilamazsa_anlasilir_turkce_mesaj_verilir()
    {
        // Var olmayan bir LocalDB sunucusuna bağlanmaya çalışan servis.
        var baglanti = new SqlConnectionStringBuilder(VeritabaniBaglantisi.BaglantiDizesi())
        {
            DataSource = @"(localdb)\VetNovaOlmayanSunucu",
            ConnectTimeout = 3,
        };
        var secenekler = new DbContextOptionsBuilder<VetNovaDbContext>().UseSqlServer(baglanti.ConnectionString).Options;
        var servis = new SahipServisi(() => new VetNovaDbContext(secenekler));

        var hata = Assert.Throws<IslemHatasiException>(() => servis.Listele());

        Assert.Contains("Veritabanına bağlanılamadı", hata.Message);
        Assert.NotNull(hata.InnerException); // Teknik ayrıntı kaybolmaz, sadece kullanıcıya gösterilmez.
    }
}
