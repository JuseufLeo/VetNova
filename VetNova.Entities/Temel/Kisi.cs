namespace VetNova.Entities;

/// <summary>
/// Sahip ve Veteriner'in ortak özelliklerini taşıyan soyut sınıf.
/// Her alt sınıf kendini ekranda nasıl göstereceğine kendisi karar verir (GosterimAdi).
/// </summary>
public abstract class Kisi : BaseEntity
{
    private string _adSoyad = string.Empty;
    private string? _telefon;
    private string? _eposta;

    public string AdSoyad
    {
        get => _adSoyad;
        set => _adSoyad = Dogrula.Zorunlu(value, "Ad soyad");
    }

    public string? Telefon
    {
        get => _telefon;
        set => _telefon = Dogrula.Istege(value);
    }

    public string? Eposta
    {
        get => _eposta;
        set => _eposta = Dogrula.Eposta(value);
    }

    /// <summary>Kişinin ekranda görünecek adı. Her alt sınıf farklı uygular (çok biçimlilik).</summary>
    public abstract string GosterimAdi();

    public override string ToString() => GosterimAdi();
}
