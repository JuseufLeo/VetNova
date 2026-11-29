using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>Faturanın ödeme durumu. Ödenen tutara göre otomatik belirlenir.</summary>
public enum FaturaDurumu
{
    [Display(Name = "Ödenmedi")] Odenmedi = 0,
    [Display(Name = "Kısmen ödendi")] KismenOdendi = 1,
    [Display(Name = "Ödendi")] Odendi = 2,
}
