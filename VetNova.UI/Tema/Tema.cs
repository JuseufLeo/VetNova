namespace VetNova.UI;

/// <summary>
/// Seçilen "B" tasarımının renkleri tek bir yerde. Ekranlar renkleri buradan alır;
/// bir rengi değiştirmek için yalnızca bu dosyayı değiştirmek yeterlidir.
/// </summary>
public static class Tema
{
    /// <summary>Ana mor: seçili menü, birincil butonlar, "Sıradaki hasta" kartı.</summary>
    public static readonly Color Mor = ColorTranslator.FromHtml("#5B4CF5");

    /// <summary>Koyu lacivert: sol menü ve yapay zeka panelleri.</summary>
    public static readonly Color Lacivert = ColorTranslator.FromHtml("#1E1A3D");

    /// <summary>Mercan: aşı uyarısı, operasyon, gecikme.</summary>
    public static readonly Color Mercan = ColorTranslator.FromHtml("#C93A26");

    /// <summary>Sarı: bekleyen ödeme, aşı randevusu, hekim avatarı.</summary>
    public static readonly Color Sari = ColorTranslator.FromHtml("#FFC23D");

    /// <summary>Nane: hasta sayısı, başarı.</summary>
    public static readonly Color Nane = ColorTranslator.FromHtml("#1FC8A0");

    /// <summary>Sayfa zemini.</summary>
    public static readonly Color Zemin = ColorTranslator.FromHtml("#F2F2F7");

    /// <summary>Koyu zemin üzerindeki soluk yazılar ve simgeler.</summary>
    public static readonly Color SolukBeyaz = ColorTranslator.FromHtml("#B9B5D9");

    /// <summary>Başlıklar ve koyu metin.</summary>
    public static readonly Color KoyuMetin = ColorTranslator.FromHtml("#1C1B29");

    /// <summary>İkincil (gri) metin.</summary>
    public static readonly Color GriMetin = ColorTranslator.FromHtml("#6B6A7B");
}
