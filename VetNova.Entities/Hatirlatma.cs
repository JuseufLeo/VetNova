namespace VetNova.Entities;

/// <summary>
/// Sahibe gönderilmiş bir aşı hatırlatması. Bir mesaj aynı sahibin birden fazla aşısını kapsayabilir;
/// bu yüzden aşı kayıtlarıyla çoka-çok (N–N) ilişkilidir.
/// Kayıt, hekim "Gönderildi olarak işaretle" dediğinde oluşur; aynı aşı için tekrar hatırlatma önerilmez.
/// </summary>
public class Hatirlatma : BaseEntity
{
    private string _metin = string.Empty;

    public int SahipId { get; set; }
    public Sahip Sahip { get; set; } = null!;

    /// <summary>Mesajın sahibe gönderildiği an.</summary>
    public DateTime GonderimTarihi { get; set; } = DateTime.Now;

    public HatirlatmaKanali Kanal { get; set; } = HatirlatmaKanali.Sms;

    /// <summary>Sahibe giden mesajın tam metni (hekim düzenlemiş olabilir).</summary>
    public string Metin
    {
        get => _metin;
        set => _metin = Dogrula.Zorunlu(value, "Hatırlatma metni");
    }

    /// <summary>Metni yapay zeka mı hazırladı, yoksa yapay zeka çalışmadığı için hazır şablon mu kullanıldı?</summary>
    public bool YapayZekaIleHazirlandi { get; set; }

    /// <summary>Bu mesajın hatırlattığı aşı kayıtları.</summary>
    public List<AsiKaydi> AsiKayitlari { get; set; } = new();
}
