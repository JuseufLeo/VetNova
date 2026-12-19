using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Sahip ve veteriner için ortak iletişim kuralı. (E-posta biçimi Kisi sınıfında doğrulanır; o da ikisi için ortaktır.)</summary>
internal static class IletisimKurallari
{
    /// <param name="neden">Telefon boşsa kullanıcıya gösterilecek açıklama.</param>
    public static void TelefonZorunlu(Kisi kisi, string neden)
    {
        if (string.IsNullOrWhiteSpace(kisi.Telefon))
            throw new GecersizVeriException("Telefon", neden);
    }
}
