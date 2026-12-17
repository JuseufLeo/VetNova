namespace VetNova.Business;

/// <summary>
/// Muayene ekranında hekimin doldurduğu alanlar. Ekran bu nesneyi doldurur, MuayeneServisi.FormuKaydet kaydeder.
/// Vital değerlerin hepsi boş bırakılabilir (ör. kuşta nabız ölçülmeyebilir).
/// </summary>
public record MuayeneFormu
{
    public int VeterinerId { get; init; }
    public string? Sikayet { get; init; }
    public string? HekimNotu { get; init; }
    public string? Tani { get; init; }
    public string? Tedavi { get; init; }
    public decimal? Kilo { get; init; }
    public decimal? Ates { get; init; }
    public int? Nabiz { get; init; }
    public int? Solunum { get; init; }
}
