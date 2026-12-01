namespace VetNova.Entities;

/// <summary>Bir hayvana yapılmış bir aşı. "Aşısı yaklaşan" uyarıları bu kayıtlardan çıkar.</summary>
public class AsiKaydi : BaseEntity
{
    private DateTime _uygulamaTarihi = DateTime.Today;
    private DateTime? _sonrakiTarih;

    public int HayvanId { get; set; }
    public Hayvan Hayvan { get; set; } = null!;

    public int AsiId { get; set; }
    public Asi Asi { get; set; } = null!;

    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;

    public DateTime UygulamaTarihi
    {
        get => _uygulamaTarihi;
        set => _uygulamaTarihi = Dogrula.GelecekteOlamaz(value, "Uygulama tarihi")!.Value;
    }

    /// <summary>Bir sonraki aşı tarihi. Uygulama tarihinden sonra olmalıdır.</summary>
    public DateTime? SonrakiTarih
    {
        get => _sonrakiTarih;
        set
        {
            if (value is not null && value.Value.Date <= UygulamaTarihi.Date)
                throw new GecersizVeriException("Sonraki tarih", "Sonraki aşı tarihi uygulama tarihinden sonra olmalıdır.");
            _sonrakiTarih = value;
        }
    }

    /// <summary>Sonraki tarihi aşının tekrar süresine göre otomatik doldurur.</summary>
    public void SonrakiTarihiHesapla()
    {
        if (Asi is null)
            throw new GecersizVeriException("Aşı", "Sonraki tarihi hesaplamak için önce aşı seçilmelidir.");
        SonrakiTarih = Asi.SonrakiTarihHesapla(UygulamaTarihi);
    }

    /// <summary>Bu aşı için sahibe gönderilmiş hatırlatmalar.</summary>
    public List<Hatirlatma> Hatirlatmalar { get; set; } = new();

    /// <summary>Sonraki aşının tarihi geçti mi?</summary>
    public bool GecikmisMi(DateTime? bugun = null)
        => SonrakiTarih is not null && SonrakiTarih.Value.Date < (bugun ?? DateTime.Today).Date;

    /// <summary>Sonraki aşıya belirtilen gün sayısından az mı kaldı? (Ana ekrandaki uyarı kartı için.)</summary>
    public bool YaklasiyorMu(int gunIcinde = 30, DateTime? bugun = null)
    {
        if (SonrakiTarih is null)
            return false;
        var gun = (bugun ?? DateTime.Today).Date;
        return SonrakiTarih.Value.Date >= gun && SonrakiTarih.Value.Date <= gun.AddDays(gunIcinde);
    }
}
