using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace VetNova.Tests;

/// <summary>GonderimTarihi → HazirlanmaTarihi migration'ı eski hatırlatma kayıtlarını korur (test veritabanında).</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class HatirlatmaMigrationTestleri : VeritabaniTestiTemeli
{
    public HatirlatmaMigrationTestleri(TestVeritabani vt) : base(vt) { }

    private sealed record EskiKayit(int Id, DateTime Tarih, string Metin);

    [Fact]
    public void Sutun_adi_degisince_eski_hatirlatmalarin_tarihi_ve_metni_korunur()
    {
        using var db = Fabrika();
        List<EskiKayit> eskiler;
        try
        {
            db.GetService<IMigrator>().Migrate("IdentityCacheKapali"); // Bir önceki yapıya dön
            eskiler = db.Database.SqlQueryRaw<EskiKayit>("SELECT Id, GonderimTarihi AS Tarih, Metin FROM Hatirlatmalar").ToList();
        }
        finally
        {
            db.Database.Migrate(); // Yeni yapıya geç; diğer testler bu veritabanını kullanıyor
        }

        Assert.NotEmpty(eskiler);
        var yeniler = db.Hatirlatmalar.AsNoTracking().Include(h => h.AsiKayitlari).ToList();
        Assert.Equal(eskiler.Select(e => (e.Id, e.Tarih, e.Metin)).Order(),
                     yeniler.Select(y => (y.Id, y.HazirlanmaTarihi, y.Metin)).Order());
        Assert.All(yeniler, y => Assert.NotEmpty(y.AsiKayitlari)); // Aşı bağlantıları da duruyor
    }
}
