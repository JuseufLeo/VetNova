namespace VetNova.Entities;

/// <summary>Takvimdeki bir randevu. Gerçekleşince en fazla bir muayeneye bağlanır.</summary>
public class Randevu : BaseEntity
{
    private int _sureDakika = 30;
    private string? _neden;

    public int HayvanId { get; set; }
    public Hayvan Hayvan { get; set; } = null!;

    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;

    /// <summary>Randevunun başlangıç tarihi ve saati.</summary>
    public DateTime Tarih { get; set; }

    public int SureDakika
    {
        get => _sureDakika;
        set => _sureDakika = Dogrula.EnAz(value, 5, "Randevu süresi (dakika)");
    }

    public RandevuTuru Tur { get; set; } = RandevuTuru.Muayene;

    public string? Neden
    {
        get => _neden;
        set => _neden = Dogrula.Istege(value);
    }

    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    /// <summary>Bu randevudan doğan muayene (henüz yapılmadıysa boş).</summary>
    public Muayene? Muayene { get; set; }

    /// <summary>Randevunun bitiş saati; takvimde kutunun boyunu belirler.</summary>
    public DateTime BitisZamani => Tarih.AddMinutes(SureDakika);
}
