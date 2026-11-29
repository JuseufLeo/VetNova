using Microsoft.EntityFrameworkCore;
using VetNova.Data.OrnekVeri;

namespace VetNova.Data;

/// <summary>
/// Uygulama açılırken bir kez çağrılır: veritabanı yoksa oluşturur, eksik migration varsa uygular,
/// veritabanı boşsa örnek veriyi ekler. (3. aşamada Business katmanı üzerinden arayüze bağlanacak.)
/// </summary>
public static class VeritabaniHazirlayici
{
    /// <summary>Örnek veri bu çağrıda eklendiyse true döner.</summary>
    public static bool Hazirla()
    {
        using var db = VeritabaniBaglantisi.YeniContext();
        db.Database.Migrate();
        return OrnekVeriYukleyici.Yukle(db);
    }
}
