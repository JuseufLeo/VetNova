using System.Text.RegularExpressions;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Aramada tanıdığımız kelimeler. Üç işe yarar:
/// 1) Yapay zekanın verdiği ölçütün cümlede karşılığı var mı ("kusan", "kustu" → kusma)?
/// 2) Cümlede anlamadığımız kelime var mı? Varsa ekranda söylenir ve cümle Gemini'ye gönderilmez.
/// 3) Şikayet, kayıtlarda hangi kelimelerle aranacak?
/// </summary>
internal static class AramaSozlugu
{
    /// <summary>Bir kelimeyi Türkçe harfleriyle, tümüyle Türkçe harfsiz yazılmışsa ("kopek") sade haliyle de tanır.</summary>
    internal sealed class Desen(string desen, bool sadeceTurkce = false)
    {
        private static readonly Regex TurkceHarf = new("[çğıöşü]");
        private readonly Regex _asil = new($"^(?:{desen})$", RegexOptions.CultureInvariant);
        private readonly Regex? _sade = sadeceTurkce ? null : new Regex($"^(?:{AramaMetni.Katla(desen)})$", RegexOptions.CultureInvariant);

        public bool Uyar(string kelime) => _asil.IsMatch(kelime) || (_sade?.IsMatch(kelime) == true && !TurkceHarf.IsMatch(kelime));
    }

    private static readonly (HayvanTuru Tur, Desen Desen)[] Turler =
    [
        (HayvanTuru.Kedi, new(@"kedi\p{L}*")),
        (HayvanTuru.Kopek, new(@"köpe[kğ]\p{L}*")),
        // "kus..." kusma da olabilir; Türkçe harfsiz yazımda yalnızca "kuslar" kuş sayılır.
        (HayvanTuru.Kus, new(@"kuş(?:lar\p{L}*|u\p{L}{0,3})?|kuslar\p{L}*|papağan\p{L}*|papagan\p{L}*|kanarya\p{L}*", sadeceTurkce: true)),
        (HayvanTuru.Tavsan, new(@"tavşan\p{L}*")),
        (HayvanTuru.Kemirgen, new(@"kemirgen\p{L}*|hamster\p{L}*|ginepig\p{L}*")),
        (HayvanTuru.Surungen, new(@"sürüngen\p{L}*|kaplumbağa\p{L}*|iguana\p{L}*|yılan(?:lar\p{L}*|ı)?|kertenkele\p{L}*")),
        (HayvanTuru.Balik, new(@"balı[kğ](?:lar\p{L}*|ı\p{L}{0,3})?")),
    ];

