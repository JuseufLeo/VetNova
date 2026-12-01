namespace VetNova.Entities;

/// <summary>Hayvan sahibi. Bir sahibin birden fazla hayvanı olabilir (1–N).</summary>
public class Sahip : Kisi
{
    private string? _adres;

    public string? Adres
    {
        get => _adres;
        set => _adres = Dogrula.Istege(value);
    }

    public List<Hayvan> Hayvanlar { get; set; } = new();

    /// <summary>Bu sahibe gönderilmiş aşı hatırlatmaları.</summary>
    public List<Hatirlatma> Hatirlatmalar { get; set; } = new();

    /// <summary>Sahip ekranda sadece adıyla görünür: "Zeynep Arslan".</summary>
    public override string GosterimAdi() => AdSoyad;
}
