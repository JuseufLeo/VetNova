using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class HizmetYapilandirmasi : IEntityTypeConfiguration<Hizmet>
{
    public void Configure(EntityTypeBuilder<Hizmet> b)
    {
        b.ToTable("Hizmetler");
        b.Property(x => x.Ad).HasMaxLength(100).IsRequired();
        b.Property(x => x.BirimFiyat).HasPrecision(10, 2);
        b.HasIndex(x => x.Ad).IsUnique();

        // TPH (tek tabloda kalıtım): İlaç ve İşlem aynı tabloda durur, "Tur" sütunu hangisi olduğunu söyler.
        // EF Core okurken bu sütuna bakıp doğru C# sınıfından (Ilac ya da Islem) nesne oluşturur.
        b.HasDiscriminator<string>("Tur")
         .HasValue<Ilac>("Ilac")
         .HasValue<Islem>("Islem");
        b.Property<string>("Tur").HasMaxLength(10);
    }
}
