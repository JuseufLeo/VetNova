using System.Globalization;
using System.Text.RegularExpressions;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yapay zekaya (yerel Ollama ya da internetteki Gemini) gidecek metinden kişisel bilgileri çıkarır.
/// İstem şablonları sahip bilgisini zaten eklemez; ama hekimin serbest yazdığı alanlara (not, şikayet, tanı,
/// randevu nedeni...) sahibin adı, telefonu, e-postası, adresi veya mikroçip numarası yazılmış olabilir.
/// Gönderimden hemen önce bunlar yer tutucularla değiştirilir (ör. "[telefon]").
/// </summary>
/// <remarks>
/// İki katman: (1) o hastanın sahibine ait kayıtlı bilgiler (ad, soyad, telefon, e-posta, adres, mikroçip),
/// (2) kim olursa olsun her e-posta adresi, cep telefonu ve 15 haneli mikroçip numarası biçimi.
/// </remarks>
public sealed class KisiselBilgiMaskesi
{
    public const string AdYeri = "[sahip adı]";
    public const string TelefonYeri = "[telefon]";
    public const string EpostaYeri = "[e-posta]";
    public const string AdresYeri = "[adres]";
    public const string MikrocipYeri = "[mikroçip no]";

    private static readonly CultureInfo Turkce = new("tr-TR");
    private const RegexOptions Secenekler = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // Kim olursa olsun: e-posta, Türkiye cep telefonu (0555 000 20 01, +90 555..., 05550002001), 15 haneli mikroçip.
    private static readonly Regex HerEposta = new(@"[\w.+-]+@[\w-]+(\.[\w-]+)+", Secenekler);
    private static readonly Regex HerCepTelefonu = new(@"(?<!\d)(\+?90[\s.-]?)?\(?0?5\d{2}\)?[\s.-]?\d{3}[\s.-]?\d{2}[\s.-]?\d{2}(?!\d)", Secenekler);
    private static readonly Regex HerMikrocip = new(@"(?<!\d)\d{3}[\s-]?\d{3}[\s-]?\d{3}[\s-]?\d{3}[\s-]?\d{3}(?!\d)", Secenekler);

    private readonly List<(Regex Desen, string Yer)> _kurallar = new();

    /// <summary>Hiç sahip bilgisi olmadan da çalışır (yalnızca genel biçimler maskelenir).</summary>
    public static KisiselBilgiMaskesi Bos { get; } = new(Array.Empty<Sahip?>(), Array.Empty<Hayvan?>());

    public KisiselBilgiMaskesi(IEnumerable<Sahip?> sahipler, IEnumerable<Hayvan?> hayvanlar)
    {
        foreach (var sahip in sahipler.OfType<Sahip>().Distinct())
        {
            // Önce tam metinler (adres, e-posta, tam ad), sonra parçalar: uzun eşleşme parçalanmadan değişsin.
            Ekle(sahip.Adres, AdresYeri);
            Ekle(sahip.Eposta, EpostaYeri);
            Ekle(sahip.AdSoyad, AdYeri);
            foreach (var parca in AdParcalari(sahip.AdSoyad))
            {
                Ekle(parca, AdYeri);
                EkliAdiEkle(parca);
            }
            RakamDizisiEkle(sahip.Telefon, TelefonYeri, sonHane: 10);
        }
        foreach (var hayvan in hayvanlar.OfType<Hayvan>().Distinct())
            RakamDizisiEkle(hayvan.MikrocipNo, MikrocipYeri, sonHane: null);
    }

    /// <summary>Sahibin kayıtlı bilgileri ve genel kişisel bilgi biçimleri yer tutucularla değiştirilir.</summary>
    public string Uygula(string metin)
    {
        if (string.IsNullOrEmpty(metin))
            return metin;
        foreach (var (desen, yer) in _kurallar)
            metin = desen.Replace(metin, yer);
        metin = HerEposta.Replace(metin, EpostaYeri);
        metin = HerMikrocip.Replace(metin, MikrocipYeri);
        metin = HerCepTelefonu.Replace(metin, TelefonYeri);
        return metin;
    }

