using System.Text.RegularExpressions;

namespace VetNova.Business;

/// <summary>
/// Kişi bilgileri çıkarılmış arama cümlesi. Yapay zekaya yalnızca <see cref="GidecekMetin"/> gider; adlar ve numaralar
/// bu bilgisayarda kalır ve süzgece kodumuz ekler. Kurucusu gizlidir: ayıklanmamış bir cümle yanlışlıkla gönderilemez.
/// </summary>
public sealed class AramaCumlesi
{
    public const string SahipYeri = "[sahip]";
    public const string HastaYeri = "[hasta]";
    public const string TelefonYeri = "[telefon]";
    public const string MikrocipYeri = "[mikroçip]";
    public const string EpostaYeri = "[e-posta]";
    public const string GizliYer = "[ad]";

    private static readonly Regex Eposta = new(@"[\w.+-]+@[\w-]+(\.[\w-]+)*", RegexOptions.CultureInvariant);
    private static readonly Regex Tarih = new(@"(?<!\d)\d{1,2}\.\d{1,2}\.\d{4}(?!\d)", RegexOptions.CultureInvariant);
    private static readonly Regex RakamDizisi = new(@"\+?\(?\d(?:[\s().-]*\d)+", RegexOptions.CultureInvariant);
    private static readonly Regex YilVeKisaSayi = new(@"^(?:\d{1,2} )?(?:19|20)\d\d(?: \d{1,3})?$", RegexOptions.CultureInvariant);
    private static readonly Regex NumaraSozu = new(@"(?<!\p{L})(?:tel|telefon\p{L}*|numara\p{L}*|no|(?:mikro)?çip\p{L}*)(?!\p{L})", RegexOptions.CultureInvariant);
    private static readonly Regex Parca = new(@"\[[^\]\s]+\]|\d{1,2}\.\d{1,2}\.\d{4}|[\p{L}\p{M}]+(?:['’‘`´]\p{L}*)?|\d+", RegexOptions.CultureInvariant);

    private AramaCumlesi(string gidecekMetin, IReadOnlyList<string> kelimeler, AramaSuzgeci kisiler,
                         IReadOnlyList<string> bilinmeyenler, IReadOnlyList<string> gizlenenler)
    {
        GidecekMetin = gidecekMetin;
        Kelimeler = kelimeler;
        Kisiler = kisiler;
        Bilinmeyenler = bilinmeyenler;
        Gizlenenler = gizlenenler;
    }

    /// <summary>Yapay zekaya gidecek metin; adların ve numaraların yerinde "[sahip]" gibi yer tutucular vardır.</summary>
    public string GidecekMetin { get; }

    /// <summary>Kişi bilgileri çıkarıldıktan sonra kalan kelimeler (küçük harfli).</summary>
    public IReadOnlyList<string> Kelimeler { get; }

    /// <summary>Cümlede bulunan sahip, hasta ve numara ölçütleri.</summary>
    public AramaSuzgeci Kisiler { get; }

    /// <summary>Sözlükte olmayan kelimeler. Yapay zeka bunlardan birini şikayet olarak tanıyabilir.</summary>
    public IReadOnlyList<string> Bilinmeyenler { get; }

    /// <summary>Ad olabileceği için gönderilmeyen, süzgece de eklenemeyen parçalar.</summary>
    public IReadOnlyList<string> Gizlenenler { get; }

    /// <summary>
    /// Kayıtlı olmayan bir isim sözlükte olmayan bir kelime olarak görünür. Böyle bir kelime varsa cümle
    /// internete (Gemini) gönderilmez, yalnızca bu bilgisayardaki yapay zeka görür.
    /// </summary>
    public bool InterneteGidebilir => Bilinmeyenler.Count == 0 && Gizlenenler.Count == 0 && !_kayitsizKisiVar;

    private bool _kayitsizKisiVar;

    /// <summary>Yapay zekaya sorulacak bir şey kaldı mı? ("Zeynep Arslan'ın hayvanları" cümlesinde kalmaz.)</summary>
    internal bool SorulacakVar => Kelimeler.Any(k => !AramaSozlugu.IcerikDegil(k));

