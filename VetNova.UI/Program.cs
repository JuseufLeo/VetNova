using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

static class Program
{
    /// <summary>Uygulamanın giriş noktası.</summary>
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Yakalanmamış bir hata olursa program kapanmasın; kullanıcıya anlaşılır bir mesaj gösterilsin.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HataGoster(e.Exception);

        try
        {
            // Veritabanı yoksa oluşturulur, boşsa örnek veri eklenir (Business katmanı üzerinden).
            UygulamaBaslatici.Baslat();
        }
        catch (Exception hata)
        {
            HataGoster(hata);
            return; // Veritabanı olmadan uygulama çalışamaz.
        }

        // Yapay zeka modeli arka planda belleğe yüklenir; pencere bunu beklemeden açılır.
        UygulamaBaslatici.YapayZekayiArkaPlandaIsit();

        Application.Run(new Form1());
    }

    /// <summary>
    /// Kullanıcı hatası sarı uyarı, sistem hatası kırmızı hata olarak gösterilir.
    /// Servisler hataları zaten Türkçe mesajlara çevirir; beklenmeyen diğer hatalar da burada yakalanır.
    /// </summary>
    internal static void HataGoster(Exception hata)
    {
        switch (hata)
        {
            case GecersizVeriException:
                MessageBox.Show(hata.Message, "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                break;
            case IslemHatasiException:
                MessageBox.Show(hata.Message, "VetNova - Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                break;
            default:
                MessageBox.Show($"Beklenmeyen bir hata oluştu.\n\nAyrıntı: {hata.Message}", "VetNova - Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                break;
        }
    }
}
