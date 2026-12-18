using Microsoft.EntityFrameworkCore;
using VetNova.Data;

namespace VetNova.Tests;

/// <summary>
/// Kimlik (Id) önbelleği kapalı olmalı: açıkken LocalDB beklenmedik kapanınca fatura numaraları 1000'er atlıyordu.
/// </summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class IdentityCacheTestleri : VeritabaniTestiTemeli
{
    public IdentityCacheTestleri(TestVeritabani testVeritabani) : base(testVeritabani) { }

    [Fact]
    public void Migration_sonrasi_identity_cache_kapalidir()
    {
        Assert.Equal(0, Bul(IdentityCacheDegeri));
    }

    /// <summary>sys.database_scoped_configurations'daki IDENTITY_CACHE değeri: 1 açık, 0 kapalı.</summary>
    public static int IdentityCacheDegeri(VetNovaDbContext db) => db.Database
        .SqlQueryRaw<int>("SELECT CAST(value AS int) AS Value FROM sys.database_scoped_configurations WHERE name = 'IDENTITY_CACHE'")
        .AsEnumerable().Single();
}
