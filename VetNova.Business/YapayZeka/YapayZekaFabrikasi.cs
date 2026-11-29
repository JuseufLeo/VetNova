using Microsoft.Extensions.Configuration;
using VetNova.Data;

namespace VetNova.Business;

/// <summary>
/// Ayar dosyasındaki "YapayZeka:Saglayici" değerine göre doğru sağlayıcıyı oluşturur.
/// Sağlayıcıyı değiştirmek için kodda değil, appsettings.Local.json'da tek satır değişir: "Saglayici": "Gemini".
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
            return new GeminiServisi(bolum["GeminiAnahtari"] ?? string.Empty, bolum["GeminiModeli"] ?? string.Empty, zamanAsimi);

        throw new IslemHatasiException(
            $"Bilinmeyen yapay zeka sağlayıcısı: \"{secim}\". appsettings.Local.json içindeki \"Saglayici\" alanına {Ollama} ya da {Gemini} yazın.");
    }
}
