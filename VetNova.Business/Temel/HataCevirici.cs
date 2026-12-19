using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Teknik hataları (SQL, EF Core...) kullanıcının anlayacağı Türkçe mesajlı istisnalara çevirir.
/// Böylece arayüzde hiçbir zaman İngilizce, teknik bir hata metni görünmez.
/// </summary>
internal static class HataCevirici
{
    // SQL Server hata numaraları
    private const int IliskiliKayitVar = 547;      // Yabancı anahtar (FK) kuralı
    private const int TekrarEdenKayit1 = 2601;     // Benzersiz indeks
    private const int TekrarEdenKayit2 = 2627;     // Benzersiz kısıt

    public static Exception Cevir(Exception hata)
    {
        if (hata is GecersizVeriException or IslemHatasiException)
            return hata;

        if (hata is DbUpdateConcurrencyException)
            return new IslemHatasiException("Kayıt bu sırada değiştirilmiş ya da silinmiş. Listeyi yenileyip tekrar deneyin.", hata);

        var sql = IcHatayiBul<SqlException>(hata);
        if (sql is not null)
        {
            return sql.Number switch
            {
                IliskiliKayitVar => new GecersizVeriException("Bu kayıt başka kayıtlarla ilişkili olduğu için işlem yapılamadı."),
                TekrarEdenKayit1 or TekrarEdenKayit2 => new GecersizVeriException("Aynı bilgilerle kayıtlı başka bir kayıt zaten var."),
                _ => new IslemHatasiException(
                    "Veritabanına bağlanılamadı ya da veritabanı işlemi tamamlanamadı. " +
                    "SQL Server LocalDB'nin kurulu ve çalışır durumda olduğundan emin olun.", hata),
            };
        }

        if (hata is InvalidOperationException && hata.Message.Contains(VeritabaniBaglantisi.AyarDosyasiAdi))
            return new IslemHatasiException(hata.Message, hata);

        // Teknik (çoğu zaman İngilizce) ayrıntı gösterilmez; iç hata olarak saklanır ve hata günlüğüne yazılır.
        return new IslemHatasiException("Beklenmeyen bir hata oluştu, işlem tamamlanamadı. Bilgileri kontrol edip tekrar deneyin.", hata);
    }

    /// <summary>Hatanın kendisine ve iç hatalarına bakarak istenen türdeki hatayı bulur.</summary>
    private static THata? IcHatayiBul<THata>(Exception? hata) where THata : Exception
    {
        for (; hata is not null; hata = hata.InnerException)
        {
            if (hata is THata bulunan)
                return bulunan;
        }
        return null;
    }
}
