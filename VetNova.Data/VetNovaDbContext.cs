using Microsoft.EntityFrameworkCore;
using VetNova.Entities;

namespace VetNova.Data;

/// <summary>
/// C# sınıflarıyla SQL Server veritabanı arasındaki köprü.
/// Her DbSet bir tabloyu temsil eder; tablo adları buradaki property adlarından gelir.
/// </summary>
public class VetNovaDbContext : DbContext
{
    public VetNovaDbContext(DbContextOptions<VetNovaDbContext> secenekler)
        : base(secenekler)
    {
    }

    public DbSet<Sahip> Sahipler => Set<Sahip>();
    public DbSet<Hayvan> Hayvanlar => Set<Hayvan>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<Muayene> Muayeneler => Set<Muayene>();
    public DbSet<MuayeneKalemi> MuayeneKalemleri => Set<MuayeneKalemi>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<Asi> Asilar => Set<Asi>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Fatura> Faturalar => Set<Fatura>();
    public DbSet<Hatirlatma> Hatirlatmalar => Set<Hatirlatma>();

    /// <summary>Her kayıttan önce değerlerin sütunlara sığdığı kontrol edilir (bkz. <see cref="KayitSinirlari"/>).</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ChangeTracker.DetectChanges();
        KayitSinirlari.Kontrol(ChangeTracker);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Yapilandirmalar klasöründeki tüm tablo ayar sınıflarını (IEntityTypeConfiguration) otomatik uygular.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VetNovaDbContext).Assembly);
    }
}
