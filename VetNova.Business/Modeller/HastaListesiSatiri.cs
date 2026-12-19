using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Hastalar listesindeki bir satır: yalnızca listede gösterilen ve aranan bilgiler.
/// Tüm muayene geçmişini yüklemek yerine sayılar veritabanında hesaplanır (liste hızlı açılır).
/// </summary>
public class HastaListesiSatiri
{
    public int Id { get; init; }
    public string Ad { get; init; } = string.Empty;
    public HayvanTuru Tur { get; init; }
    public string? Irk { get; init; }
    public Cinsiyet Cinsiyet { get; init; }
    public DateTime? DogumTarihi { get; init; }
    public string? MikrocipNo { get; init; }
    public string? Alerjiler { get; init; }
    public int SahipId { get; init; }
    public string SahipAdi { get; init; } = string.Empty;
    public string? SahipTelefon { get; init; }
    public DateTime? SonZiyaret { get; init; }
    public int ZiyaretSayisi { get; init; }

    /// <summary>Akıllı aramada hastanın neden listede olduğu ("09.11.2026 · 3 kez kusma"); normal listede boştur.</summary>
    public string? EslesenKayit { get; set; }

    public string TurAdi => Tur.GorunenAd();

    /// <summary>"Golden Retriever" ya da ırk boşsa türün adı.</summary>
    public string IrkVeyaTur => string.IsNullOrWhiteSpace(Irk) ? TurAdi : Irk;

    /// <summary>Doğum tarihi boşsa "Bilinmiyor" (Hayvan.YasMetni ile aynı kural).</summary>
    public string YasMetni => Hayvan.YasMetniHesapla(DogumTarihi);

    public bool AlerjisiVar => !string.IsNullOrWhiteSpace(Alerjiler);
}
