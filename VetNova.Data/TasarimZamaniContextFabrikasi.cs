using Microsoft.EntityFrameworkCore.Design;

namespace VetNova.Data;

/// <summary>
/// "dotnet ef migrations add ..." gibi komutlar çalışırken EF Core'un DbContext'i nasıl oluşturacağını söyler.
/// Sadece geliştirme araçları kullanır; uygulama çalışırken devreye girmez.
/// </summary>
public class TasarimZamaniContextFabrikasi : IDesignTimeDbContextFactory<VetNovaDbContext>
{
    public VetNovaDbContext CreateDbContext(string[] args) => VeritabaniBaglantisi.YeniContext();
}
