namespace VetNova.Entities;

/// <summary>
/// Bir varlığa hatalı değer verildiğinde fırlatılan istisna.
/// Mesajı her zaman kullanıcıya doğrudan gösterilebilecek sade bir Türkçe cümledir.
/// </summary>
public class GecersizVeriException : Exception
{
    /// <summary>Hatanın hangi alanda olduğu (ör. "Kilo"). Arayüz bu alanı işaretleyebilir.</summary>
    public string? AlanAdi { get; }

    public GecersizVeriException(string mesaj)
        : base(mesaj)
    {
    }

    public GecersizVeriException(string alanAdi, string mesaj)
        : base(mesaj)
    {
        AlanAdi = alanAdi;
    }
}
