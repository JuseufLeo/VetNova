using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetNova.Entities;

namespace VetNova.Data.Yapilandirmalar;

public class AsiKaydiYapilandirmasi : IEntityTypeConfiguration<AsiKaydi>
{
    public void Configure(EntityTypeBuilder<AsiKaydi> b)
    {
        b.ToTable("AsiKayitlari");

        // "Aşısı yaklaşan" uyarıları sonraki tarihe göre arandığı için indeks.
        b.HasIndex(x => x.SonrakiTarih);
    }
}
