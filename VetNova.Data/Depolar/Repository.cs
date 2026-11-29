using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using VetNova.Entities;

namespace VetNova.Data.Depolar;

/// <summary>
/// IRepository&lt;T&gt; arayüzünün EF Core ile yazılmış uygulaması.
/// Hata yakalamaz: veritabanı hataları (ör. silme kuralına takılma) Business katmanına iletilir,
/// orada kullanıcıya anlaşılır bir Türkçe mesaja çevrilir.
/// </summary>
public class Repository<T> : IRepository<T> where T : BaseEntity
{
    protected readonly VetNovaDbContext Context;
    protected readonly DbSet<T> Tablo;

    public Repository(VetNovaDbContext context)
    {
        Context = context;
        Tablo = context.Set<T>();
    }

    public void Ekle(T varlik)
    {
        Tablo.Add(varlik);
        Context.SaveChanges();
    }

    public bool Guncelle(T varlik)
    {
        // Veritabanındaki kaydı bulur ve sadece onun alanlarını yeni değerlerle değiştirir.
        // İlişkili nesnelere (ör. hayvanın Sahip'i) dokunulmaz; böylece yanlışlıkla başka kayıtlar güncellenmez.
        var mevcut = Tablo.Find(varlik.Id);
        if (mevcut is null)
            return false;

        var olusturmaTarihi = mevcut.OlusturmaTarihi;
        Context.Entry(mevcut).CurrentValues.SetValues(varlik);
        mevcut.OlusturmaTarihi = olusturmaTarihi; // Oluşturma tarihi güncellemede değişmez.

        Context.SaveChanges();
        return true;
    }

    public bool Sil(int id)
    {
        var varlik = Tablo.Find(id);
        if (varlik is null)
            return false;

        Tablo.Remove(varlik);
        Context.SaveChanges();
        return true;
    }

    public T? GetirId(int id) => Tablo.Find(id);

    public List<T> Listele(Expression<Func<T, bool>>? filtre = null, params Expression<Func<T, object>>[] dahilEt)
    {
        // AsNoTracking: sadece okunacak listelerde EF Core'un değişiklik takibini kapatır, daha hızlıdır.
        IQueryable<T> sorgu = Tablo.AsNoTracking();

        foreach (var iliski in dahilEt)
            sorgu = sorgu.Include(iliski);

        if (filtre is not null)
            sorgu = sorgu.Where(filtre);

        return sorgu.ToList();
    }

    public bool VarMi(Expression<Func<T, bool>> filtre) => Tablo.Any(filtre);
}
