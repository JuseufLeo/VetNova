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

    /// <summary>
    /// DİKKAT: Tüm verileri siler. Demo verisini bugünün tarihine göre sıfırdan oluşturur.
    /// Arayüz bunu yalnızca kullanıcı onay verdikten sonra çağırır (DemoYenile.bat / --demo-yenile).
    /// </summary>
    public static void DemoVerisiniYenile()
    {
        try
        {
            VeritabaniHazirlayici.DemoVerisiniYenile();
            new GunOzetiOnbellegi().Temizle(); // Eski verinin özeti geçersiz
        }
        catch (Exception hata)
        {
            throw HataCevirici.Cevir(hata);
        }
    }

    /// <summary>
    /// Yerel yapay zeka modelini arka planda belleğe yükler ("ısıtma"); uygulama bunu beklemeden açılır.
    /// Böylece hekimin ilk "notu düzenle" isteği de birkaç saniyede cevaplanır.
    /// Ayar eksikse veya Ollama kapalıysa sessizce geçer; hata, yapay zeka gerçekten kullanılınca gösterilir.
    /// </summary>
    public static void YapayZekayiArkaPlandaIsit()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await YapayZekaFabrikasi.Olustur().HazirlaAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // İsteğe bağlı hızlandırma; başarısız olması uygulamayı etkilememeli.
            }
        });
    }
}
