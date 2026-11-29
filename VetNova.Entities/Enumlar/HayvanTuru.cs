using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>
/// Hayvanın türü. Sayısal değerler veritabanına yazıldığı için sabittir;
/// yeni tür eklenirse yeni bir sayı verilmelidir, mevcutlar değiştirilmemelidir.
/// </summary>
public enum HayvanTuru
{
    [Display(Name = "Diğer")] Diger = 0,
    [Display(Name = "Kedi")] Kedi = 1,
    [Display(Name = "Köpek")] Kopek = 2,
    [Display(Name = "Kuş")] Kus = 3,
    [Display(Name = "Tavşan")] Tavsan = 4,
    [Display(Name = "Kemirgen")] Kemirgen = 5,
    [Display(Name = "Sürüngen")] Surungen = 6,
    [Display(Name = "Balık")] Balik = 7,
}