    private sealed class Kelime(string yazi)
    {
        public string Yazi { get; } = yazi;
        public string? Yer { get; set; }
        public bool YerTutucu => Yazi[0] == '[';
        public int Kesme => Yazi.IndexOfAny(['\'', '’', '‘', '`', '´']);
        public string Govde => Kesme < 0 ? Yazi : Yazi[..Kesme];
        public string Kucuk { get; } = TurkceMetin.Kucult(string.Concat(yazi.Where(h => char.IsLetterOrDigit(h) || h is '.' or '[' or ']' or '-')));
        public bool Harf => char.IsLetter(Yazi[0]);
        public bool BuyukHarfle => char.IsUpper(Yazi[0]);
        public bool Biliniyor => YerTutucu || char.IsDigit(Yazi[0]) || AramaSozlugu.Biliniyor(Kucuk);
        public bool Hitap => HitapDeseni.IsMatch(Kucuk);
        private static readonly Regex HitapDeseni = new("^(?:bey(?:in|e|i|den|le)?|han[ıi]m(?:[ıi]n|a|[ıi]|dan|la)?)$");
    }

    public static AramaCumlesi Ayikla(string? cumle, IEnumerable<string> sahipAdlari, IEnumerable<string> hastaAdlari)
    {
        var numaralar = new List<string>();
        var gizlenenler = new List<string>();

        var metin = Eposta.Replace(cumle ?? string.Empty, _ => { gizlenenler.Add("e-posta adresi"); return $" {EpostaYeri} "; });
        metin = NumaralariAyir(metin, numaralar);
        var kelimeler = Parca.Matches(metin).Select(m => new Kelime(m.Value)).ToList();

        var sahipler = SahipleriBul(kelimeler, sahipAdlari, out bool kayitsizKisi);
        var hastalar = HastalariBul(kelimeler, hastaAdlari);

        // Cümle ortasında büyük harfle yazılmış ya da kesme işaretli bilinmeyen kelime, bir addan sonraki bilinmeyen kelime
        // (kayıtlı olmayan soyadı): ad olabilir, hiçbir yapay zekaya gitmez.
        for (int i = 0; i < kelimeler.Count; i++)
        {
            var k = kelimeler[i];
            if (k.Yer is not null || k.Biliniyor)
                continue;
            bool addanSonra = i > 0 && kelimeler[i - 1].Yer is SahipYeri or GizliYer;
            if ((i > 0 && k.BuyukHarfle) || k.Kesme >= 0 || addanSonra)
            {
                k.Yer = GizliYer;
                gizlenenler.Add(k.Govde);
            }
        }

        // Yan yana aynı yer tutucular teke iner: "[sahip] [sahip]" → "[sahip]".
        var gidecek = new List<string>();
        foreach (var yazi in kelimeler.Select(k => k.Yer ?? k.Yazi))
            if (gidecek.Count == 0 || yazi[0] != '[' || gidecek[^1] != yazi)
                gidecek.Add(yazi);

        var kalan = kelimeler.Where(k => k.Yer is null && !k.YerTutucu).ToList();
        return new AramaCumlesi(
            string.Join(" ", gidecek),
            kalan.Select(k => k.Kucuk).ToList(),
            new AramaSuzgeci { Sahipler = sahipler, Hastalar = hastalar, Numaralar = numaralar.Distinct().ToList() },
            kalan.Where(k => !k.Biliniyor).Select(k => k.Kucuk).Distinct().ToList(),
            gizlenenler.Distinct().ToList())
        { _kayitsizKisiVar = kayitsizKisi };
    }

    /// <summary>4 ve daha uzun rakam dizileri telefon ya da mikroçip sayılır; tarih ve yıl ("12.11.2026", "kasım 2026") hariç.</summary>
    private static string NumaralariAyir(string metin, List<string> numaralar)
    {
        var tarihler = Tarih.Matches(metin).Select(m => (m.Index, Son: m.Index + m.Length)).ToList();
        return RakamDizisi.Replace(metin, m =>
        {
            var rakamlar = string.Concat(m.Value.Where(char.IsDigit));
            // "2001" yıl da olabilir telefonun sonu da: cümlede "telefon", "numara" gibi bir söz varsa numaradır.
            bool yil = YilVeKisaSayi.IsMatch(m.Value) && !NumaraSozu.IsMatch(TurkceMetin.Kucult(metin));
            if (rakamlar.Length < 4 || yil || tarihler.Any(t => m.Index >= t.Index && m.Index + m.Length <= t.Son))
                return m.Value;
            numaralar.Add(rakamlar);
            return $" {(rakamlar.Length == 15 ? MikrocipYeri : TelefonYeri)} ";
        });
    }

