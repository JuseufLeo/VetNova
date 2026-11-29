using VetNova.Data;

namespace VetNova.Tests;

/// <summary>
/// Veritabanı testleri için ortak yardımcılar: örnek verideki kayıtların Id'lerini adlarından bulur.
/// Testler veritabanını paylaştığı için her test kendi randevularını farklı bir güne koyar.
/// </summary>
public abstract class VeritabaniTestiTemeli
{
    protected Func<VetNovaDbContext> Fabrika { get; }

    protected VeritabaniTestiTemeli(TestVeritabani testVeritabani)
    {
        Fabrika = testVeritabani.Fabrika;
    }

    protected int HayvanId(string ad) => Bul(db => db.Hayvanlar.Single(h => h.Ad == ad).Id);
    protected int SahipId(string adSoyad) => Bul(db => db.Sahipler.Single(s => s.AdSoyad == adSoyad).Id);
    protected int VeterinerId(string adSoyad) => Bul(db => db.Veterinerler.Single(v => v.AdSoyad == adSoyad).Id);
    protected int HizmetId(string ad) => Bul(db => db.Hizmetler.Single(h => h.Ad == ad).Id);
    protected int AsiId(string ad) => Bul(db => db.Asilar.Single(a => a.Ad == ad).Id);

    protected int DrAhmet => VeterinerId("Ahmet Kaya");
    protected int DrElif => VeterinerId("Elif Demir");

    /// <summary>Bugünden belirtilen gün sonra, belirtilen saatte.</summary>
    protected static DateTime GunSonra(int gun, int saat, int dakika = 0)
        => DateTime.Today.AddDays(gun).AddHours(saat).AddMinutes(dakika);

    protected T Bul<T>(Func<VetNovaDbContext, T> sorgu)
    {
        using var db = Fabrika();
        return sorgu(db);
    }
}
