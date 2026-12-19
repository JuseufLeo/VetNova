using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Aşılar ekranındaki listenin bir satırı: bir hayvanın bir aşısının en son kaydı.</summary>
public class AsiListesiSatiri
{
    public int AsiKaydiId { get; init; }
    public int HayvanId { get; init; }
    public int AsiId { get; init; }
    public string HastaAdi { get; init; } = string.Empty;
    public HayvanTuru HastaTuru { get; init; }
    public int SahipId { get; init; }
    public string SahipAdi { get; init; } = string.Empty;
    public string AsiAdi { get; init; } = string.Empty;
    public DateTime UygulamaTarihi { get; init; }
    public DateTime? SonrakiTarih { get; init; }

    /// <summary>Sonraki doza kalan gün; negatifse gecikmiş, tarih yoksa null.</summary>
    public int? KalanGun { get; init; }

    public AsiDurumu Durum { get; init; }
    public string DurumAdi => Durum.GorunenAd();

    /// <summary>Bu kayıt için en son hatırlatmanın hazırlandığı tarih; hiç hazırlanmadıysa null.</summary>
    public DateTime? SonHatirlatma { get; init; }
}

/// <summary>Aşılar ekranının verisi: süzülmüş satırlar ve üstteki sayılar.</summary>
public class AsiListesi
{
    public List<AsiListesiSatiri> Satirlar { get; init; } = new();

    /// <summary>Her durumdan kaç kayıt olduğu. Arama ve filtreden etkilenmez (klinikteki tüm aşılar).</summary>
    public Dictionary<AsiDurumu, int> Sayilar { get; init; } = new();
}
