using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class SahipYapilandirmasi : IEntityTypeConfiguration<Sahip>
{
    public void Configure(EntityTypeBuilder<Sahip> b)
    {
        b.ToTable("Sahipler");
        KisiYapilandirmasi.OrtakAlanlar(b);
        b.Property(x => x.Adres).HasMaxLength(250);

        // Sahip 1–N Hayvan. Hayvanı olan sahip silinemez (Restrict): önce hayvanlar başka sahibe aktarılmalı.
        b.HasMany(x => x.Hayvanlar)
         .WithOne(h => h.Sahip)
         .HasForeignKey(h => h.SahipId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
