using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Her tablo için ortak CRUD işlemlerini tek yerde yazan generic taban servis.
/// Alt sınıflar sadece kendi kurallarını ekler: kaydetmeden önce ne kontrol edilecek,
/// silmeden önce ne kontrol edilecek, liste nasıl sıralanacak (şablon metot + çok biçimlilik).
/// </summary>
/// <remarks>
/// Ekle'ye verilen yeni nesnede ilişkiler Id ile kurulmalıdır (ör. Hayvan.SahipId);
/// ilişkili nesnenin kendisi (Hayvan.Sahip) verilmemelidir.
/// </remarks>
public abstract class BaseServis<T> : ServisTemeli where T : BaseEntity
{
    protected BaseServis(Func<VetNovaDbContext>? contextFabrikasi)
        : base(contextFabrikasi)
    {
    }

    /// <summary>Mesajlarda kullanılacak ad (ör. "Hayvan", "Aşı").</summary>
    protected abstract string VarlikAdi { get; }

    public List<T> Listele()
        => Calistir(db => ListeyiGetir(db, new Repository<T>(db)));

    public T Getir(int id)
        => Calistir(db => new Repository<T>(db).GetirId(id) ?? throw Bulunamadi());

    public void Ekle(T varlik)
        => Calistir(db =>
        {
            KaydetmedenOnceKontrol(db, varlik, mevcut: null);
            new Repository<T>(db).Ekle(varlik);
        });

    public void Guncelle(T varlik)
        => Calistir(db =>
        {
            var depo = new Repository<T>(db);
            var mevcut = depo.GetirId(varlik.Id) ?? throw Bulunamadi();
            KaydetmedenOnceKontrol(db, varlik, mevcut);
            depo.Guncelle(varlik);
        });

    public void Sil(int id)
        => Calistir(db =>
        {
            var depo = new Repository<T>(db);
            var mevcut = depo.GetirId(id) ?? throw Bulunamadi();
            SilmedenOnceKontrol(db, mevcut);
            depo.Sil(id);
        });

    // ----- Alt sınıfların değiştirebileceği adımlar -----

    /// <summary>Listeyi getirir. Varsayılan: tüm kayıtlar. Alt sınıflar sıralama ve ilişkili tablo ekleyebilir.</summary>
    protected virtual List<T> ListeyiGetir(VetNovaDbContext db, IRepository<T> depo) => depo.Listele();

    /// <summary>
    /// Ekleme ve güncellemeden önce iş kurallarını kontrol eder. Kural bozulursa GecersizVeriException fırlatır.
    /// <paramref name="mevcut"/> eklemede null, güncellemede kaydın veritabanındaki halidir.
    /// </summary>
    protected virtual void KaydetmedenOnceKontrol(VetNovaDbContext db, T varlik, T? mevcut) { }

    /// <summary>Silmeden önce kaydın silinebilir olup olmadığını kontrol eder.</summary>
    protected virtual void SilmedenOnceKontrol(VetNovaDbContext db, T mevcut) { }

    protected GecersizVeriException Bulunamadi()
        => new($"{VarlikAdi} bulunamadı. Silinmiş olabilir; listeyi yenileyin.");
}
