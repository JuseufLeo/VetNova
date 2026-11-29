using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Tüm servislerin en temel atası: veritabanı bağlantısını açar, işlemi yapar, bağlantıyı kapatır
/// ve oluşan teknik hataları anlaşılır Türkçe mesajlara çevirir.
/// </summary>
public abstract class ServisTemeli
{
    /// <summary>
    /// Yeni DbContext üreten fonksiyon. Normalde uygulamanın veritabanını kullanır;
    /// testler kendi test veritabanını verebilir.
    /// </summary>
    protected Func<VetNovaDbContext> ContextFabrikasi { get; }

    protected ServisTemeli(Func<VetNovaDbContext>? contextFabrikasi)
    {
        ContextFabrikasi = contextFabrikasi ?? VeritabaniBaglantisi.YeniContext;
    }

    /// <summary>
    /// Her işlem için kısa ömürlü yeni bir bağlantı açar. Masaüstü uygulamada tek bağlantıyı
    /// saatlerce açık tutmak eski veri göstermeye ve çakışmalara yol açar.
    /// </summary>
    protected TSonuc Calistir<TSonuc>(Func<VetNovaDbContext, TSonuc> islem)
    {
        try
        {
            using var db = ContextFabrikasi();
            return islem(db);
        }
        catch (Exception hata) when (hata is not GecersizVeriException and not IslemHatasiException)
        {
            throw HataCevirici.Cevir(hata);
        }
    }

    protected void Calistir(Action<VetNovaDbContext> islem)
        => Calistir(db => { islem(db); return true; });
}
