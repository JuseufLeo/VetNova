using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace VetNova.Data;

/// <summary>
/// Veritabanı bağlantı dizesini appsettings.Local.json dosyasından okur ve yeni DbContext üretir.
/// Bağlantı dizesi koda yazılmaz; böylece GitHub'a gizli bilgi gitmez.
/// </summary>
public static class VeritabaniBaglantisi
{
    public const string AyarDosyasiAdi = "appsettings.Local.json";
    private const string BaglantiAdi = "VetNovaDb";

    private static string? _baglantiDizesi;

    /// <summary>Bağlantı dizesini bir kez okur, sonra hafızada tutar.</summary>
    public static string BaglantiDizesi()
    {
        if (_baglantiDizesi is not null)
            return _baglantiDizesi;

        var dosya = AyarDosyasiniBul()
            ?? throw new InvalidOperationException(
                $"{AyarDosyasiAdi} bulunamadı. VetNova.UI klasöründeki appsettings.example.json dosyasını " +
                $"aynı klasöre {AyarDosyasiAdi} adıyla kopyalayın.");

        var ayarlar = new ConfigurationBuilder().AddJsonFile(dosya, optional: false).Build();
        var dizi = ayarlar.GetConnectionString(BaglantiAdi);
        if (string.IsNullOrWhiteSpace(dizi))
            throw new InvalidOperationException($"{AyarDosyasiAdi} içinde \"ConnectionStrings:{BaglantiAdi}\" ayarı yok.");

        return _baglantiDizesi = dizi;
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
