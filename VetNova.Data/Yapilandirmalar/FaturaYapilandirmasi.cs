using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class FaturaYapilandirmasi : IEntityTypeConfiguration<Fatura>
{
    public void Configure(EntityTypeBuilder<Fatura> b)
    {
        b.ToTable("Faturalar");
        b.Property(x => x.Toplam).HasPrecision(10, 2);
        b.Property(x => x.Odenen).HasPrecision(10, 2);
        // Muayene–Fatura ilişkisi (en fazla 1 fatura) MuayeneYapilandirmasi içinde tanımlı.
    }
}
