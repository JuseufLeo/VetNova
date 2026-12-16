using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.OrnekVeri;

namespace VetNova.Tests;

/// <summary>
/// Testler için ayrı bir veritabanı (VetNovaTestDb). Asıl demo veritabanına (VetNovaDb) asla dokunulmaz.
/// Test çalışması başında bir kez sıfırdan kurulur ve örnek veriyle doldurulur.
/// Bağlantı bilgisi koda yazılmaz: uygulamanın ayar dosyasındaki bağlantı alınıp sadece veritabanı adı değiştirilir.
/// </summary>
public class TestVeritabani
{
    public const string VeritabaniAdi = "VetNovaTestDb";

    public Func<VetNovaDbContext> Fabrika { get; }

    public TestVeritabani()
    {
        var baglanti = new SqlConnectionStringBuilder(VeritabaniBaglantisi.BaglantiDizesi())
        {
            InitialCatalog = VeritabaniAdi,
            AttachDBFilename = string.Empty, // Uygulamanın veritabanı dosyasına (VetNovaDb.mdf) asla bağlanmasın.
        };

        // Güvenlik: yanlışlıkla asıl veritabanı silinmesin.
        if (baglanti.InitialCatalog != VeritabaniAdi)
            throw new InvalidOperationException("Testler yalnızca test veritabanında çalışabilir.");

        var secenekler = new DbContextOptionsBuilder<VetNovaDbContext>()
            .UseSqlServer(baglanti.ConnectionString)
            .Options;
        Fabrika = () => new VetNovaDbContext(secenekler);

        using var db = Fabrika();
        db.Database.EnsureDeleted();
        db.Database.Migrate();
        OrnekVeriYukleyici.Yukle(db);
    }
}

/// <summary>
/// Veritabanı kullanan tüm test sınıfları bu koleksiyondadır: aynı test veritabanını paylaşır
/// ve birbirini bozmasın diye sırayla (paralel olmadan) çalışır.
/// </summary>
[CollectionDefinition(Ad)]
public class VeritabaniKoleksiyonu : ICollectionFixture<TestVeritabani>
{
    public const string Ad = "Veritabanı";
}
