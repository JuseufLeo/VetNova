using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace VetNova.Entities;

/// <summary>Enum değerlerini ekranda doğru Türkçe yazımıyla göstermek için yardımcı.</summary>
public static class EnumUzantilari
{
    /// <summary>Örn. HayvanTuru.Kopek.GorunenAd() → "Köpek".</summary>
    public static string GorunenAd(this Enum deger)
    {
        var alan = deger.GetType().GetField(deger.ToString());
        return alan?.GetCustomAttribute<DisplayAttribute>()?.Name ?? deger.ToString();
    }
}