    private static List<string> SahipleriBul(List<Kelime> kelimeler, IEnumerable<string> sahipAdlari, out bool kayitsizKisi)
    {
        kayitsizKisi = false;
        // Ad parçası (sade) → o parçayı taşıyan sahipler ve parçanın kayıttaki yazımı.
        var parcalar = new Dictionary<string, (string Yazim, HashSet<string> Sahipler)>();
        foreach (var adSoyad in sahipAdlari)
            foreach (var parca in adSoyad.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).Where(p => p.Length >= 2))
            {
                var sade = AramaMetni.Sade(parca);
                if (!parcalar.TryGetValue(sade, out var kayit))
                    parcalar[sade] = kayit = (parca, []);
                kayit.Sahipler.Add(adSoyad);
            }

        (string Yazim, HashSet<string> Sahipler)? AdMi(Kelime k)
        {
            if (!k.Harf)
                return null;
            var kokler = k.Kesme >= 0 ? AramaMetni.AdKokleri(k.Govde).Take(1) : AramaMetni.AdKokleri(k.Govde);
            foreach (var kok in kokler)
                if (parcalar.TryGetValue(kok, out var kayit))
                    return kayit;
            return null;
        }

        var sonuc = new List<string>();
        for (int i = 0; i < kelimeler.Count; i++)
        {
            if (AdMi(kelimeler[i]) is not { } ilk)
                continue;

            // Aynı sahibin ardışık ad parçaları birlikte alınır: "Sevgi Ateş".
            int son = i;
            var yazimlar = new List<string> { ilk.Yazim };
            var ortak = new HashSet<string>(ilk.Sahipler);
            while (son + 1 < kelimeler.Count && kelimeler[son].Kesme < 0 && AdMi(kelimeler[son + 1]) is { } sonraki && ortak.Overlaps(sonraki.Sahipler))
            {
                ortak.IntersectWith(sonraki.Sahipler);
                yazimlar.Add(sonraki.Yazim);
                son++;
            }

            // Tek başına "ateş", "kasım", "tanı" gibi bir kelime ad değil, bildiğimiz anlamıyla alınır; ad olduğu belliyse addır.
            var tek = kelimeler[i];
            bool hitapVar = son + 1 < kelimeler.Count && kelimeler[son + 1].Hitap;
            if (son == i && (tek.Biliniyor || tek.Govde.Length < 3) && !hitapVar && tek.Kesme < 0 && !(i > 0 && tek.BuyukHarfle))
                continue;

            for (int j = i; j <= son; j++)
                kelimeler[j].Yer = SahipYeri;
            sonuc.Add(string.Join(" ", yazimlar));
            i = son;
        }

        // Kayıtlı olmayan kişi: "Hasan Bey", "Hasan Kaya Bey'in".
        for (int i = 0; i < kelimeler.Count; i++)
        {
            var k = kelimeler[i];
            if (k.Yer is not null || k.YerTutucu || k.Biliniyor || !k.Harf)
                continue;
            if (i + 1 >= kelimeler.Count || !kelimeler[i + 1].Hitap)
                continue;
            int bas = i;
            while (bas > 0 && kelimeler[bas - 1] is { Yer: null, YerTutucu: false, Harf: true, Biliniyor: false })
                bas--;
            for (int j = bas; j <= i; j++)
                kelimeler[j].Yer = SahipYeri;
            sonuc.Add(string.Join(" ", kelimeler[bas..(i + 1)].Select(x => x.Govde)));
            kayitsizKisi = true;
        }
        return sonuc.Distinct().ToList();
    }

    private static List<string> HastalariBul(List<Kelime> kelimeler, IEnumerable<string> hastaAdlari)
    {
        var adlar = hastaAdlari.GroupBy(AramaMetni.Sade).ToDictionary(g => g.Key, g => g.First());
        var sonuc = new List<string>();
        for (int i = 0; i < kelimeler.Count; i++)
        {
            var k = kelimeler[i];
            if (k.Yer is not null || k.YerTutucu || !k.Harf || (k.Biliniyor && k.Kesme < 0 && !(i > 0 && k.BuyukHarfle)))
                continue;
            var kok = (k.Kesme >= 0 ? AramaMetni.AdKokleri(k.Govde).Take(1) : AramaMetni.AdKokleri(k.Govde)).FirstOrDefault(adlar.ContainsKey);
            if (kok is null)
                continue;
            k.Yer = HastaYeri;
            sonuc.Add(adlar[kok]);
        }
        return sonuc.Distinct().ToList();
    }
}
