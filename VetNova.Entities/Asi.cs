namespace VetNova.Entities;

/// <summary>Aşı tanımı (ör. Kuduz, 365 günde bir tekrarlanır).</summary>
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

    public List<AsiKaydi> AsiKayitlari { get; set; } = new();

    /// <summary>Uygulama tarihine tekrar süresini ekleyerek bir sonraki aşı tarihini bulur.</summary>
    public DateTime SonrakiTarihHesapla(DateTime uygulamaTarihi) => uygulamaTarihi.Date.AddDays(TekrarGun);

    public override string ToString() => Ad;
}
