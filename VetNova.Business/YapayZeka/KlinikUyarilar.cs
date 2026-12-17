using System.Globalization;
using System.Text.RegularExpressions;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Hayati uyarıları yapay zekaya bırakmadan, kesin kurallarla bulur:
/// alerji–ilaç çakışması ve tekrarlayan şikayet. Yapay zeka çalışmasa bile (internet yok, model kapalı) sonuç verir.
/// </summary>
public static class KlinikUyarilar
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    /// <summary>
    /// İlaç grupları: anahtar alerjinin adı, değer o gruba giren ilaçların adlarında geçen kelimeler.
    /// Örn. "penisilin" alerjisi olan hayvana amoksisilin verilmesi de çakışmadır.
    /// </summary>
    private static readonly Dictionary<string, string[]> IlacGruplari = new()
    {
        ["penisilin"] = ["penisilin", "amoksisilin", "amoksilin", "ampisilin", "kloksasilin", "benzatin"],
        ["sefalosporin"] = ["sefaleksin", "sefazolin", "seftriakson", "sefovesin", "sefpodoksim"],
        ["sülfonamid"] = ["sülfa", "sulfa", "sülfametoksazol", "sulfadiazin", "trimetoprim"],
        ["tetrasiklin"] = ["tetrasiklin", "doksisiklin", "oksitetrasiklin"],
        ["nsaid"] = ["karprofen", "meloksikam", "robenakoksib", "firokoksib", "ketoprofen"],
    };

    /// <summary>Şikayet kavramları: anahtar ekranda görünecek ad, değer metinde aranacak kelime kökleri.</summary>
    private static readonly Dictionary<string, string[]> SikayetKavramlari = new()
    {
        ["topallama"] = ["topall", "aksa", "basamıyor", "basmıyor"],
        ["kusma"] = ["kusma", "kusuyor", "kustu"],
        ["mide sorunu"] = ["mide", "gastrit"],
        ["ishal"] = ["ishal"],
        ["iştahsızlık"] = ["iştahsız", "yem yemiyor", "mama yemiyor"],
        ["kaşıntı"] = ["kaşıntı", "kaşınıyor"],
        ["öksürük"] = ["öksürük", "öksürüyor"],
        ["göz sorunu"] = ["göz"],
        ["kulak sorunu"] = ["kulak"],
        ["tüy dökülmesi"] = ["tüy dökül"],
        ["solunum sıkıntısı"] = ["hırıltı", "nefes darlığı", "solunum güçlüğü"],
        ["idrar sorunu"] = ["idrar"],
    };

    private static readonly string[] Bacaklar = ["sol arka", "sağ arka", "sol ön", "sağ ön"];

    // "penisilin alerjisi var" gibi ifadeler ilacın verildiği anlamına gelmez; aramadan önce çıkarılır.
    private static readonly Regex AlerjiIfadesi = new(@"[\p{L}-]+\s+alerji\p{L}*", RegexOptions.Compiled);

    /// <summary>Muayene için tüm kural uyarıları: önce alerji, sonra tekrarlayan şikayet.</summary>
    public static List<KlinikUyari> Hepsi(Muayene muayene, IEnumerable<Muayene> gecmisMuayeneler)
    {
        var ilaclar = muayene.Kalemler
            .Where(k => k.Hizmet is Ilac)
            .Select(k => (Kaynak: $"\"{k.Hizmet.Ad}\"", Metin: k.Hizmet.Ad))
            .Append((Kaynak: "hekim notu", Metin: muayene.HekimNotu ?? string.Empty))
            .Append((Kaynak: "tedavi", Metin: muayene.Tedavi ?? string.Empty));

        return AlerjiCakismalari(muayene.Hayvan, ilaclar)
            .Concat(TekrarlayanSikayetler(muayene, gecmisMuayeneler))
            .ToList();
    }

    /// <summary>Hayvanın alerjileriyle verilen ilaçları karşılaştırır.</summary>
    public static List<KlinikUyari> AlerjiCakismalari(Hayvan hayvan, IEnumerable<(string Kaynak, string Metin)> ilacMetinleri)
    {
        var uyarilar = new List<KlinikUyari>();
        if (string.IsNullOrWhiteSpace(hayvan?.Alerjiler))
            return uyarilar;

        var metinler = ilacMetinleri
            .Where(m => !string.IsNullOrWhiteSpace(m.Metin))
            .Select(m => (m.Kaynak, Metin: AlerjiIfadesi.Replace(Kucult(m.Metin), " ")))
            .ToList();

        var alerjiler = hayvan.Alerjiler.Split([',', ';', '/', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var alerji in alerjiler)
        {
            var aranacaklar = AlerjininIlaclari(Kucult(alerji));
            foreach (var (kaynak, metin) in metinler)
            {
                var bulunan = aranacaklar.FirstOrDefault(metin.Contains);
                if (bulunan is null)
                    continue;

                uyarilar.Add(new KlinikUyari
                {
                    Tur = UyariTuru.AlerjiCakismasi,
                    KuralKaynakli = true,
                    Mesaj = $"Alerji uyarısı: {hayvan.Ad} için \"{alerji}\" alerjisi kayıtlı; {kaynak} içindeki " +
                            $"\"{bulunan}\" bu gruptan olabilir. Lütfen ilacı kontrol edin.",
                });
                break; // Aynı alerji için tek uyarı yeterli.
            }
        }
        return uyarilar;
    }

    /// <summary>Bugünkü şikayetin son bir yıldaki muayenelerde de geçip geçmediğine bakar.</summary>
    public static List<KlinikUyari> TekrarlayanSikayetler(Muayene muayene, IEnumerable<Muayene> gecmisMuayeneler, int gunGeriye = 365)
    {
        var uyarilar = new List<KlinikUyari>();
        var bugun = Kucult($"{muayene.Sikayet} {muayene.HekimNotu}");
        var bacak = Bacaklar.FirstOrDefault(bugun.Contains);

        foreach (var (eski, ortak) in BenzerZiyaretler(muayene, gecmisMuayeneler, gunGeriye))
        {
            var eskiMetin = Kucult($"{eski.Sikayet} {eski.HekimNotu} {eski.Tani}");
            var ayniBacak = bacak is not null && eskiMetin.Contains(bacak) ? $" ({bacak} bacak)" : string.Empty;
            var ayrinti = string.Join(" ", new[]
            {
                eski.Tani is null ? null : $"Tanı: {eski.Tani}.",
                eski.Tedavi is null ? null : $"Tedavi: {eski.Tedavi}.",
                eski.Sonuc is null ? null : $"Sonuç: {eski.Sonuc}",
            }.Where(p => p is not null));

            uyarilar.Add(new KlinikUyari
            {
                Tur = UyariTuru.TekrarlayanSikayet,
                KuralKaynakli = true,
                Mesaj = $"Tekrarlayan şikayet: {eski.Tarih:dd.MM.yyyy} tarihinde de {string.Join(", ", ortak)}{ayniBacak} kaydı var. {ayrinti}".Trim(),
            });
        }
        return uyarilar;
    }

    /// <summary>
    /// Bugünkü şikayetle ortak kavram (kusma, topallama...) içeren son bir yıldaki ziyaretler, yeniden eskiye.
    /// Muayene ekranındaki "Benzer şikayet" etiketli kartlar da buradan bulunur.
    /// </summary>
    public static List<(Muayene Ziyaret, List<string> OrtakKavramlar)> BenzerZiyaretler(
        Muayene muayene, IEnumerable<Muayene> gecmisMuayeneler, int gunGeriye = 365)
    {
        var bugun = Kucult($"{muayene.Sikayet} {muayene.HekimNotu}");
        var kavramlar = SikayetKavramlari.Keys.Where(k => KavramVarMi(bugun, k)).ToList();
        if (kavramlar.Count == 0)
            return new();

        return gecmisMuayeneler
            .Where(m => m.Id != muayene.Id && m.Tarih < muayene.Tarih && m.Tarih >= muayene.Tarih.AddDays(-gunGeriye))
            .OrderByDescending(m => m.Tarih)
            .Select(m => (Ziyaret: m, Ortak: kavramlar.Where(k => KavramVarMi(Kucult($"{m.Sikayet} {m.HekimNotu} {m.Tani}"), k)).ToList()))
            .Where(x => x.Ortak.Count > 0)
            .ToList();
    }

    private static List<string> AlerjininIlaclari(string alerji)
    {
        var liste = new List<string> { alerji };
        foreach (var (grup, ilaclar) in IlacGruplari)
        {
            if (alerji.Contains(grup) || ilaclar.Any(alerji.Contains))
                liste.AddRange(ilaclar);
        }
        return liste.Distinct().ToList();
    }

    private static bool KavramVarMi(string metin, string kavram) => SikayetKavramlari[kavram].Any(metin.Contains);

    private static string Kucult(string? metin) => (metin ?? string.Empty).ToLower(Turkce);
}
