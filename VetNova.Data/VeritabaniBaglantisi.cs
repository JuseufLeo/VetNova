using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace VetNova.Data;

/// <summary>
/// Yerel ayar dosyasını (appsettings.Local.json) okur ve yeni DbContext üretir.
/// Bağlantı dizesi ve API anahtarları koda yazılmaz; böylece GitHub'a gizli bilgi gitmez.
/// </summary>
public static class VeritabaniBaglantisi
{
    public const string AyarDosyasiAdi = "appsettings.Local.json";
    private const string BaglantiAdi = "VetNovaDb";

    private static IConfiguration? _ayarlar;

    /// <summary>
    /// Yerel ayar dosyasının tamamı. Veritabanı bağlantısı ve yapay zeka ayarları (sağlayıcı, model, anahtar) buradan okunur.
    /// Dosya bir kez okunur, sonra hafızada tutulur.
    /// </summary>
    public static IConfiguration YerelAyarlar()
    {
        if (_ayarlar is not null)
            return _ayarlar;

        var dosya = AyarDosyasiniBul()
            ?? throw new InvalidOperationException(
                $"{AyarDosyasiAdi} bulunamadı. VetNova.UI klasöründeki appsettings.example.json dosyasını " +
                $"aynı klasöre {AyarDosyasiAdi} adıyla kopyalayın.");

        return _ayarlar = new ConfigurationBuilder().AddJsonFile(dosya, optional: false).Build();
    }

    public static string BaglantiDizesi()
    {
        var dizi = YerelAyarlar().GetConnectionString(BaglantiAdi);
        if (string.IsNullOrWhiteSpace(dizi))
            throw new InvalidOperationException($"{AyarDosyasiAdi} içinde \"ConnectionStrings:{BaglantiAdi}\" ayarı yok.");
        return DosyaYolunuCoz(dizi);
    }

    /// <summary>
    /// Bağlantı dizesindeki veritabanı dosya yolunu (AttachDbFilename) gerçek yola çevirir.
    /// SQL Server "%USERPROFILE%" gibi ortam değişkenlerini kendisi çözmez; bu yüzden yol burada,
    /// kodda açılır (ör. C:\Users\KullaniciAdi\VetNovaDb.mdf) ve klasör yoksa oluşturulur.
    /// </summary>
    /// <remarks>
    /// Neden dosya yolu: LocalDB'nin "hangi veritabanları var" listesi kullanıcı ortamına göre farklı olabilir
    /// (ör. Claude gibi paketlenmiş uygulamalardan çalışan programlar ayrı bir liste görür). Veritabanı
    /// dosyasıyla tanımlanınca, listede olmasa bile LocalDB onu dosyasından otomatik olarak ekler.
    /// </remarks>
    public static string DosyaYolunuCoz(string baglantiDizesi)
    {
        var baglanti = new SqlConnectionStringBuilder(baglantiDizesi);
        if (string.IsNullOrWhiteSpace(baglanti.AttachDBFilename))
            return baglanti.ConnectionString;

        var yol = Path.GetFullPath(Environment.ExpandEnvironmentVariables(baglanti.AttachDBFilename));
        if (yol.Contains('%'))
            throw new InvalidOperationException(
                $"{AyarDosyasiAdi} içindeki veritabanı dosya yolu çözülemedi: {baglanti.AttachDBFilename}");

        Directory.CreateDirectory(Path.GetDirectoryName(yol)!);
        baglanti.AttachDBFilename = yol;
        return baglanti.ConnectionString;
    }

    /// <summary>Her işlem için yeni ve kısa ömürlü bir DbContext oluşturur.</summary>
    public static VetNovaDbContext YeniContext()
    {
        var secenekler = new DbContextOptionsBuilder<VetNovaDbContext>()
            .UseSqlServer(BaglantiDizesi())
            .Options;
        return new VetNovaDbContext(secenekler);
    }

    /// <summary>
    /// Ayar dosyasını arar: önce programın çalıştığı klasörde, sonra yukarı klasörlerde
    /// (geliştirme sırasında migration komutları VetNova.Data klasöründen çalışır, dosya ise VetNova.UI içindedir).
    /// </summary>
    private static string? AyarDosyasiniBul()
    {
        foreach (var baslangic in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var klasor = new DirectoryInfo(baslangic); klasor is not null; klasor = klasor.Parent)
            {
                var dogrudan = Path.Combine(klasor.FullName, AyarDosyasiAdi);
                if (File.Exists(dogrudan))
                    return dogrudan;

                var uiIcinde = Path.Combine(klasor.FullName, "VetNova.UI", AyarDosyasiAdi);
                if (File.Exists(uiIcinde))
                    return uiIcinde;
            }
        }
        return null;
    }
}
