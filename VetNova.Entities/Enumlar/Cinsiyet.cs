using System.ComponentModel.DataAnnotations;

namespace VetNova.Entities;

/// <summary>Hayvanın cinsiyeti. Kuş ve sürüngenlerde çoğu zaman bilinmediği için varsayılan "Bilinmiyor".</summary>
public enum Cinsiyet
{
    [Display(Name = "Bilinmiyor")] Bilinmiyor = 0,
    [Display(Name = "Erkek")] Erkek = 1,
    [Display(Name = "Dişi")] Disi = 2,
}
