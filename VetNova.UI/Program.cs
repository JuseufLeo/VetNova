using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

static class Program
{
    /// <summary>Demo verisini bugüne göre yenileme komutu (DemoYenile.bat bunu kullanır).</summary>
    private const string DemoYenileKomutu = "--demo-yenile";

    /// <summary>Uygulamanın giriş noktası.</summary>
    [STAThread]
    static void Main(string[] args)
    {
        Olcum.Baslat();
        ApplicationConfiguration.Initialize();

        // DevExpress görünümü: WXI teması, vurgu rengi tasarımdaki mor.
        DevExpress.LookAndFeel.UserLookAndFeel.Default.SetSkinStyle(DevExpress.LookAndFeel.SkinStyle.WXI);
        DevExpress.XtraEditors.WindowsFormsSettings.SetAccentColor(Tema.Mor);

        // Başlık çubuğunu DevExpress teması yerine Windows çizsin; böylece tasarımdaki koyu laciverte boyanabilir
        // (bkz. PencereBasligi). Tema, pencerenin içini çizmeye devam eder.
        DevExpress.XtraEditors.WindowsFormsSettings.DisableFormSkins();

        // Yakalanmamış bir hata olursa program kapanmasın; kullanıcıya anlaşılır bir mesaj gösterilsin.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HataGoster(e.Exception);

        if (args.Contains(DemoYenileKomutu, StringComparer.OrdinalIgnoreCase))
            DemoVerisiniYenile();

        try
        {
            // Veritabanı yoksa oluşturulur, boşsa örnek veri eklenir (Business katmanı üzerinden).
            var dbBaslangic = Olcum.Simdi;
            UygulamaBaslatici.Baslat();
            Olcum.Kaydet("db", Olcum.Simdi - dbBaslangic);
        }
        catch (Exception hata)
        {
            HataGoster(hata);
            return; // Veritabanı olmadan uygulama çalışamaz.
        }

        // Yapay zeka modeli arka planda belleğe yüklenir; pencere bunu beklemeden açılır.
        UygulamaBaslatici.YapayZekayiArkaPlandaIsit();

        var pencere = new AnaPencere();
        Olcum.Isaretle("pencereolustu");
        Application.Run(pencere);
    }

    /// <summary>
    /// Onay alındıktan sonra tüm verileri silip demo verisini bugüne göre yeniden oluşturur.
    /// "Hayır" denirse hiçbir şey değişmez; her iki durumda da uygulama normal açılır.
    /// </summary>
    private static void DemoVerisiniYenile()
    {
        var cevap = MessageBox.Show(
            "Demo verisi bugünün tarihine göre yeniden oluşturulacak.\n\n" +
            "DİKKAT: Veritabanındaki TÜM kayıtlar (sizin eklediğiniz hastalar, muayeneler, faturalar dahil) silinecek " +
            "ve geri alınamaz.\n\nDevam edilsin mi?",
            "VetNova - Demo verisini yenile", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (cevap != DialogResult.Yes)
            return;

        try
        {
            Cursor.Current = Cursors.WaitCursor;
            UygulamaBaslatici.DemoVerisiniYenile();
            Cursor.Current = Cursors.Default;
            MessageBox.Show($"Demo verisi {DateTime.Today:dd.MM.yyyy} tarihine göre yenilendi.", "VetNova",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception hata)
        {
            Cursor.Current = Cursors.Default;
            HataGoster(hata);
        }
    }

    /// <summary>
    /// Kullanıcı hatası sarı uyarı, sistem hatası kırmızı hata olarak gösterilir.
    /// Servisler hataları zaten Türkçe mesajlara çevirir; beklenmeyen diğer hatalar da burada yakalanır.
    /// </summary>
    internal static void HataGoster(Exception hata)
    {
        HataGunlugu.Yaz(hata);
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