    /// <summary>Şikayet kavramı: cümlede hangi kelimeler onu anlatır, kayıtta (şikayet ve tanı) hangi kökler aranır.</summary>
    private static readonly (string Ad, Desen Cumle, string[] Kayit)[] Kavramlar =
    [
        ("kusma", new(@"kus(?:ma(?:s[ıi]\p{L}*|lar\p{L}*|nın|yla|lı)?|an\p{L}*|tu\p{L}*|uyor\p{L}*|muş\p{L}*|muk\p{L}*|ar|up)"), ["kusma", "kusuyor", "kustu"]),
        ("topallama", new(@"topal(?:l\p{L}*|ı)?|aksa(?:yan\p{L}*|ma\p{L}*|k|klık|dı)|aksıyor|bas(?:a)?m(?:ayan\p{L}*|ıyor)"), ["topall", "aksa", "basamıyor", "basmıyor"]),
        ("ishal", new(@"ishal\p{L}*"), ["ishal"]),
        ("öksürük", new(@"öksür\p{L}*"), ["öksür"]),
        ("iştahsızlık", new(@"iştah\p{L}*|yemeyen\p{L}*|yemiyor"), ["iştahsız", "yemiyor"]),
        ("kaşıntı", new(@"kaşı(?:n\p{L}*|yan\p{L}*|yor)"), ["kaşıntı", "kaşın", "kaşıyor"]),
        ("mide", new(@"mide(?:si\p{L}*|nin)?|gastrit\p{L}*"), ["mide", "gastrit"]),
        ("göz", new(@"göz(?:ü|ünde\p{L}*|leri\p{L}*|lerinde\p{L}*|de|den)?|konjonktivit\p{L}*"), ["göz", "konjonktivit"]),
        ("kulak", new(@"kula[kğ]\p{L}*|otit\p{L}*"), ["kulak", "kulağ", "otit"]),
        ("tüy dökülmesi", new(@"dökül\p{L}*"), ["tüy dök"]),
        ("solunum", new(@"solunum\p{L}*|nefes\p{L}*|hapşır\p{L}*|hırıl\p{L}*"), ["solunum", "nefes", "hapşır", "hırıl"]),
        ("idrar", new(@"idrar\p{L}*|sistit\p{L}*"), ["idrar", "sistit"]),
        ("ateş", new(@"ateş(?:i|li|ler\p{L}*|lenen\p{L}*|lenme|iyle|le)?"), ["ateş"]),
        ("halsizlik", new(@"halsiz\p{L}*"), ["halsiz"]),
        ("yara", new(@"yara(?:sı\p{L}*|lı\p{L}*|lar\p{L}*|lan\p{L}*)?|kesi[kğ](?:i|ler\p{L}*)?"), ["yara", "kesik", "kesi "]),
        ("diş", new(@"diş(?:i|leri\p{L}*|inde|ler|eti\p{L}*)?"), ["diş"]),
        ("parazit", new(@"parazit\p{L}*|pire\p{L}*|kene(?:li|si|ler\p{L}*)?"), ["parazit", "pire", "kene"]),
        ("tırnak", new(@"tırna[kğ]\p{L}*"), ["tırnak"]),
    ];

    private static readonly Desen OlumsuzSikayet = new(@"(?:kus|topalla|öksür|kaşın)m[ae](?:y[ae]n|d[ıi]|z|m[ıi]ş)\p{L}*");

    /// <summary>"Olmayan", "hariç" gibi olumsuz istekler süzgeçle anlatılamaz; tersini göstermektense anlaşılmadı denir.</summary>
    private static readonly Desen Olumsuzluk = new(@"olmayan\p{L}*|değil|hariç|dışında|yok|gecikme(?:yen|miş|di)\p{L}*");

    private static readonly Desen Borc = new(@"bor[çc](?:lu\p{L}*|u|ları|unu)?");
    private static readonly Desen Odememis = new(@"öden?me(?:miş|yen|di|z)\p{L}*");
    private static readonly Desen Odemis = new(@"öde(?:n|d|y)?(?:miş|en|di)\p{L}*|borçsuz\p{L}*");
    private static readonly Desen OdemeKonusu = new(@"öde\p{L}*|bor[çc]\p{L}*|fatura\p{L}*|para(?:sı\p{L}*|yı)?|ücret\p{L}*|alaca[kğ]\p{L}*|hesa[pb]ı?\p{L}*|veresiye|taksit\p{L}*");

    private static readonly Desen AsiKonusu = new(@"aşı(?:lar\p{L}*|s[ıi]\p{L}*|n[ıi]n|lı|lanma\p{L}*|ya|yı)?");
    private static readonly Desen Gecikme = new(@"geci[kğ]\p{L}*|geçmiş|kaç(?:an|ır)\p{L}*");
    private static readonly Desen Yaklasma = new(@"yaklaş\p{L}*");
    private static readonly Desen AsiZamani = new(@"zaman\p{L}*|vakt\p{L}*|unut\p{L}*|yakın\p{L}*|tarihi|günü");

    private const string Ek = @"(?:l[ae]r)?(?:s?[ıiuü])?(?:n[ıiuü]n?|[ıiuü]n|n?[dt][ae]n?|y?l[ae]|n?y?[ae])?";

