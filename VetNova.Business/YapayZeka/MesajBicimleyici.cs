using System.Globalization;
using System.Text.RegularExpressions;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Sahibe giden tüm mesajların (muayene mesajı, aşı hatırlatması) selamlamasını ve imzasını bilgisayarda ekler.
/// Böylece sahibin adı yapay zekaya hiç gönderilmez ve her mesaj aynı düzgün biçimde başlayıp biter.
/// </summary>
internal static class MesajBicimleyici
{
    public const string KlinikImzasi = "VetNova Veteriner Kliniği";

    private static readonly CultureInfo Turkce = new("tr-TR");

    // Modelin kendi eklediği selamlama ("Sayın Duman sahibim," gibi) ve kapanış/imza satırları.
    private static readonly Regex SelamlamaIfadesi =
        new(@"^\s*(Sayın|Değerli|Sevgili|Merhaba|Kıymetli)\b[^,\n]{0,60}[,!]\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex KapanisSatiri =
        new(@"^\s*(Saygı|Sevgi|Sağlıklı günler|Geçmiş olsun|Dr\.|VetNova).*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    // Paragrafın sonuna eklenmiş kapanış cümlesi ("... düşünebilirsiniz. Sağlıklı günler dileriz.") — imza zaten ekleniyor.
    private static readonly Regex SondakiKapanisCumlesi =
        new(@"\s*(Sağlıklı günler dileriz|Saygılarımızla|Sevgilerimizle|İyi günler dileriz)[.!]?\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Gövdeden modelin selamlama/imzasını ve yer tutucuları temizler, programın selamlama ve imzasını ekler.</summary>
    public static string Tamamla(string govde, string? sahipAdi, string imza)
    {
        var metin = govde
            .Replace(IstemSablonlari.SahipYeri, string.Empty)
            .Replace(IstemSablonlari.HekimYeri, string.Empty);
        metin = SelamlamaIfadesi.Replace(metin.Trim(), string.Empty, 1);

        var satirlar = metin.Split('\n').Select(s => s.TrimEnd('\r')).ToList();
        while (satirlar.Count > 0 && (string.IsNullOrWhiteSpace(satirlar[^1]) || KapanisSatiri.IsMatch(satirlar[^1])))
            satirlar.RemoveAt(satirlar.Count - 1);
        metin = SondakiKapanisCumlesi.Replace(string.Join("\n", satirlar).Trim(), string.Empty).Trim();

        var selamlama = string.IsNullOrWhiteSpace(sahipAdi) ? "Değerli hayvan sahibimiz," : $"Sayın {sahipAdi},";
        return $"{selamlama}\n\n{metin}\n\nSağlıklı günler dileriz,\n{imza}";
    }

    // "iç parazit aşısı", "parazit uygulaması aşısının" gibi yanlış ifadeler (parazit uygulaması aşı değildir).
    private static readonly Regex ParazitAsiIfadesi =
        new(@"parazit(?:\s+uygulaması)?\s+aşı(sı)?(nın|nı|na|nda)?", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Model talimata rağmen parazit uygulamasına "aşı" derse düzeltir; Türkçe ek korunur:
    /// "parazit aşısının" → "parazit uygulamasının", "parazit aşısı" → "parazit uygulaması".
    /// </summary>
    public static string ParazitIfadesiniDuzelt(string metin)
        => ParazitAsiIfadesi.Replace(metin, m => "parazit uygulaması" + m.Groups[2].Value); // "uygulaması" + "nın" = "uygulamasının"

    /// <summary>"9 Aralık 2026" biçiminde tarih (sahip mesajlarında okunaklı olsun diye).</summary>
    public static string UzunTarih(DateTime tarih) => tarih.ToString("d MMMM yyyy", Turkce);
}

/// <summary>Bir aşı kaydının bugüne göre durumu (kaç gün kaldı / kaç gün geçti). Küçük modeller tarih hesabında hata yaptığı için kodda hesaplanır.</summary>
internal static class AsiZamani
{
    /// <summary>Sonraki doza kalan gün; negatifse o kadar gün gecikmiş. Tarih yoksa null.</summary>
    public static int? KalanGun(AsiKaydi kayit, DateTime bugun)
        => kayit.SonrakiTarih is null ? null : (kayit.SonrakiTarih.Value.Date - bugun.Date).Days;

    public static bool Gecikmis(AsiKaydi kayit, DateTime bugun) => KalanGun(kayit, bugun) < 0;

    /// <summary>"GECİKTİ (7 gün geçti)" ya da "YAKLAŞIYOR (8 gün kaldı)".</summary>
    public static string DurumMetni(AsiKaydi kayit, DateTime bugun) => KalanGun(kayit, bugun) switch
    {
        null => "tarih belirlenmemiş",
        < 0 and var g => $"GECİKTİ ({-g} gün geçti)",
        0 => "YAKLAŞIYOR (bugün yapılmalı)",
        var g => $"YAKLAŞIYOR ({g} gün kaldı)",
    };
}
