namespace VetNova.Entities;

/// <summary>
/// Düzenli tekrarlanan koruyucu uygulama tanımı: aşı (ör. Kuduz, 365 günde bir) ya da
/// aşı olmayan ilaç uygulaması (ör. İç parazit uygulaması, 90 günde bir).
/// </summary>
public class Asi : BaseEntity
{
    private string _ad = string.Empty;
    private int _tekrarGun = 365;

    public string Ad
    {
        get => _ad;
        set => _ad = Dogrula.Zorunlu(value, "Aşı adı");
    }

    /// <summary>Aşının kaç günde bir tekrarlanacağı.</summary>
    public int TekrarGun
    {
        get => _tekrarGun;
        set => _tekrarGun = Dogrula.EnAz(value, 1, "Tekrar süresi (gün)");
    }

    /// <summary>
    /// true: aşı değil, ilaç uygulaması (iç/dış parazit gibi). Mesajlarda "aşı" yerine "uygulama" denir.
    /// </summary>
    public bool ParazitUygulamasi { get; set; }

    /// <summary>Mesajlarda kullanılacak tür adı: "aşı" ya da "uygulama".</summary>
    public string TurAdi => ParazitUygulamasi ? "uygulama" : "aşı";

    public List<AsiKaydi> AsiKayitlari { get; set; } = new();

    /// <summary>Uygulama tarihine tekrar süresini ekleyerek bir sonraki aşı tarihini bulur.</summary>
    public DateTime SonrakiTarihHesapla(DateTime uygulamaTarihi) => uygulamaTarihi.Date.AddDays(TekrarGun);

    public override string ToString() => Ad;
}