    /// <summary>Anlamı süzgeci değiştirmeyen kelimeler ("gelen", "olan", "hastalar", "göster").</summary>
    private static readonly Desen Dolgu = new(
        $@"(?:hasta|hayvan|sahi[pb]|muayene|kontrol|kay[ıd]t?|şik[aâ]yet|hastalık|tedavi|teşhis|ziyaret){Ek}|" +
        @"gelen\p{L}*|geldi|gelmiş|getirilen\p{L}*|olan\p{L}*|olup|olmuş|görülen\p{L}*|konan|konulan|yapılan|bekleyen\p{L}*|kalan\p{L}*|" +
        @"nedeniyle|sebebiyle|yüzünden|bulunan|tanı|tanısı|tanılı|tüy|tüyü|tüyleri|yem|yemek|mama|" +
        @"ve|ile|veya|ya|da|de|için|göster|listele|bul|getir|ara|hangi|hangileri|kim|kimler|kimin|tüm|bütün|hepsi|bana|var|bir|lütfen|olarak|" +
        @"tel|telefon\p{L}*|numara\p{L}*|no|(?:mikro)?çip\p{L}*|bey(?:in|e|i|den|le)?|hanım(?:ın|a|ı|dan|la)?");

    private static readonly Desen TarihKelimesi = new(
        @"bugün\p{L}*|dün|dünkü\p{L}*|dünden|bu|geçen|geçtiğimiz|önceki|son|gün|günde|günlük|günün|hafta|haftaki|haftada|haftanın|ay|ayda|ayki|ayın|ayı|ayında|" +
        @"yıl|yılda|yılı|yılında|yılın|sene|senesinde|içinde|boyunca|tarihinde|iki|üç|dört|beş|altı|yedi|sekiz|dokuz|on|" +
        @"(?:ocak|şubat|mart|nisan|mayıs|haziran|temmuz|ağustos|eylül|ekim|kasım|aralı[kğ])(?:[dt][ae]n?|[ıiuü]n|[ıiuü]nda)?");

    public static IReadOnlyList<HayvanTuru> TurleriBul(IEnumerable<string> kelimeler)
        => kelimeler.SelectMany(k => Turler.Where(t => t.Desen.Uyar(k)).Select(t => t.Tur)).Distinct().ToList();

    public static IReadOnlyList<string> KavramlariBul(IEnumerable<string> kelimeler)
        => kelimeler.Where(k => !OlumsuzSikayet.Uyar(k))
            .SelectMany(k => Kavramlar.Where(v => v.Cumle.Uyar(k)).Select(v => v.Ad)).Distinct().ToList();

    /// <summary>Şikayetin kayıtlarda aranacak kökleri; sözlükte yoksa kelimenin kendi kökü.</summary>
    public static string[] KayitKokleri(string sikayet)
        => Kavramlar.Where(v => v.Ad == sikayet).Select(v => v.Kayit).FirstOrDefault() ?? [AramaMetni.Kok(sikayet)];

    /// <summary>Kelime bu türün adının hatalı yazılmışı olabilir mi? ("kdi" → Kedi)</summary>
    public static bool YazimHatasiOlabilir(string kelime, HayvanTuru tur) => AramaMetni.YazimHatasiOlabilir(kelime, tur.GorunenAd());

    /// <summary>Kelime bu şikayetin hatalı yazılmışı olabilir mi? ("isal" → ishal)</summary>
    public static bool YazimHatasiOlabilir(string kelime, string kavram)
        => KayitKokleri(kavram).Append(kavram).Any(kok => AramaMetni.YazimHatasiOlabilir(kelime, kok));

