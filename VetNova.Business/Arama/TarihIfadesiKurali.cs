using System.Globalization;
using System.Text.RegularExpressions;

namespace VetNova.Business;

/// <summary>
/// "Geçen ay", "bu hafta", "kasımda" gibi ifadelerin hangi günler olduğunu hesaplayan tek yer.
/// Yapay zeka tarih hesaplamaz: en fazla "gecen_ay" gibi bir kod verir; cümlede ifadeyi kodumuz bulabiliyorsa o geçerlidir.
/// "Geçen ay" tam takvim ayıdır, hafta pazartesi başlar, yılı yazılmayan ay en son geçen o aydır.
/// </summary>
public static class TarihIfadesiKurali
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private static readonly string[] Aylar =
        ["ocak", "şubat", "mart", "nisan", "mayıs", "haziran", "temmuz", "ağustos", "eylül", "ekim", "kasım", "aralık"];

    private static readonly string[] Sayilar = ["bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz", "on"];

    private const string SayiDeseni = @"(?<n>\d{1,3}|bir|iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on)";
    private static readonly string AyDeseni = "(?<ay>" + string.Join("|", Aylar.Select(a => a == "aralık" ? "aralı[kğ]" : a)) + ")(?:ta|te|da|de|tan|ten|dan|den|[ıiuü]n|[ıiuü]n?da|ayında|ayı)?";

    private static readonly (Regex Desen, Func<Match, string> Kod)[] Kurallar =
    [
        Kural(@"(?<g>\d{1,2})\.(?<a>\d{1,2})\.(?<y>\d{4})", m => $"gun:{m.Groups["y"].Value}-{m.Groups["a"].Value}-{m.Groups["g"].Value}"),
        Kural($@"geçen (?:yıl|sene)\p{{L}}* {AyDeseni}", m => $"gecen_yil_ay:{AyNo(m)}"),
        Kural($@"{AyDeseni}(?: ayı\p{{L}}*)? (?<y>(?:19|20)\d\d)", m => $"ay:{AyNo(m)}:{m.Groups["y"].Value}"),
        Kural($@"(?<y>(?:19|20)\d\d) {AyDeseni}", m => $"ay:{AyNo(m)}:{m.Groups["y"].Value}"),
        Kural($@"(?:geçen )?{AyDeseni}(?: ayı\p{{L}}*)?", m => $"ay:{AyNo(m)}"),
        Kural($@"(?:son|geçen) {SayiDeseni} (?<b>gün|hafta|ay|yıl|sene)(?!dür|dir|dır)\p{{L}}*", m => $"son_{Birim(m)}:{Sayi(m)}"),
        Kural($@"{SayiDeseni} (?<b>gün|hafta|ay|yıl|sene) (?:içinde|boyunca)", m => $"son_{Birim(m)}:{Sayi(m)}"),
        Kural(@"son (?<b>hafta|ay|yıl|sene)\p{L}*", m => $"son_{Birim(m)}:1"),
        Kural(@"(?:geçen|önceki|geçtiğimiz) (?<b>hafta|ay|yıl|sene)\p{L}*", m => $"gecen_{Birim(m)}"),
        Kural(@"bu (?<b>hafta|ay|yıl|sene)\p{L}*", m => $"bu_{Birim(m)}"),
        Kural(@"bugün\p{L}*", _ => "bugun"),
        Kural(@"dün(?:kü\p{L}*|den)?", _ => "dun"),
        Kural(@"(?<y>20\d\d)(?: (?:yılı|yılında|senesinde))?", m => $"yil:{m.Groups["y"].Value}"),
    ];

    /// <summary>Küçük harfli cümledeki ilk tarih ifadesinin kodu ("geçen ay ..." → "gecen_ay"); yoksa null.</summary>
    public static string? CumledenBul(string kucukCumle)
    {
        foreach (var (desen, kod) in Kurallar)
            if (desen.Match(kucukCumle) is { Success: true } m)
                return kod(m);
        // Türkçe harf kullanılmadan yazılmış olabilir: "gecen ay", "subatta".
        foreach (var (desen, kod) in KatlanmisKurallar)
            if (desen.Match(kucukCumle) is { Success: true } m)
                return kod(m);
        return null;
    }

    /// <summary>Kodu günlere çevirir. Tanınmayan ya da anlamsız kodda null döner (uydurma tarih kullanılmaz).</summary>
    public static AramaTarihi? Coz(string? kod, DateTime bugun)
    {
        var parcalar = (kod ?? string.Empty).Trim().ToLowerInvariant().Split(':');
        var gun = bugun.Date;
        var yarin = gun.AddDays(1);
        var haftaBasi = gun.AddDays(-(((int)gun.DayOfWeek + 6) % 7));
        var ayBasi = new DateTime(gun.Year, gun.Month, 1);
        int? n = parcalar.Length > 1 && int.TryParse(parcalar[1], out var sayi) ? sayi : null;

        switch (parcalar[0])
        {
            case "bugun": return new("Bugün", new(gun, yarin));
            case "dun": return new("Dün", new(gun.AddDays(-1), gun));
            case "bu_hafta": return new("Bu hafta", new(haftaBasi, yarin));
            case "gecen_hafta": return new("Geçen hafta", new(haftaBasi.AddDays(-7), haftaBasi));
            case "bu_ay": return Ay(ayBasi, yarin);
            case "gecen_ay": return Ay(ayBasi.AddMonths(-1), yarin);
            case "bu_yil": return Yil(gun.Year, yarin);
            case "gecen_yil": return Yil(gun.Year - 1, yarin);
            // Bugün dahil n gün: Faturalar ekranındaki "Son 7 gün" ile aynı sayım.
            case "son_gun" when n is > 0 and <= 3650: return new($"Son {n} gün", new(gun.AddDays(1 - n.Value), yarin));
            case "son_hafta" when n is > 0 and <= 520: return new($"Son {n} hafta", new(gun.AddDays(1 - 7 * n.Value), yarin));
            case "son_ay" when n is > 0 and <= 120: return new($"Son {n} ay", new(gun.AddMonths(-n.Value), yarin));
            case "son_yil" when n is > 0 and <= 10: return new($"Son {n} yıl", new(gun.AddYears(-n.Value), yarin));
            case "gecen_yil_ay" when n is >= 1 and <= 12: return Ay(new DateTime(gun.Year - 1, n.Value, 1), yarin);
            case "ay" when n is >= 1 and <= 12:
                if (parcalar.Length > 2)
                    return int.TryParse(parcalar[2], out var yil) && yil is >= 1990 and <= 2100 ? Ay(new DateTime(yil, n.Value, 1), yarin) : null;
                return Ay(new DateTime(n.Value > gun.Month ? gun.Year - 1 : gun.Year, n.Value, 1), yarin);
            case "yil" when n is >= 1990 and <= 2100: return Yil(n.Value, yarin);
            case "gun" when parcalar.Length > 1
                            && DateTime.TryParseExact(parcalar[1], "yyyy-M-d", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tek):
                return new(tek.ToString("dd.MM.yyyy", Turkce), new(tek, tek.AddDays(1)));
            default: return null;
        }
    }

    private static AramaTarihi Ay(DateTime ilkGun, DateTime yarin)
        => new(ilkGun.ToString("MMMM yyyy", Turkce), new(ilkGun, Erken(ilkGun.AddMonths(1), yarin, ilkGun)));

    private static AramaTarihi Yil(int yil, DateTime yarin)
        => new(yil.ToString(), new(new DateTime(yil, 1, 1), Erken(new DateTime(yil + 1, 1, 1), yarin, new DateTime(yil, 1, 1))));

    /// <summary>Süren dönem bugünle biter; gelecekteki bir dönemin uzunluğu ise değişmez.</summary>
    private static DateTime Erken(DateTime bitis, DateTime yarin, DateTime baslangic)
        => yarin > baslangic && yarin < bitis ? yarin : bitis;

    private static (Regex, Func<Match, string>) Kural(string desen, Func<Match, string> kod)
        => (new Regex($@"(?<![\p{{L}}\d]){desen}(?![\p{{L}}\d])", RegexOptions.CultureInvariant), kod);

    private static readonly (Regex Desen, Func<Match, string> Kod)[] KatlanmisKurallar =
        Kurallar.Select(k => (new Regex(AramaMetni.Katla(k.Desen.ToString()), RegexOptions.CultureInvariant), k.Kod)).ToArray();

    private static int AyNo(Match m)
        => Array.FindIndex(Aylar, a => AramaMetni.Katla(a)[..4] == AramaMetni.Katla(m.Groups["ay"].Value)[..4]) + 1;

    private static string Birim(Match m) => AramaMetni.Katla(m.Groups["b"].Value) switch { "gun" => "gun", "hafta" => "hafta", "ay" => "ay", _ => "yil" };

    private static int Sayi(Match m)
        => int.TryParse(m.Groups["n"].Value, out var n) ? n
            : Array.FindIndex(Sayilar, s => AramaMetni.Katla(s) == AramaMetni.Katla(m.Groups["n"].Value)) + 1;
}
