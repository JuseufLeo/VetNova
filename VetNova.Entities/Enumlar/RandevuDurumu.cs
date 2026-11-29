using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>Randevunun gün içindeki durumu ("Bugünün akışı" tablosunda gösterilir).</summary>
public enum RandevuDurumu
{
    [Display(Name = "Bekliyor")] Bekliyor = 0,
    [Display(Name = "Geldi")] Geldi = 1,
    [Display(Name = "Muayenede")] Muayenede = 2,
    [Display(Name = "Tamamlandı")] Tamamlandi = 3,
    [Display(Name = "İptal")] Iptal = 4,
}
