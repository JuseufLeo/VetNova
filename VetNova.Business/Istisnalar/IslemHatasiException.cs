namespace VetNova.Business;

/// <summary>
/// Kullanıcının değil, sistemin kaynaklı hata (veritabanına ulaşılamadı, ayar dosyası yok...).
/// Mesajı kullanıcıya gösterilebilecek sade bir Türkçe cümledir; teknik ayrıntı InnerException'da durur.
/// Kullanıcı hatası için <see cref="VetNova.Entities.GecersizVeriException"/> kullanılır.
/// </summary>
public class IslemHatasiException : Exception
{
    public IslemHatasiException(string mesaj, Exception? icHata = null)
        : base(mesaj, icHata)
    {
    }
}
