namespace VetNova.Entities;

/// <summary>Klinikte çalışan veteriner hekim.</summary>
public class Veteriner : Kisi
{
    private string? _uzmanlik;

    public string? Uzmanlik
    {
        get => _uzmanlik;
        set => _uzmanlik = Dogrula.Istege(value);
    }

    public List<Randevu> Randevular { get; set; } = new();

    public List<Muayene> Muayeneler { get; set; } = new();

    public List<AsiKaydi> AsiKayitlari { get; set; } = new();

    /// <summary>Veteriner ekranda unvanıyla görünür: "Dr. Ahmet Kaya".</summary>
    public override string GosterimAdi() => $"Dr. {AdSoyad}";
}
