using Microsoft.Extensions.Configuration;
using VetNova.Data;

namespace VetNova.Business;

/// <summary>
/// Ayar dosyasındaki "YapayZeka:Saglayici" değerine göre doğru sağlayıcıyı oluşturur.
/// Sağlayıcıyı değiştirmek için kodda değil, appsettings.Local.json'da tek satır değişir: "Saglayici": "Gemini".
/// Arayüz <see cref="YedekliOlustur()"/> kullanır: Ollama cevap vermezse Gemini yedek olarak devreye girer.
/// </summary>
public static class YapayZekaFabrikasi
{
    public const string Ollama = "Ollama";
    public const string Gemini = "Gemini";

    /// <summary>Uygulamanın yerel ayar dosyasına göre sağlayıcı oluşturur.</summary>
    /// <param name="saglayici">Verilirse ayar dosyasındaki seçim yerine bu sağlayıcı kullanılır (karşılaştırma için).</param>
    public static IYapayZekaServisi Olustur(string? saglayici = null)
    {
        IConfiguration ayarlar;
        try
        {
            ayarlar = VeritabaniBaglantisi.YerelAyarlar();
        }
        catch (Exception hata)
        {
            throw HataCevirici.Cevir(hata);
        }
        return Olustur(ayarlar, saglayici);
    }

    public static IYapayZekaServisi Olustur(IConfiguration ayarlar, string? saglayici = null)
    {
        var bolum = ayarlar.GetSection("YapayZeka");
        var secim = (saglayici ?? bolum["Saglayici"] ?? string.Empty).Trim();
        var zamanAsimi = TimeSpan.FromSeconds(int.TryParse(bolum["ZamanAsimiSaniye"], out var saniye) && saniye > 0 ? saniye : 180);

        if (secim.Equals(Ollama, StringComparison.OrdinalIgnoreCase))
            return new OllamaServisi(bolum["OllamaAdresi"] ?? string.Empty, bolum["OllamaModeli"] ?? string.Empty, zamanAsimi);

        if (secim.Equals(Gemini, StringComparison.OrdinalIgnoreCase))
            return new GeminiServisi(bolum["GeminiAnahtari"] ?? string.Empty, bolum["GeminiModeli"] ?? string.Empty, zamanAsimi,
                dusunmeSeviyesi: bolum["GeminiDusunmeSeviyesi"]);

        throw new IslemHatasiException(
            $"Bilinmeyen yapay zeka sağlayıcısı: \"{secim}\". appsettings.Local.json içindeki \"Saglayici\" alanına {Ollama} ya da {Gemini} yazın.");
    }

    /// <summary>Uygulama genelinde paylaşılan yedek durumu (Ollama bir süre atlanıyor mu, ısıtma sürüyor mu).</summary>
    private static readonly YedekDurumu PaylasilanDurum = new();

    /// <summary>
    /// Arayüzün kullandığı yedekli yapay zeka: asıl sağlayıcı Ollama ise ve "YedekAcik" true ise Gemini yedek olur.
    /// Gemini anahtarı yoksa yedek sessizce kapalı kalır (bugünkü gibi hazır özet/şablon kullanılır).
    /// Ayarlar: YapayZeka:YedekAcik (varsayılan true), AsilSureSaniye (20), YedekSureSaniye (15).
    /// </summary>
    public static YedekliYapayZekaServisi YedekliOlustur()
    {
        IConfiguration ayarlar;
        try
        {
            ayarlar = VeritabaniBaglantisi.YerelAyarlar();
        }
        catch (Exception hata)
        {
            throw HataCevirici.Cevir(hata);
        }
        return YedekliOlustur(ayarlar, PaylasilanDurum);
    }

    public static YedekliYapayZekaServisi YedekliOlustur(IConfiguration ayarlar, YedekDurumu durum)
    {
        var bolum = ayarlar.GetSection("YapayZeka");
        var asil = Olustur(ayarlar);

        IYapayZekaServisi? yedek = null;
        var yedekAcik = !bool.TryParse(bolum["YedekAcik"], out var acik) || acik;
        if (yedekAcik && asil is OllamaServisi)
        {
            try
            {
                yedek = Olustur(ayarlar, Gemini);
            }
            catch (IslemHatasiException)
            {
                // Gemini anahtarı/modeli girilmemiş: yedek kapalı kalır, uygulama bugünkü gibi çalışır.
            }
        }

        return new YedekliYapayZekaServisi(asil, yedek, durum,
            asilSure: Saniye(bolum["AsilSureSaniye"]) ?? YedekliYapayZekaServisi.VarsayilanAsilSure,
            yedekSure: Saniye(bolum["YedekSureSaniye"]) ?? YedekliYapayZekaServisi.VarsayilanYedekSure);
    }

    private static TimeSpan? Saniye(string? deger)
        => int.TryParse(deger, out var saniye) && saniye > 0 ? TimeSpan.FromSeconds(saniye) : null;
}
