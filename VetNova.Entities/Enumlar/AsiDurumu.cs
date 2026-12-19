using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>
/// Bir aşı kaydının bugüne göre durumu. Veritabanında saklanmaz (her gün değişebilir);
/// iş katmanındaki AsiDurumKurali sonraki tarihten hesaplar.
/// </summary>
public enum AsiDurumu
{
    [Display(Name = "Gecikti")] Gecikti = 0,
    [Display(Name = "Yaklaşıyor")] Yaklasiyor = 1,
    [Display(Name = "Güncel")] Guncel = 2,
}
