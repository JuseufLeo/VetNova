using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Data.OrnekVeri;

namespace VetNova.Data;

/// <summary>
/// Veritabanını hazırlar: uygulama açılışında eksikleri tamamlar; demo öncesinde istenirse sıfırdan kurar.
/// Veritabanı bağlantı dizesindeki dosya yoluyla (AttachDbFilename) tanımlanır; LocalDB onu gerekirse dosyasından ekler.
/// </summary>
public static class VeritabaniHazirlayici
{
    private const int EnFazlaDeneme = 3;

    /// <summary>
    /// Uygulama açılırken çağrılır: veritabanı yoksa oluşturur, eksik migration varsa uygular,
    /// veritabanı boşsa örnek veriyi ekler. Örnek veri bu çağrıda eklendiyse true döner.
    /// LocalDB bilgisayar açıldıktan sonra geç hazır olabildiği için geçici hatada birkaç saniye sonra tekrar denenir.
    /// </summary>
    public static bool Hazirla()
    {
        for (int deneme = 1; ; deneme++)
        {
            try
            {
                using var db = VeritabaniBaglantisi.YeniContext();
                db.Database.Migrate();
                OtomatikKapanmayiKapat(db);
                return OrnekVeriYukleyici.Yukle(db);
            }
            catch (SqlException) when (deneme < EnFazlaDeneme)
            {
                Thread.Sleep(TimeSpan.FromSeconds(2 * deneme));
            }
        }
    }

    /// <summary>
    /// DİKKAT: Tüm verileri siler. Veritabanını aynı dosya yolu ve aynı adla sıfırdan kurar ve örnek veriyi
    /// bugünün tarihine göre yeniden yükler (bugünün randevuları, yaklaşan aşılar, Duman'ın topallama senaryosu).
    /// Demo gününden önce kullanılır.
    /// </summary>
    /// <param name="contextFabrikasi">Testler kendi veritabanını verir; verilmezse uygulamanın veritabanı kullanılır.</param>
    public static void DemoVerisiniYenile(Func<VetNovaDbContext>? contextFabrikasi = null)
    {
        using var db = (contextFabrikasi ?? VeritabaniBaglantisi.YeniContext)();
        db.Database.EnsureDeleted(); // Veritabanını ve dosyalarını siler
        db.Database.Migrate();       // Bağlantıdaki aynı dosya yolunda, aynı adla yeniden oluşturur
        OtomatikKapanmayiKapat(db);
        OrnekVeriYukleyici.Yukle(db);
    }

    /// <summary>
    /// SQL Server Express/LocalDB yeni veritabanlarında AUTO_CLOSE'u açık oluşturur: son bağlantı kapanınca
    /// veritabanı kapanır ve bir sonraki açılışta geç hazır olur. Masaüstü uygulamada buna gerek yok; kapatılır.
    /// </summary>
    private static void OtomatikKapanmayiKapat(VetNovaDbContext db)
        => db.Database.ExecuteSqlRaw("IF DATABASEPROPERTYEX(DB_NAME(), 'IsAutoClose') = 1 ALTER DATABASE CURRENT SET AUTO_CLOSE OFF;");
}
