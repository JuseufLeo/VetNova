using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>Randevunun türü. Takvimde her tür farklı renkte gösterilir.</summary>
public enum RandevuTuru
{
    [Display(Name = "Muayene")] Muayene = 0,
    [Display(Name = "Aşı")] Asi = 1,
    [Display(Name = "Operasyon")] Operasyon = 2,
}