    /// <summary>Metni tam kelime olarak, büyük/küçük harf farkı gözetmeden (Türkçe I/İ dahil) arar.</summary>
    private void Ekle(string? deger, string yer)
    {
        if (string.IsNullOrWhiteSpace(deger))
            return;
        var parcalar = deger.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(HarfDeseni);
        // Kelimeler arasında bir ya da daha fazla boşluk olabilir; adın başı ve sonu kelime sınırında olmalı.
        var desen = $@"(?<![\p{{L}}\p{{N}}]){string.Join(@"\s+", parcalar)}(?![\p{{L}}\p{{N}}])";
        _kurallar.Add((new Regex(desen, Secenekler), yer));
    }

    /// <summary>
    /// Adın kesmesiz ekli hali: "Zeynebin", "Ahmede", "Yıldızdan". Kısa adlar ("Can" → "canı") ve günlük kelime olan
    /// soyadları ("Ateş" → "ateşi") tıbbi metni bozmasın diye yalnızca eksiz maskelenir.
    /// </summary>
    private void EkliAdiEkle(string parca)
    {
        if (parca.Length < 4 || AramaSozlugu.Biliniyor(TurkceMetin.Kucult(parca)))
            return;
        var sonHarf = char.ToLower(parca[^1], Turkce) switch { 'p' => "[pPbB]", 'ç' => "[çÇcC]", 't' => "[tTdD]", 'k' => "[kKğĞ]", _ => HarfDeseni(parca[^1..]) };
        const string ek = "(?:l[ae]r)?(?:n?[ıiuü]n|[yn]?[ıiuü]|[yn]?[ae]|[dt][ae]n?|y?l[ae])";
        _kurallar.Add((new Regex($@"(?<![\p{{L}}\p{{N}}]){HarfDeseni(parca[..^1])}{sonHarf}{ek}(?![\p{{L}}\p{{N}}])", Secenekler), AdYeri));
    }

    /// <summary>Telefon/mikroçip: rakamlar arasında boşluk, tire, parantez olabilir ("0555 000 20 01" = "05550002001").</summary>
    private void RakamDizisiEkle(string? deger, string yer, int? sonHane)
    {
        var rakamlar = new string((deger ?? string.Empty).Where(char.IsDigit).ToArray());
        if (sonHane is { } n && rakamlar.Length > n)
            rakamlar = rakamlar[^n..]; // Telefonun başındaki 0 / +90 yazılmasa da yakalansın
        if (rakamlar.Length < 7)
            return; // Çok kısa: yanlışlıkla ilaç dozu gibi sayıları silmesin
        // Önek isteğe bağlı: "+90 ", "0", "(0"; rakamlar arasında boşluk, tire, nokta veya parantez olabilir.
        var desen = $@"(?<!\d)(?:\+?90[\s.-]*)?\(?(?:0[\s().-]*)?{string.Join(@"[\s().-]*", rakamlar.ToCharArray())}(?!\d)";
        _kurallar.Add((new Regex(desen, Secenekler), yer));
    }

    /// <summary>Ad ve soyad parçaları (3 harften kısa olanlar atlanır; "Ak" gibi parçalar başka kelimelere karışmasın).</summary>
    private static IEnumerable<string> AdParcalari(string? adSoyad)
        => (adSoyad ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(p => p.Length >= 3);

    /// <summary>
    /// Türkçe büyük/küçük harf için her harfin iki halini de kabul eden desen (ör. "ı" ↔ "I", "i" ↔ "İ").
    /// .NET'in IgnoreCase seçeneği Türkçe I/İ eşleşmesini her zaman doğru yapmaz.
    /// </summary>
    private static string HarfDeseni(string kelime)
        => string.Concat(kelime.Select(h =>
        {
            var kucuk = char.ToLower(h, Turkce);
            var buyuk = char.ToUpper(h, Turkce);
            return kucuk == buyuk ? Regex.Escape(h.ToString()) : $"[{Regex.Escape(kucuk.ToString())}{Regex.Escape(buyuk.ToString())}]";
        }));
}
