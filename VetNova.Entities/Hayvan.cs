namespace VetNova.Entities;

/// <summary>Klinikteki hasta. Her tür hayvan için (kedi, köpek, kuş, sürüngen, balık...) kullanılır.</summary>
public class Hayvan : BaseEntity
{
    private string _ad = string.Empty;
    private string? _irk;
    private DateTime? _dogumTarihi;
    private decimal? _kilo;
    private string? _mikrocipNo;
    private string? _alerjiler;

    public int SahipId { get; set; }
    public Sahip Sahip { get; set; } = null!;

    public string Ad
    {
        get => _ad;
        set => _ad = Dogrula.Zorunlu(value, "Hayvanın adı");
    }

    public HayvanTuru Tur { get; set; }

    public string? Irk
    {
        get => _irk;
        set => _irk = Dogrula.Istege(value);
    }

    public Cinsiyet Cinsiyet { get; set; } = Cinsiyet.Bilinmiyor;

    /// <summary>Boş bırakılabilir (sokaktan gelen hayvanlarda bilinmeyebilir); gelecekte olamaz.</summary>
    public DateTime? DogumTarihi
    {
        get => _dogumTarihi;
        set => _dogumTarihi = Dogrula.GelecekteOlamaz(value, "Doğum tarihi");
    }

    /// <summary>
    /// Kilogram cinsinden ağırlık. Boş bırakılabilir; girilirse 0'dan büyük olmalıdır.
    /// decimal türü kullanıldığı için muhabbet kuşu gibi çok hafif hayvanlarda 0,035 kg gibi değerler kesin saklanır.
    /// </summary>
    public decimal? Kilo
    {
        get => _kilo;
        set => _kilo = Dogrula.PozitifVeyaBos(value, "Kilo");
    }

    public string? MikrocipNo
    {
        get => _mikrocipNo;
        set => _mikrocipNo = Dogrula.Istege(value);
    }

    public bool Kisir { get; set; }

    /// <summary>Bilinen alerjiler, serbest metin (ör. "Penisilin"). Yapay zeka ilaç çakışmasını buradan kontrol eder.</summary>
    public string? Alerjiler
    {
        get => _alerjiler;
        set => _alerjiler = Dogrula.Istege(value);
    }

    public List<Randevu> Randevular { get; set; } = new();

    public List<Muayene> Muayeneler { get; set; } = new();

    public List<AsiKaydi> AsiKayitlari { get; set; } = new();

    /// <summary>Tam yıl olarak yaş. Doğum tarihi bilinmiyorsa null döner.</summary>
    public int? Yas(DateTime? bugun = null) => YasHesapla(DogumTarihi, bugun);

    /// <summary>Ekranda gösterilecek yaş: "3 yaş", 1 yaşından küçükse "5 aylık", bilinmiyorsa "Bilinmiyor".</summary>
    public string YasMetni(DateTime? bugun = null) => YasMetniHesapla(DogumTarihi, bugun);

    /// <summary>Hayvan nesnesi olmadan da (ör. hasta listesindeki satır) aynı kuralla yaş hesaplanabilsin diye statik.</summary>
    public static int? YasHesapla(DateTime? dogumTarihi, DateTime? bugun = null)
    {
        if (dogumTarihi is null)
            return null;

        var gun = (bugun ?? DateTime.Today).Date;
        var dogum = dogumTarihi.Value.Date;
        int yas = gun.Year - dogum.Year;
        if (dogum > gun.AddYears(-yas))
            yas--;
        return yas;
    }

    public static string YasMetniHesapla(DateTime? dogumTarihi, DateTime? bugun = null)
    {
        var yas = YasHesapla(dogumTarihi, bugun);
        if (yas is null)
            return "Bilinmiyor";
        if (yas >= 1)
            return $"{yas} yaş";

        var gun = (bugun ?? DateTime.Today).Date;
        var dogum = dogumTarihi!.Value.Date;
        int ay = (gun.Year - dogum.Year) * 12 + gun.Month - dogum.Month;
        if (gun.Day < dogum.Day)
            ay--;
        return ay < 1 ? "1 aylıktan küçük" : $"{ay} aylık";
    }

    public override string ToString() => $"{Ad} ({Tur.GorunenAd()})";
}
