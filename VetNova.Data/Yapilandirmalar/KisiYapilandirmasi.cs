using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

/// <summary>Sahip ve Veteriner'in ortak (Kisi sınıfından gelen) alanlarının ayarları.</summary>
internal static class KisiYapilandirmasi
{
    public static void OrtakAlanlar<T>(EntityTypeBuilder<T> b) where T : Kisi
    {
        b.Property(x => x.AdSoyad).HasMaxLength(100).IsRequired();
        b.Property(x => x.Telefon).HasMaxLength(20);
        b.Property(x => x.Eposta).HasMaxLength(100);
    }
}
