using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class RandevuYapilandirmasi : IEntityTypeConfiguration<Randevu>
{
    public void Configure(EntityTypeBuilder<Randevu> b)
    {
        b.ToTable("Randevular");
        b.Property(x => x.Neden).HasMaxLength(250);

        // Takvim ve "Bugünün akışı" tarihe göre sorgulandığı için tarih alanına indeks.
        b.HasIndex(x => x.Tarih);

        // Randevu 0..1 – 0..1 Muayene. Muayenesi yapılmış randevu silinemez (muayene kaydı ona bağlı).
        b.HasOne(x => x.Muayene)
         .WithOne(m => m.Randevu)
         .HasForeignKey<Muayene>(m => m.RandevuId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
