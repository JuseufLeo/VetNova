namespace VetNova.Business;

/// <summary>Hizmetler ekranındaki tür filtresi.</summary>
public enum HizmetTurFiltresi
{
    Tumu,
    Ilac,
    Islem,
}

/// <summary>Hizmetler (fiyat listesi) ekranındaki bir satır.</summary>
public class HizmetListesiSatiri
{
    public int Id { get; init; }
    public string Ad { get; init; } = string.Empty;

    /// <summary>true: ilaç (Ilac sınıfı), false: işlem (Islem sınıfı).</summary>
    public bool IlacMi { get; init; }

    public string TurAdi { get; init; } = string.Empty;

    /// <summary>"Adetle çarpılır" ya da "Sabit ücret"; metni Hizmet'in alt sınıfı belirler.</summary>
    public string UcretSekli { get; init; } = string.Empty;

    public decimal BirimFiyat { get; init; }

    /// <summary>Bu hizmetin kullanıldığı muayene sayısı.</summary>
    public int KullanimSayisi { get; init; }

    /// <summary>Kullanılmış hizmet silinemez, adı da değiştirilemez (HizmetServisi kuralı).</summary>
    public bool Silinebilir => KullanimSayisi == 0;
}
