namespace VetNova.Business;

/// <summary>Veterinerler ekranındaki bir satır: iletişim bilgileri ve adının geçtiği kayıt sayıları.</summary>
public class VeterinerListesiSatiri
{
    public int Id { get; init; }

    /// <summary>Unvanıyla birlikte: "Dr. Ahmet Kaya".</summary>
    public string Ad { get; init; } = string.Empty;

    public string? Telefon { get; init; }
    public string? Eposta { get; init; }
    public string? Uzmanlik { get; init; }
    public int RandevuSayisi { get; init; }
    public int MuayeneSayisi { get; init; }
    public int AsiKaydiSayisi { get; init; }

    /// <summary>Adı bir randevu, muayene veya aşı kaydında geçen hekim silinemez (VeterinerServisi kuralı).</summary>
    public bool Silinebilir => RandevuSayisi + MuayeneSayisi + AsiKaydiSayisi == 0;
}