    /// <summary>Cümlede açıkça yazan ödeme ölçütü: "ödenmemiş", "borcu olan" / "ödenmiş", "borcu olmayan".</summary>
    public static OdemeOlcutu? OdemeBul(IReadOnlyList<string> kelimeler)
    {
        if (kelimeler.Any(Odememis.Uyar))
            return OdemeOlcutu.Odenmemis;
        if (kelimeler.Any(Borc.Uyar))
            return BorcuYok(kelimeler) ? OdemeOlcutu.Odenmis : OdemeOlcutu.Odenmemis;
        return kelimeler.Any(Odemis.Uyar) ? OdemeOlcutu.Odenmis : null;
    }

    private static bool BorcuYok(IReadOnlyList<string> kelimeler)
        => kelimeler.Zip(kelimeler.Skip(1)).Any(c => Borc.Uyar(c.First) && Olumsuzluk.Uyar(c.Second));

    public static bool OdemeKonusuVar(IEnumerable<string> kelimeler) => kelimeler.Any(OdemeKonusu.Uyar);

    /// <summary>Cümlede açıkça yazan aşı durumu: "aşısı geciken", "aşısı yaklaşan", "aşı zamanı geçen / gelen".</summary>
    public static IReadOnlyList<AsiDurumu> AsiBul(IReadOnlyList<string> kelimeler)
    {
        var sonuc = new List<AsiDurumu>();
        if (!AsiKonusuVar(kelimeler))
            return sonuc;
        bool Ardindan(Desen ilk, string ikinci) => kelimeler.Zip(kelimeler.Skip(1)).Any(c => ilk.Uyar(c.First) && c.Second.StartsWith(ikinci));
        if (kelimeler.Any(Gecikme.Uyar) || Ardindan(AsiZamani, "geç"))
            sonuc.Add(AsiDurumu.Gecikti);
        if (kelimeler.Any(Yaklasma.Uyar) || Ardindan(AsiZamani, "gel"))
            sonuc.Add(AsiDurumu.Yaklasiyor);
        return sonuc;
    }

    public static bool AsiKonusuVar(IEnumerable<string> kelimeler) => kelimeler.Any(AsiKonusu.Uyar);

    /// <summary>Yapay zekanın verdiği aşı durumu için cümlede en azından zamanla ilgili bir ipucu var mı?</summary>
    public static bool AsiIpucuVar(IReadOnlyList<string> kelimeler)
        => kelimeler.Any(Gecikme.Uyar) || kelimeler.Any(Yaklasma.Uyar) || (AsiKonusuVar(kelimeler) && kelimeler.Any(AsiZamani.Uyar));

    public static bool TarihIpucuVar(IEnumerable<string> kelimeler)
        => kelimeler.Any(k => TarihKelimesi.Uyar(k) && k is not ("bu" or "son" or "iki" or "üç" or "on"));

    public static bool KarsilanmayanOlumsuzlukVar(IReadOnlyList<string> kelimeler)
        => kelimeler.Any(OlumsuzSikayet.Uyar) || (kelimeler.Any(Olumsuzluk.Uyar) && !BorcuYok(kelimeler));

    /// <summary>Tarih ifadesi ya da ölçüte etkisi olmayan kelime mi?</summary>
    public static bool IcerikDegil(string kelime) => int.TryParse(kelime, out _) || Dolgu.Uyar(kelime) || TarihKelimesi.Uyar(kelime);

    /// <summary>Tanıdığımız bir kelime mi? Değilse kayıtlı olmayan bir isim de olabilir.</summary>
    public static bool Biliniyor(string kelime)
        => IcerikDegil(kelime) || Turler.Any(t => t.Desen.Uyar(kelime)) || Kavramlar.Any(v => v.Cumle.Uyar(kelime))
           || OlumsuzSikayet.Uyar(kelime) || Olumsuzluk.Uyar(kelime) || OdemeKonusu.Uyar(kelime) || AsiKonusu.Uyar(kelime)
           || Gecikme.Uyar(kelime) || Yaklasma.Uyar(kelime) || AsiZamani.Uyar(kelime);
}
