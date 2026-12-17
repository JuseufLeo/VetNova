namespace VetNova.Business;

/// <summary>Sahipler listesindeki bir satır: iletişim bilgileri ve hayvanlarının adları.</summary>
public class SahipListesiSatiri
{
    public int Id { get; init; }
    public string AdSoyad { get; init; } = string.Empty;
    public string? Telefon { get; init; }
    public string? Eposta { get; init; }
    public string? Adres { get; init; }
    public DateTime OlusturmaTarihi { get; init; }
    public List<string> HayvanAdlari { get; init; } = new();

    public int HayvanSayisi => HayvanAdlari.Count;

    /// <summary>"Duman, Pamuk" ya da hiç hayvanı yoksa "—".</summary>
    public string HayvanlarMetni => HayvanSayisi == 0 ? "—" : string.Join(", ", HayvanAdlari);

    /// <summary>Hayvanı olan sahip silinemez (SahipServisi kuralı); arayüz Sil düğmesini buna göre açar.</summary>
    public bool Silinebilir => HayvanSayisi == 0;
}
