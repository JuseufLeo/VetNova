using System.Text.RegularExpressions;

namespace VetNova.Business;

/// <summary>Arama cümlesindeki kelimeler ve ekleri için ortak yardımcılar.</summary>
internal static class AramaMetni
{
    /// <summary>Türkçe harfleri sade karşılığına çevirir ("öksürük" → "oksuruk"): Türkçe klavyesiz yazılanlar da eşleşsin.</summary>
    public static string Katla(string metin) => string.Concat(metin.Select(h => h switch
    {
        'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u', _ => h,
    }));

    /// <summary>Küçük harfli ve sade harfli hali (ad karşılaştırması için).</summary>
    public static string Sade(string metin) => Katla(TurkceMetin.Kucult(metin));

    // İsme gelen hal ve iyelik ekleri, sade harflerle: -ın, -nın, -a, -ya, -ı, -yı, -da, -dan, -la, -yla, -lar, -larınki...
    private static readonly Regex AdEki = new(
        @"^(?:l[ae]r)?(?:[iu]n|n[iu]n|[iu]|y[iu]|n[iu]|[ae]|y[ae]|n[ae]|[dt][ae]n?|y?l[ae])?(?:ki(?:l[ae]r\p{L}*|n\p{L}*)?)?$",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Ek almış bir adın olası kökleri, sade harflerle: "zeynebin" → "zeynebin", "zeyneb", "zeynep"...
    /// Son ünsüzün yumuşaması (p→b, t→d, k→ğ) da geri alınır.
    /// </summary>
    public static IEnumerable<string> AdKokleri(string kelime)
    {
        var sade = Sade(kelime);
        yield return sade;
        for (int i = sade.Length - 1; i >= 2; i--)
        {
            if (!AdEki.IsMatch(sade[i..]))
                continue;
            yield return sade[..i];
            char? sert = "aeiou".Contains(sade[i]) ? sade[i - 1] switch { 'b' => 'p', 'd' => 't', 'g' => 'k', _ => null } : null;
            if (sert is { } s)
                yield return sade[..(i - 1)] + s;
        }
    }

    /// <summary>Sözlükte olmayan bir kelimenin kayıtlarda aranacak kökü: son ekler atılır ("akıntısı" → "akıntı").</summary>
    public static string Kok(string kelime)
    {
        var k = TurkceMetin.Kucult(kelime);
        return k.Length <= 5 ? k : k[..Math.Max(4, k.Length - 2)];
    }
}
