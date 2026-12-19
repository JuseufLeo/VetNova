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

    /// <summary>
    /// Kelime, kökün tek harf hatalı yazılmışı mı ("kdi", "kopke" → "kedi", "köpek")? Kelimenin ekleri sayılmaz ("kdiler").
    /// Üç harfli ve daha kısa köklerde tek harf başka bir kelime demektir; onlarda hata kabul edilmez.
    /// </summary>
    public static bool YazimHatasiOlabilir(string kelime, string kok)
    {
        var (k, hedef) = (Sade(kelime), Sade(kok));
        return hedef.Length >= 4 && Enumerable.Range(hedef.Length - 1, 3).Any(n => n <= k.Length && TekHarfFarki(k[..n], hedef));
    }

    /// <summary>Bir harf eksik, fazla, farklı ya da yan yana iki harf yer değiştirmiş mi?</summary>
    private static bool TekHarfFarki(string a, string b)
    {
        int bas = a.Zip(b).TakeWhile(h => h.First == h.Second).Count();
        var (x, y) = (a[bas..], b[bas..]);
        int son = x.Reverse().Zip(y.Reverse()).TakeWhile(h => h.First == h.Second).Count();
        (x, y) = (x[..^son], y[..^son]);
        return (x.Length <= 1 && y.Length <= 1) || (x.Length == 2 && y.Length == 2 && x[0] == y[1] && x[1] == y[0]);
    }

    /// <summary>Sözlükte olmayan bir kelimenin kayıtlarda aranacak kökü: son ekler atılır ("akıntısı" → "akıntı").</summary>
    public static string Kok(string kelime)
    {
        var k = TurkceMetin.Kucult(kelime);
        return k.Length <= 5 ? k : k[..Math.Max(4, k.Length - 2)];
    }
}
