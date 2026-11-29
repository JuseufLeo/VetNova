using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Bir randevunun hangi durumdan hangi duruma geçebileceğini tanımlar.
/// Kurallar bir Dictionary'de tutulur: anahtar mevcut durum, değer gidilebilecek durumlar.
/// </summary>
public static class RandevuDurumKurallari
{
    private static readonly Dictionary<RandevuDurumu, RandevuDurumu[]> IzinliGecisler = new()
    {
        [RandevuDurumu.Bekliyor] = [RandevuDurumu.Geldi, RandevuDurumu.Muayenede, RandevuDurumu.Iptal],
        [RandevuDurumu.Geldi] = [RandevuDurumu.Bekliyor, RandevuDurumu.Muayenede, RandevuDurumu.Iptal],
        [RandevuDurumu.Muayenede] = [RandevuDurumu.Tamamlandi],
        [RandevuDurumu.Tamamlandi] = [],
        [RandevuDurumu.Iptal] = [],
    };

    /// <summary>Bu durumdan sonra seçilebilecek durumlar (arayüzdeki menü için).</summary>
    public static IReadOnlyList<RandevuDurumu> SonrakiDurumlar(RandevuDurumu mevcut) => IzinliGecisler[mevcut];

    public static bool GecisMumkunMu(RandevuDurumu mevcut, RandevuDurumu yeni)
        => mevcut == yeni || IzinliGecisler[mevcut].Contains(yeni);

    public static void GecisiKontrolEt(RandevuDurumu mevcut, RandevuDurumu yeni)
    {
        if (!GecisMumkunMu(mevcut, yeni))
            throw new GecersizVeriException("Durum",
                $"Randevu \"{mevcut.GorunenAd()}\" durumundan \"{yeni.GorunenAd()}\" durumuna geçirilemez.");
    }
}
