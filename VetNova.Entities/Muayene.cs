namespace VetNova.Entities;

/// <summary>
/// Projenin kalbi: bir hayvanın bir ziyaretteki muayene kaydı.
/// Randevuya bağlı olabilir ya da randevusuz (acil) yapılabilir.
/// </summary>
public class Muayene : BaseEntity
{
    private decimal? _kilo;
    private decimal? _ates;
    private int? _nabiz;
    private int? _solunum;

    public int HayvanId { get; set; }
    public Hayvan Hayvan { get; set; } = null!;

    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;

    /// <summary>Acil (randevusuz) muayenede boştur.</summary>
    public int? RandevuId { get; set; }
    public Randevu? Randevu { get; set; }

    public DateTime Tarih { get; set; } = DateTime.Now;

    public string? Sikayet { get; set; }

    // ----- Vital değerler: hepsi boş bırakılabilir, girilirse mantıklı olmalı -----

    /// <summary>Muayene anındaki ağırlık (kg). Girilirse 0'dan büyük olmalı.</summary>
    public decimal? Kilo
    {
        get => _kilo;
        set => _kilo = Dogrula.PozitifVeyaBos(value, "Kilo");
    }

    /// <summary>Vücut ısısı (°C). Sürüngenden kuşa tüm türleri kapsayacak geniş bir aralık kabul edilir.</summary>
    public decimal? Ates
    {
        get => _ates;
        set
        {
            if (value is < 10 or > 46)
                throw new GecersizVeriException("Ateş", "Ateş 10 ile 46 °C arasında olmalıdır.");
            _ates = value;
        }
    }

    /// <summary>Dakikadaki kalp atışı.</summary>
    public int? Nabiz
    {
        get => _nabiz;
        set => _nabiz = Dogrula.PozitifVeyaBos(value, "Nabız");
    }

    /// <summary>Dakikadaki solunum sayısı.</summary>
    public int? Solunum
    {
        get => _solunum;
        set => _solunum = Dogrula.PozitifVeyaBos(value, "Solunum");
    }

    // ----- Hekimin yazdıkları -----

    /// <summary>Hekimin aceleyle yazdığı kısa, dağınık not. Yapay zeka bunu düzenler.</summary>
    public string? HekimNotu { get; set; }
    public string? Tani { get; set; }
    public string? Tedavi { get; set; }
    public string? Sonuc { get; set; }

    // ----- Yapay zeka çıktıları: sadece hekim onayladıktan sonra doldurulur -----

    /// <summary>Yapay zekanın hazırladığı düzenli tıbbi kayıt (Anamnez, Bulgular, Ön tanı, Tedavi, Plan).</summary>
    public string? YzTibbiKayit { get; set; }

    /// <summary>Yapay zekanın hazırladığı, sahibe gidecek sade mesaj.</summary>
    public string? YzSahipMesaji { get; set; }

    /// <summary>Muayenede yapılan işlemler ve verilen ilaçlar.</summary>
    public List<MuayeneKalemi> Kalemler { get; set; } = new();

    /// <summary>Muayenenin faturası (henüz kesilmediyse boş).</summary>
    public Fatura? Fatura { get; set; }

    /// <summary>Tüm kalemlerin toplam ücreti.</summary>
    public decimal ToplamTutar() => Kalemler.Sum(k => k.Fiyat);
}
