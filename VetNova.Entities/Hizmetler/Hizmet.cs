namespace VetNova.Entities;

/// <summary>
/// Kliniğin fiyat listesindeki bir kalem. Soyut sınıftır: ya bir İlaç ya da bir İşlem olur.
/// Fiyatın nasıl hesaplanacağına her alt sınıf kendisi karar verir (çok biçimlilik).
/// Veritabanında iki tür tek tabloda (Hizmetler) tutulur; hangisi olduğunu EF Core ayırt eder.
/// </summary>
public abstract class Hizmet : BaseEntity
{
    private string _ad = string.Empty;
    private decimal _birimFiyat;

    public string Ad
    {
        get => _ad;
        set => _ad = Dogrula.Zorunlu(value, "Hizmet adı");
    }

    public decimal BirimFiyat
    {
        get => _birimFiyat;
        set => _birimFiyat = Dogrula.NegatifOlamaz(value, "Birim fiyat");
    }

    /// <summary>Bu hizmetin kullanıldığı muayene kalemleri.</summary>
    public List<MuayeneKalemi> MuayeneKalemleri { get; set; } = new();

    /// <summary>Ekranda görünecek tür adı: "İlaç" ya da "İşlem".</summary>
    public abstract string TurAdi { get; }

    /// <summary>Ücretin nasıl hesaplandığının kısa açıklaması: "Adetle çarpılır" ya da "Sabit ücret".</summary>
    public abstract string UcretSekli { get; }

    /// <summary>Verilen adet için toplam ücreti hesaplar.</summary>
    public abstract decimal FiyatHesapla(int adet);

    public override string ToString() => $"{Ad} ({TurAdi})";
}
