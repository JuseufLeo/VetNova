namespace VetNova.Entities;

/// <summary>
/// Sahibe iletilmek üzere hazırlanıp onaylanmış bir aşı hatırlatması. Uygulama mesaj göndermez; kullanıcı metni kopyalayıp kendisi iletir. Bir mesaj aynı sahibin birden fazla aşısını kapsayabilir;
/// bu yüzden aşı kayıtlarıyla çoka-çok (N–N) ilişkilidir.
/// Kayıt, kullanıcı metni onayladığında oluşur; aynı dönemde aynı aşı için tekrar hatırlatma önerilmez.
/// </summary>
public class Hatirlatma : BaseEntity
{
    public const int EnFazlaMetin = 2000;

    private string _metin = string.Empty;

    public int SahipId { get; set; }
    public Sahip Sahip { get; set; } = null!;

    /// <summary>Metnin onaylandığı (hatırlatmanın hazırlandığı) an.</summary>
    public DateTime HazirlanmaTarihi { get; set; } = DateTime.Now;

    /// <summary>Onaylanan mesajın tam metni (kullanıcı düzenlemiş olabilir).</summary>
    public string Metin
    {
        get => _metin;
        set
        {
            var metin = Dogrula.Zorunlu(value, "Hatırlatma metni");
            if (metin.Length > EnFazlaMetin)
                throw new GecersizVeriException("Hatırlatma metni", $"Hatırlatma metni en fazla {EnFazlaMetin} karakter olabilir.");
            _metin = metin;
        }
    }

    /// <summary>Metni yapay zeka mı hazırladı, yoksa yapay zeka çalışmadığı için hazır şablon mu kullanıldı?</summary>
    public bool YapayZekaIleHazirlandi { get; set; }

    /// <summary>Bu mesajın hatırlattığı aşı kayıtları.</summary>
    public List<AsiKaydi> AsiKayitlari { get; set; } = new();
}
