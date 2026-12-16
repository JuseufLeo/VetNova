using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Data.OrnekVeri;

namespace VetNova.Data;

/// <summary>
/// Veritabanını hazırlar: uygulama açılışında eksikleri tamamlar; demo öncesinde istenirse sıfırdan kurar.
/// </summary>
public static class VeritabaniHazirlayici
{
    private const int EnFazlaDeneme = 3;
    private const int CevrimiciBeklemeSaniye = 15;

    /// <summary>
    /// Uygulama açılırken çağrılır: veritabanı yoksa oluşturur, eksik migration varsa uygular,
    /// veritabanı boşsa örnek veriyi ekler. Örnek veri bu çağrıda eklendiyse true döner.
    /// </summary>
    /// <remarks>
    /// LocalDB, bilgisayar açıldıktan sonra ya da veritabanı bir süre kullanılmayınca geç hazır olabilir.
    /// O anda EF Core veritabanını "yok" sanıp yeniden oluşturmaya çalışırsa "dosya zaten var" hatası alınır.
    /// Bunu önlemek için önce veritabanının çevrimiçi olması beklenir, geçici hatada birkaç saniye sonra tekrar denenir.
    /// </remarks>
    public static bool Hazirla()
    {
        for (int deneme = 1; ; deneme++)
        {
            try
            {
                using var db = VeritabaniBaglantisi.YeniContext();
                CevrimiciOlanaKadarBekle(db);
                db.Database.Migrate();
                OtomatikKapanmayiKapat(db);
                return OrnekVeriYukleyici.Yukle(db);
            }
            catch (SqlException) when (deneme < EnFazlaDeneme)
            {
                Thread.Sleep(TimeSpan.FromSeconds(2 * deneme)); // Geçici hata: LocalDB'ye biraz zaman tanınır.
            }
        }
    }

    /// <summary>
    /// DİKKAT: Tüm verileri siler. Veritabanını sıfırdan kurar ve örnek veriyi bugünün tarihine göre yeniden yükler
    /// (bugünün randevuları, yaklaşan aşılar, Duman'ın topallama senaryosu). Demo gününden önce kullanılır.
    /// </summary>
    /// <param name="contextFabrikasi">Testler kendi veritabanını verir; verilmezse uygulamanın veritabanı kullanılır.</param>
    public static void DemoVerisiniYenile(Func<VetNovaDbContext>? contextFabrikasi = null)
    {
        using var db = (contextFabrikasi ?? VeritabaniBaglantisi.YeniContext)();
        CevrimiciOlanaKadarBekle(db);
        db.Database.EnsureDeleted();
        db.Database.Migrate();
        OtomatikKapanmayiKapat(db);
        OrnekVeriYukleyici.Yukle(db);
    }

    /// <summary>
    /// Veritabanı SQL Server'da kayıtlıysa çevrimiçi (ONLINE) olana kadar bekler.
    /// Kayıtlı değilse hemen döner; Migrate onu oluşturur.
    /// </summary>
    private static void CevrimiciOlanaKadarBekle(VetNovaDbContext db)
    {
        var baglanti = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        var veritabaniAdi = baglanti.InitialCatalog;
        baglanti.InitialCatalog = "master";

        var sinir = DateTime.Now.AddSeconds(CevrimiciBeklemeSaniye);
        while (true)
        {
            using (var master = new SqlConnection(baglanti.ConnectionString))
            {
                master.Open();
                using var komut = new SqlCommand("SELECT state_desc FROM sys.databases WHERE name = @ad", master);
                komut.Parameters.AddWithValue("@ad", veritabaniAdi);
                var durum = komut.ExecuteScalar() as string;
                if (durum is null || durum == "ONLINE")
                    return;
            }

            if (DateTime.Now > sinir)
                return; // Beklemeye devam etmek yerine Migrate denensin; hata olursa anlaşılır mesajla gösterilir.
            Thread.Sleep(500);
        }
    }

    /// <summary>
    /// SQL Server Express/LocalDB yeni veritabanlarında AUTO_CLOSE'u açık oluşturur: son bağlantı kapanınca
    /// veritabanı kapanır ve bir sonraki açılışta geç hazır olur. Masaüstü uygulamada buna gerek yok; kapatılır.
    /// </summary>
    private static void OtomatikKapanmayiKapat(VetNovaDbContext db)
        => db.Database.ExecuteSqlRaw("IF DATABASEPROPERTYEX(DB_NAME(), 'IsAutoClose') = 1 ALTER DATABASE CURRENT SET AUTO_CLOSE OFF;");
}
