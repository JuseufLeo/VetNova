namespace VetNova.Entities;

/// <summary>
/// Tüm varlıkların ortak atası. Soyut (abstract) olduğu için tek başına nesnesi oluşturulamaz.
/// Her tabloda bulunan Id ve oluşturma tarihini tek bir yerde tanımlar.
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }

    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
}
