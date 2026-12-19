using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using VetNova.Entities;

namespace VetNova.Data;

/// <summary>
/// Kaydetmeden hemen önce değerlerin veritabanı sütununa sığıp sığmadığını kontrol eder (çok uzun yazı, çok büyük sayı).
/// Sınırlar ayrıca yazılmaz; tablo ayarlarındaki (Yapilandirmalar klasörü) HasMaxLength ve HasPrecision değerleri okunur.
/// Neden: kontrol olmazsa SQL Server kaydı reddeder ve kullanıcı yanıltıcı bir "Veritabanına bağlanılamadı" mesajı görür.
/// </summary>
internal static class KayitSinirlari
{
    /// <summary>Property adı → kullanıcının formda gördüğü alan adı (hata doğru kutunun yanında çıksın diye aynı yazılır).</summary>
    private static readonly Dictionary<string, string> AlanAdlari = new()
    {
        [nameof(Kisi.AdSoyad)] = "Ad soyad",
        [nameof(Kisi.Eposta)] = "E-posta",
        [nameof(Hayvan.Irk)] = "Irkı",
        [nameof(Hayvan.MikrocipNo)] = "Mikroçip",
        [nameof(Hayvan.Alerjiler)] = "Bilinen alerjiler",
        [nameof(Veteriner.Uzmanlik)] = "Uzmanlık",
        [nameof(Muayene.Sikayet)] = "Şikayet",
        [nameof(Muayene.Ates)] = "Ateş",
        [nameof(Muayene.Tani)] = "Tanı",
        [nameof(Muayene.Sonuc)] = "Sonuç",
        [nameof(Hizmet.BirimFiyat)] = "Birim fiyat",
        [nameof(Fatura.Odenen)] = "Ödenen",
    };

    public static void Kontrol(ChangeTracker takip)
    {
        foreach (var kayit in takip.Entries().Where(k => k.State is EntityState.Added or EntityState.Modified))
        {
            foreach (var alan in kayit.Properties.Where(a => kayit.State == EntityState.Added || a.IsModified))
            {
                if (alan.CurrentValue is string metin && alan.Metadata.GetMaxLength() is { } enFazla && metin.Length > enFazla)
                {
                    var ad = AlanAdi(kayit.Entity, alan.Metadata.Name);
                    throw new GecersizVeriException(ad, $"{ad} en fazla {enFazla} karakter olabilir (yazılan: {metin.Length}).");
                }

                if (alan.CurrentValue is decimal sayi && alan.Metadata.GetPrecision() is { } basamak
                    && !Sigar(sayi, basamak, alan.Metadata.GetScale() ?? 0))
                {
                    var ad = AlanAdi(kayit.Entity, alan.Metadata.Name);
                    throw new GecersizVeriException(ad, $"{ad} çok büyük. Yazdığınız sayıyı kontrol edin.");
                }
            }
        }
    }

    /// <summary>Ör. basamak 7, ondalık 3 ise virgülden önce en fazla 4 hane olabilir (9999,999).</summary>
    private static bool Sigar(decimal sayi, int basamak, int ondalik)
    {
        decimal sinir = 1;
        for (int i = 0; i < basamak - ondalik; i++)
            sinir *= 10;
        return Math.Abs(Math.Round(sayi, ondalik, MidpointRounding.AwayFromZero)) < sinir;
    }

    private static string AlanAdi(object varlik, string property) => (varlik, property) switch
    {
        (Hayvan, nameof(Hayvan.Ad)) => "Hayvanın adı",
        (Hizmet, nameof(Hizmet.Ad)) => "Hizmet adı",
        (Asi, nameof(Asi.Ad)) => "Aşı adı",
        _ => AlanAdlari.GetValueOrDefault(property, property),
    };
}
