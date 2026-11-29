using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class MuayeneKalemiYapilandirmasi : IEntityTypeConfiguration<MuayeneKalemi>
{
    public void Configure(EntityTypeBuilder<MuayeneKalemi> b)
    {
        b.ToTable("MuayeneKalemleri");
        b.Property(x => x.Doz).HasMaxLength(100);
        b.Property(x => x.Fiyat).HasPrecision(10, 2);

        // Bir muayenede kullanılmış hizmet fiyat listesinden silinemez.
        b.HasOne(x => x.Hizmet)
         .WithMany(h => h.MuayeneKalemleri)
         .HasForeignKey(x => x.HizmetId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
