using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class HatirlatmaYapilandirmasi : IEntityTypeConfiguration<Hatirlatma>
{
    public void Configure(EntityTypeBuilder<Hatirlatma> b)
    {
        b.ToTable("Hatirlatmalar");
        b.Property(x => x.Metin).HasMaxLength(Hatirlatma.EnFazlaMetin).IsRequired();
        b.HasIndex(x => x.HazirlanmaTarihi);

        // Sahip 1–N Hatırlatma. Hatırlatma geçmişi olan sahip silinemez (iletişim kaydı korunur).
        b.HasOne(x => x.Sahip)
         .WithMany(s => s.Hatirlatmalar)
         .HasForeignKey(x => x.SahipId)
         .OnDelete(DeleteBehavior.Restrict);

        // Hatırlatma N–N Aşı kaydı: bir mesaj birden fazla aşıyı hatırlatabilir, bir aşı birden fazla kez hatırlatılabilir.
        // Arada "HatirlatmaAsiKayitlari" adlı bir ara tablo oluşur (sadece iki yabancı anahtar tutar).
        b.HasMany(x => x.AsiKayitlari)
         .WithMany(a => a.Hatirlatmalar)
         .UsingEntity<Dictionary<string, object>>(
             "HatirlatmaAsiKayitlari",
             sag => sag.HasOne<AsiKaydi>().WithMany().HasForeignKey("AsiKaydiId").OnDelete(DeleteBehavior.Cascade),
             sol => sol.HasOne<Hatirlatma>().WithMany().HasForeignKey("HatirlatmaId").OnDelete(DeleteBehavior.Cascade),
             ara => ara.HasKey("HatirlatmaId", "AsiKaydiId"));
    }
}
