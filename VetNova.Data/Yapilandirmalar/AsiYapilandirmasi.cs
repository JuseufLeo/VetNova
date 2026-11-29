using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class AsiYapilandirmasi : IEntityTypeConfiguration<Asi>
{
    public void Configure(EntityTypeBuilder<Asi> b)
    {
        b.ToTable("Asilar");
        b.Property(x => x.Ad).HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.Ad).IsUnique();

        // Bir hayvana uygulanmış aşı tanımı silinemez.
        b.HasMany(x => x.AsiKayitlari)
         .WithOne(k => k.Asi)
         .HasForeignKey(k => k.AsiId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
