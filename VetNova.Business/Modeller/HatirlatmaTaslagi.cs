using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Bir sahip için yazılmış aşı hatırlatması taslağı (onaylanınca kaydedilir).
/// Telefon ve e-posta yalnızca ekranda iletişim bilgisi olarak gösterilir; yapay zekaya gönderilmez.
/// </summary>
public class HatirlatmaTaslagi
{
    private string _metin = string.Empty;
    private string? _ilkMetin; // Yapay zekanın (ya da şablonun) yazdığı, henüz dokunulmamış metin

    /// <summary>
    /// "Hatırlatma hazırla" denildiğinde listede seçili olan aşı kaydı (toplu hazırlamada null). Cevap gelene kadar
    /// başka satır seçildiyse ekran bu numaraya bakar ve mesajı yanlış hastada göstermez.
    /// </summary>
    public int? SecilenAsiKaydiId { get; init; }

    public int SahipId { get; init; }
    public string SahipAdi { get; init; } = string.Empty;
    public string? Telefon { get; init; }
    public string? Eposta { get; init; }

    /// <summary>Bu mesajın hatırlattığı aşılar (aynı sahibin bir veya birden fazla hayvanı).</summary>
    public List<AsiKaydi> AsiKayitlari { get; init; } = new();

    /// <summary>Mesajın kapsadığı hayvanlar ve aşıları, hayvan başına bir satır: "Mia: Karma aşı (kedi) (5 gün gecikti)".</summary>
    public List<string> Kapsam { get; init; } = new();

    /// <summary>Kapsanan aşılardan biri için bu dönemde daha önce hatırlatma hazırlandıysa tarihi (ekranda uyarı için).</summary>
    public DateTime? OncekiHazirlanmaTarihi { get; init; }

    /// <summary>Listede zamanı geçmiş aşı var mı (ekranda kırmızı gösterilir).</summary>
    public bool GecikmisVar { get; init; }

    /// <summary>Mesaj metni. Kullanıcı onaylamadan önce düzenleyebilir.</summary>
    public string Metin
    {
        get => _metin;
        set
        {
            _metin = value;
            _ilkMetin ??= value;
        }
    }

    /// <summary>true: yapay zeka yazdı. false: yapay zeka çalışmadığı için hazır şablon kullanıldı.</summary>
    public bool YapayZekaIleHazirlandi { get; init; }

    /// <summary>Yapay zeka yazdıysa kaynağı: "Yerel yapay zeka" ya da "Gemini (yedek)".</summary>
    public string? Kaynak { get; init; }

    /// <summary>Panelde küçük yazıyla görünen kaynak; yapay zeka cevap vermediyse "Hazır şablon".</summary>
    public string KaynakMetni => Kaynak ?? "Hazır şablon";

    /// <summary>Şablon kullanıldıysa nedeni (ör. "Ollama'ya ulaşılamadı").</summary>
    public string? SablonNedeni { get; init; }

    // ----- Onay durumu (AsiHatirlatmaServisi.Onayla doldurur) -----

    /// <summary>Onaylanınca oluşan kaydın numarası. Metin değişip yeniden onaylanırsa aynı kayıt güncellenir.</summary>
    public int? KayitId { get; internal set; }

    /// <summary>Son onayın tarihi.</summary>
    public DateTime? OnayTarihi { get; internal set; }

    internal string? OnaylananMetin { get; set; }

    /// <summary>
    /// Şu anki metin onaylı mı? "Kopyala" yalnızca true iken açıktır; onaydan sonra metin değişirse false olur.
    /// Satır sonu biçimi (\n ya da metin kutusunun \r\n'i) değişiklik sayılmaz.
    /// </summary>
    public bool Onayli => KayitId is not null && OnaylananMetin == SatirSonlariniEsitle(Metin);

    /// <summary>
    /// Kullanıcının yazdığı ama onaylamadığı bir değişiklik var mı? Metin, en son onaylanan halinden (hiç onaylanmadıysa
    /// yapay zekanın yazdığı halinden) farklıysa true. Ekran bu metni silmeden ve uygulama kapanmadan önce sorar.
    /// </summary>
    public bool OnaysizDegisiklikVar
        => SatirSonlariniEsitle(Metin) != (OnaylananMetin ?? SatirSonlariniEsitle(_ilkMetin));

    /// <summary>Kaydedilecek metnin uzunluğu (baştaki ve sondaki boşluklar sayılmaz); ekrandaki "312 / 2000" sayacı.</summary>
    public int MetinUzunlugu => (Metin ?? string.Empty).Trim().Length;

    /// <summary>Metin bu haliyle onaylanabilir mi? Boş ya da sınırı aşan metin onaylanamaz.</summary>
    public bool OnaylanabilirMi => MetinUzunlugu is > 0 and <= Hatirlatma.EnFazlaMetin;

    internal static string SatirSonlariniEsitle(string? metin) => (metin ?? string.Empty).Replace("\r\n", "\n");
}
