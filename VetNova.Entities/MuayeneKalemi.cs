namespace VetNova.Entities;

/// <summary>Bir muayenede yapılan tek bir işlem ya da verilen tek bir ilaç.</summary>
public class MuayeneKalemi : BaseEntity
{
    private int _adet = 1;
    private decimal _fiyat;
    private string? _doz;

    public int MuayeneId { get; set; }
    public Muayene Muayene { get; set; } = null!;

    public int HizmetId { get; set; }
    public Hizmet Hizmet { get; set; } = null!;

    /// <summary>İlaçlarda doz bilgisi (ör. "2x1, 5 gün"). İşlemlerde boş kalabilir.</summary>
    public string? Doz
    {
        get => _doz;
        set => _doz = Dogrula.Istege(value);
    }

    public int Adet
    {
        get => _adet;
        set => _adet = Dogrula.EnAz(value, 1, "Adet");
    }

    /// <summary>
    /// Bu kalemin o günkü toplam ücreti. Ayrıca saklanır; böylece fiyat listesi
    /// sonradan değişse bile eski muayenelerin tutarı değişmez.
    /// </summary>
    public decimal Fiyat
    {
        get => _fiyat;
        set => _fiyat = Dogrula.NegatifOlamaz(value, "Fiyat");
    }

    /// <summary>
    /// Fiyatı hizmetin güncel fiyatından yeniden hesaplar. Hizmet İlaç ise adetle çarpılır,
    /// İşlem ise sabit kalır; hangisinin çalışacağına nesnenin gerçek türü karar verir.
    /// </summary>
    public void FiyatiHesapla()
    {
        if (Hizmet is null)
            throw new GecersizVeriException("Hizmet", "Fiyat hesaplamak için önce bir hizmet seçilmelidir.");
        Fiyat = Hizmet.FiyatHesapla(Adet);
    }
}
