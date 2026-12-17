using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Ana ekrandaki kartlar, "Bugünün akışı" tablosu ve haftalık grafik için gereken bilgiler.</summary>
public class PanoOzeti
{
    /// <summary>Büyük mor kart: gelmiş ve bekleyen ilk hasta; yoksa sıradaki bekleyen randevu.</summary>
    public Randevu? SiradakiHasta { get; init; }

    public List<Randevu> BugununAkisi { get; init; } = new();

    public int BugunkuRandevuSayisi { get; init; }

    /// <summary>Bugün tamamlanan randevular ("3/12 tamamlandı").</summary>
    public int TamamlananRandevuSayisi { get; init; }

    /// <summary>Bu ay kaydedilen yeni hastalar ("Bu ay +6 yeni").</summary>
    public int BuAyYeniHastaSayisi { get; init; }

    /// <summary>Bir önceki 7 günde muayene edilen hasta sayısı.</summary>
    public int GecenHaftaHastaSayisi { get; init; }

    /// <summary>Son 7 günün geçen haftaya göre yüzde değişimi; geçen hafta hiç hasta yoksa null.</summary>
    public int? HaftalikDegisimYuzdesi { get; init; }
    public int AsisiYaklasanSayisi { get; init; }
    public int AsisiGecikmisSayisi { get; init; }
    public int BekleyenOdemeSayisi { get; init; }
    public decimal BekleyenOdemeTutari { get; init; }
    public int KayitliHastaSayisi { get; init; }

    /// <summary>Son 7 günün her biri için muayene edilen hasta sayısı (gün → sayı).</summary>
    public Dictionary<DateTime, int> HaftalikHastaSayisi { get; init; } = new();
}
