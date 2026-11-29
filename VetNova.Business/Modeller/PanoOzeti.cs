using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Ana ekrandaki kartlar, "Bugünün akışı" tablosu ve haftalık grafik için gereken bilgiler.</summary>
public class PanoOzeti
{
    /// <summary>Büyük mor kart: gelmiş ve bekleyen ilk hasta; yoksa sıradaki bekleyen randevu.</summary>
    public Randevu? SiradakiHasta { get; init; }

    public List<Randevu> BugununAkisi { get; init; } = new();

    public int BugunkuRandevuSayisi { get; init; }
    public int AsisiYaklasanSayisi { get; init; }
    public int AsisiGecikmisSayisi { get; init; }
    public int BekleyenOdemeSayisi { get; init; }
    public decimal BekleyenOdemeTutari { get; init; }
    public int KayitliHastaSayisi { get; init; }

    /// <summary>Son 7 günün her biri için muayene edilen hasta sayısı (gün → sayı).</summary>
    public Dictionary<DateTime, int> HaftalikHastaSayisi { get; init; } = new();
}
