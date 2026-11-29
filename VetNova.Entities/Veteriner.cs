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

    /// <summary>Veteriner ekranda unvanıyla görünür: "Dr. Ahmet Kaya".</summary>
    public override string GosterimAdi() => $"Dr. {AdSoyad}";
}
