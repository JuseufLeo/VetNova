using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Faturalar ekranındaki listenin bir satırı (yalnızca okunur, hesaplanmış değerlerle).</summary>
public class FaturaListesiSatiri
{
    public int Id { get; init; }
    public string FaturaNo { get; init; } = string.Empty;
    public DateTime Tarih { get; init; }
    public string HastaAdi { get; init; } = string.Empty;
    public HayvanTuru HastaTuru { get; init; }
    public string SahipAdi { get; init; } = string.Empty;
    public decimal Toplam { get; init; }
    public decimal Odenen { get; init; }
    public decimal Kalan { get; init; }
    public FaturaDurumu Durum { get; init; }
    public string DurumAdi => Durum.GorunenAd();
}

/// <summary>Listedeki faturaların toplamı (Faturalar ekranının alt başlığı; İstatistikler ile aynı tutarı verir).</summary>
public record FaturaListeToplami(int Sayi, decimal Toplam, decimal Odenen)
{
    public static FaturaListeToplami Hesapla(IReadOnlyCollection<FaturaListesiSatiri> satirlar)
        => new(satirlar.Count, satirlar.Sum(s => s.Toplam), satirlar.Sum(s => s.Odenen));
}

/// <summary>Faturanın bir kalemi (işlem ya da ilaç), ekranda ve PDF'te gösterilmek üzere.</summary>
public class FaturaKalemi
{
    public string Ad { get; init; } = string.Empty;
    public string TurAdi { get; init; } = string.Empty;
    public string? Doz { get; init; }
    public int Adet { get; init; }

    /// <summary>İlaçta tek adedin fiyatı, işlemde işlemin sabit fiyatı.</summary>
    public decimal BirimFiyat { get; init; }
    public decimal Tutar { get; init; }
}

/// <summary>
/// Bir faturanın ekranda ve PDF'te gereken tüm bilgisi: fatura, hasta, sahip, hekim ve kalemler.
/// Tutarlar veritabanındaki faturadan gelir; arayüz hesap yapmaz, yalnızca gösterir.
/// </summary>
public class FaturaDetayi
{
    public int FaturaId { get; init; }
    public string FaturaNo { get; init; } = string.Empty;
    public DateTime Tarih { get; init; }
    public FaturaDurumu Durum { get; init; }
    public string DurumAdi => Durum.GorunenAd();
    public decimal Toplam { get; init; }
    public decimal Odenen { get; init; }
    public decimal Kalan { get; init; }

    /// <summary>Tamamı ödenmiş faturaya yeni ödeme alınamaz.</summary>
    public bool OdemeAlinabilir => Kalan > 0;

    public int MuayeneId { get; init; }
    public DateTime MuayeneTarihi { get; init; }
    public string? Sikayet { get; init; }
    public string HekimAdi { get; init; } = string.Empty;

    public string HastaAdi { get; init; } = string.Empty;
    public string HastaTuru { get; init; } = string.Empty;
    public string? Irk { get; init; }

    public string SahipAdi { get; init; } = string.Empty;
    public string? SahipTelefon { get; init; }
    public string? SahipAdres { get; init; }

    public List<FaturaKalemi> Kalemler { get; init; } = new();
}

/// <summary>Faturalar ekranındaki tarih filtresi seçenekleri.</summary>
public enum FaturaTarihAraligi
{
    Tumu,
    Bugun,
    Son7Gun,
    BuAy,
    Son3Ay,
    BuYil,
}
