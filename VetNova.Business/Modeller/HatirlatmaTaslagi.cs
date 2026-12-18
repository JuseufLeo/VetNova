using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Bir sahibe gönderilmek üzere hazırlanmış aşı hatırlatması (henüz kaydedilmedi).
/// Telefon ve e-posta yalnızca ekranda "nereye gönderilecek" bilgisi içindir; yapay zekaya gönderilmez.
/// </summary>
public class HatirlatmaTaslagi
{
    public int SahipId { get; init; }
    public string SahipAdi { get; init; } = string.Empty;
    public string? Telefon { get; init; }
    public string? Eposta { get; init; }

    /// <summary>Bu mesajın hatırlattığı aşılar (aynı sahibin bir veya birden fazla hayvanı).</summary>
    public List<AsiKaydi> AsiKayitlari { get; init; } = new();

    /// <summary>Listede zamanı geçmiş aşı var mı (ekranda kırmızı gösterilir).</summary>
    public bool GecikmisVar { get; init; }

    /// <summary>Mesaj metni. Hekim göndermeden önce düzenleyebilir.</summary>
    public string Metin { get; set; } = string.Empty;

    /// <summary>true: yapay zeka yazdı. false: yapay zeka çalışmadığı için hazır şablon kullanıldı.</summary>
    public bool YapayZekaIleHazirlandi { get; init; }

    /// <summary>Yapay zeka yazdıysa kaynağı: "Yerel yapay zeka" ya da "Gemini (yedek)".</summary>
    public string? Kaynak { get; init; }

    /// <summary>Şablon kullanıldıysa nedeni (ör. "Ollama'ya ulaşılamadı").</summary>
    public string? SablonNedeni { get; init; }
}
