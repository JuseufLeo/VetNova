using VetNova.Data;

namespace VetNova.Business;

/// <summary>
/// Uygulama açılırken arayüzün çağırdığı tek nokta. Arayüz veritabanını doğrudan tanımaz;
/// hazırlık işini (veritabanını oluşturma, örnek veri) Business üzerinden yaptırır.
/// </summary>
public static class UygulamaBaslatici
{
    /// <summary>
    /// Veritabanını hazırlar. Sorun olursa anlaşılır Türkçe mesajlı bir istisna fırlatır
    /// (ör. ayar dosyası yok, LocalDB çalışmıyor).
    /// </summary>
    public static void Baslat()
    {
        try
        {
            VeritabaniHazirlayici.Hazirla();
        }
        catch (Exception hata)
        {
            throw HataCevirici.Cevir(hata);
        }
    }
}
