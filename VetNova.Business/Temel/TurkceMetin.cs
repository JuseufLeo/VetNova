using System.Globalization;

namespace VetNova.Business;

/// <summary>
/// Türkçe harf kurallarıyla metin karşılaştırma: "İ" ile "i" ve "I" ile "ı" aynı harfin büyüğü ve küçüğüdür.
/// Veritabanının kendi karşılaştırması İngilizce kurallara göre çalıştığı için bu işler C# tarafında yapılır.
/// </summary>
internal static class TurkceMetin
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    /// <summary>Türkçe alfabe sırası (büyük/küçük harf fark etmez).</summary>
    public static readonly StringComparer Sira = StringComparer.Create(Turkce, ignoreCase: true);

    /// <summary>Baştaki/sondaki boşluklar atılmış, Türkçe kurallarla küçültülmüş metin (arama için).</summary>
    public static string Kucult(string? metin) => (metin ?? string.Empty).Trim().ToLower(Turkce);

    /// <summary>İki ad büyük/küçük harf farkı dışında aynı mı?</summary>
    public static bool AyniMi(string? a, string? b) => Kucult(a) == Kucult(b);
}
