using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>Hatırlatmanın sahibe hangi yolla iletildiği.</summary>
public enum HatirlatmaKanali
{
    [Display(Name = "Diğer")] Diger = 0,
    [Display(Name = "SMS")] Sms = 1,
    [Display(Name = "E-posta")] Eposta = 2,
    [Display(Name = "Telefon araması")] TelefonAramasi = 3,
}
