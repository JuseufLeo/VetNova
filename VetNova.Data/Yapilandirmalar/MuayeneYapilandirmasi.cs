using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class MuayeneYapilandirmasi : IEntityTypeConfiguration<Muayene>
{
    public void Configure(EntityTypeBuilder<Muayene> b)
    {
        b.ToTable("Muayeneler");
        b.Property(x => x.Kilo).HasPrecision(7, 3);
        b.Property(x => x.Ates).HasPrecision(4, 1);
        b.Property(x => x.Sikayet).HasMaxLength(500);
        b.Property(x => x.Tani).HasMaxLength(500);
        b.Property(x => x.Tedavi).HasMaxLength(1000);
        b.Property(x => x.Sonuc).HasMaxLength(500);
        // HekimNotu ve yapay zeka metinleri uzun olabileceği için sınırsız (nvarchar(max)) bırakıldı.

        b.HasIndex(x => x.Tarih);

        // Muayene 1–N Kalem. Kalemler muayenenin parçasıdır: muayene silinirse onlar da silinir.
        b.HasMany(x => x.Kalemler)
         .WithOne(k => k.Muayene)
         .HasForeignKey(k => k.MuayeneId)
         .OnDelete(DeleteBehavior.Cascade);

        // Muayene 1–0..1 Fatura. Faturası olan muayene silinemez (mali kayıt kaybolmamalı).
        b.HasOne(x => x.Fatura)
         .WithOne(f => f.Muayene)
         .HasForeignKey<Fatura>(f => f.MuayeneId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
