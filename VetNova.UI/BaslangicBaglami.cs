using VetNova.Business;

namespace VetNova.UI;

/// <summary>
/// Programın açılış sırasını yönetir (WinForms ApplicationContext):
/// 1) Karşılama ekranı hemen görünür.
/// 2) Veritabanı hazırlığı arka planda (Task.Run) başlar; aynı anda arayüzde ana pencere ve ana ekran kurulur.
///    İkisi birbirini beklemediği için toplam süre kısalır.
/// 3) İkisi de bitince ana pencere açılır, karşılama ekranı kapanır.
/// Ana pencere kapanınca program biter.
/// </summary>
internal sealed class BaslangicBaglami : ApplicationContext
{
    private readonly KarsilamaEkrani _karsilama = new();

    public BaslangicBaglami()
    {
        _karsilama.Shown += async (_, _) => await AcAsync();
        _karsilama.Show();
    }

    private async Task AcAsync()
    {
        _karsilama.Refresh(); // Karşılama ekranı çizilsin, sonra ağır işler başlasın
        Olcum.Isaretle("karsilama");

        // Veritabanı arka planda hazırlanır (bağlantı, migration, örnek veri). Arayüze dokunmaz.
        var dbBaslangic = Olcum.Simdi;
        var veritabani = Task.Run(() =>
        {
            UygulamaBaslatici.Baslat();
            Olcum.Kaydet("db", Olcum.Simdi - dbBaslangic);
        });

        AnaPencere? pencere = null;
        try
        {
            // DevExpress kontrolleri yalnızca arayüz iş parçacığında oluşturulur. Veritabanı beklenirken
            // ana pencere ve ana ekran kurulur (verisi veritabanı hazır olunca okunur).
            Program.TemayiAyarla();
            pencere = new AnaPencere();
            Olcum.Isaretle("pencereolustu");
            pencere.AnaEkraniKur();
            Olcum.Isaretle("anaekrankuruldu");
            if (!veritabani.IsCompleted)
                _karsilama.DurumYaz("Veritabanı hazırlanıyor…");
            await veritabani;
        }
        catch (Exception hata)
        {
            // Veritabanı olmadan uygulama çalışamaz: anlaşılır mesaj gösterilir ve program kapanır.
            pencere?.Dispose();
            _karsilama.Close();
            Program.HataGoster(hata);
            ExitThread();
            return;
        }

        _karsilama.DurumYaz("Ana ekran açılıyor…");
        MainForm = pencere; // Bu pencere kapanınca program biter
        pencere.Shown += (_, _) =>
        {
            _karsilama.Close();
            _karsilama.Dispose();
            // Yapay zeka modeli ana pencere göründükten sonra arka planda belleğe yüklenir;
            // açılışta disk ve işlemciyi veritabanı ve arayüzle paylaşmasın.
            UygulamaBaslatici.YapayZekayiArkaPlandaIsit();
        };
        pencere.Show();
    }
}
