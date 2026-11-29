using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class VeterinerYapilandirmasi : IEntityTypeConfiguration<Veteriner>
{
    public void Configure(EntityTypeBuilder<Veteriner> b)
    {
        b.ToTable("Veterinerler");
        KisiYapilandirmasi.OrtakAlanlar(b);
        b.Property(x => x.Uzmanlik).HasMaxLength(100);

        // Randevusu, muayenesi veya aşı kaydı olan veteriner silinemez: tıbbi kayıtlarda kimin baktığı kaybolmamalı.
        b.HasMany(x => x.Randevular).WithOne(r => r.Veteriner).HasForeignKey(r => r.VeterinerId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Muayeneler).WithOne(m => m.Veteriner).HasForeignKey(m => m.VeterinerId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.AsiKayitlari).WithOne(a => a.Veteriner).HasForeignKey(a => a.VeterinerId).OnDelete(DeleteBehavior.Restrict);
    }
}
