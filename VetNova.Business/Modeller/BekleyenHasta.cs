using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Muayene ekranındaki "Bekleyen hastalar" listesinin bir satırı: bugünkü açık randevu ya da açık acil muayene.</summary>
public class BekleyenHasta
{
    /// <summary>Randevulu hastada dolu, acil muayenede null.</summary>
    public int? RandevuId { get; init; }

    /// <summary>Acil muayenede dolu; randevulu hastanın muayenesi randevusundan bulunur.</summary>
    public int? AcilMuayeneId { get; init; }

    public DateTime Saat { get; init; }
    public string HastaAdi { get; init; } = string.Empty;
    public HayvanTuru HastaTuru { get; init; }
    public string SahipAdi { get; init; } = string.Empty;
    public string Neden { get; init; } = string.Empty;
    public string HekimAdi { get; init; } = string.Empty;

    /// <summary>Randevunun durumu; acil muayenede null.</summary>
    public RandevuDurumu? Durum { get; init; }

    public string DurumAdi => Durum?.GorunenAd() ?? "Acil";

    /// <summary>Muayenesi başlamış mı (acil muayene her zaman başlamıştır).</summary>
    public bool Muayenede => Durum is null or RandevuDurumu.Muayenede;
}
