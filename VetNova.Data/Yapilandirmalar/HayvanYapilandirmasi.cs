using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class HayvanYapilandirmasi : IEntityTypeConfiguration<Hayvan>
{
    public void Configure(EntityTypeBuilder<Hayvan> b)
    {
        b.ToTable("Hayvanlar");
        b.Property(x => x.Ad).HasMaxLength(50).IsRequired();
        b.Property(x => x.Irk).HasMaxLength(50);
        b.Property(x => x.MikrocipNo).HasMaxLength(20);
        b.Property(x => x.Alerjiler).HasMaxLength(250);

        // 3 ondalık hane: muhabbet kuşu gibi hafif hayvanlarda 0,035 kg kaybolmadan saklanır.
        b.Property(x => x.Kilo).HasPrecision(7, 3);

        // Aynı mikroçip numarası iki hayvanda olamaz (boş olanlar hariç).
        b.HasIndex(x => x.MikrocipNo).IsUnique().HasFilter("[MikrocipNo] IS NOT NULL");

        // Muayenesi veya aşı kaydı olan hayvan silinemez: tıbbi geçmiş yanlışlıkla kaybolmamalı.
        // (Faturalar muayeneye bağlı olduğu için faturası olan hayvan da bu kuralla korunur.)
        b.HasMany(x => x.Muayeneler).WithOne(m => m.Hayvan).HasForeignKey(m => m.HayvanId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.AsiKayitlari).WithOne(a => a.Hayvan).HasForeignKey(a => a.HayvanId).OnDelete(DeleteBehavior.Restrict);

        // Randevular tıbbi kayıt değildir: tıbbi kaydı olmayan bir hayvan silinirse randevuları da silinir.
        b.HasMany(x => x.Randevular).WithOne(r => r.Hayvan).HasForeignKey(r => r.HayvanId).OnDelete(DeleteBehavior.Cascade);
    }
}
