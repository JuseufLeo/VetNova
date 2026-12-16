using Microsoft.EntityFrameworkCore;
using VetNova.Data.OrnekVeri;

namespace VetNova.Data;

/// <summary>
/// Veritabanını hazırlar: uygulama açılışında eksikleri tamamlar; demo öncesinde istenirse sıfırdan kurar.
/// </summary>
public static class VeritabaniHazirlayici
{
    /// <summary>
    /// Uygulama açılırken çağrılır: veritabanı yoksa oluşturur, eksik migration varsa uygular,
    /// veritabanı boşsa örnek veriyi ekler. Örnek veri bu çağrıda eklendiyse true döner.
    /// </summary>
    public static bool Hazirla()
    {
        using var db = VeritabaniBaglantisi.YeniContext();
        db.Database.Migrate();
        return OrnekVeriYukleyici.Yukle(db);
    }

    /// <summary>
    /// DİKKAT: Tüm verileri siler. Veritabanını sıfırdan kurar ve örnek veriyi bugünün tarihine göre yeniden yükler
    /// (bugünün randevuları, yaklaşan aşılar, Duman'ın topallama senaryosu). Demo gününden önce kullanılır.
    /// </summary>
    /// <param name="contextFabrikasi">Testler kendi veritabanını verir; verilmezse uygulamanın veritabanı kullanılır.</param>
    public static void DemoVerisiniYenile(Func<VetNovaDbContext>? contextFabrikasi = null)
    {
        using var db = (contextFabrikasi ?? VeritabaniBaglantisi.YeniContext)();
        db.Database.EnsureDeleted();
        db.Database.Migrate();
        OrnekVeriYukleyici.Yukle(db);
    }
}
