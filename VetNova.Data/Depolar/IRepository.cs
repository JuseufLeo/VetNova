using System.Linq.Expressions;
using VetNova.Entities;

namespace VetNova.Data.Depolar;

/// <summary>
/// Her tablo için ortak veri işlemleri (CRUD). Generic olduğu için tek bir arayüz
/// Sahip, Hayvan, Muayene... tüm varlıklar için çalışır. T yalnızca BaseEntity'den türeyen bir sınıf olabilir.
/// </summary>
public interface IRepository<T> where T : BaseEntity
{
    /// <summary>Yeni kayıt ekler; kayıttan sonra nesnenin Id'si dolar.</summary>
    void Ekle(T varlik);

    /// <summary>
    /// Var olan kaydın alanlarını verilen nesnedeki değerlerle günceller.
    /// İlişkili nesneler güncellenmez. Kayıt bulunamazsa false döner.
    /// </summary>
    bool Guncelle(T varlik);

    /// <summary>Kaydı siler. Kayıt bulunamazsa false döner.</summary>
    bool Sil(int id);

    /// <summary>Id'ye göre tek kayıt getirir; yoksa null döner.</summary>
    T? GetirId(int id);

    /// <summary>
    /// Kayıtları listeler. İsteğe bağlı olarak filtre (ör. h => h.Tur == HayvanTuru.Kedi) ve
    /// birlikte getirilecek ilişkili tablolar (ör. h => h.Sahip) verilebilir.
    /// </summary>
    List<T> Listele(Expression<Func<T, bool>>? filtre = null, params Expression<Func<T, object>>[] dahilEt);

    /// <summary>Filtreye uyan kayıt var mı? (ör. "bu hayvanın muayenesi var mı?")</summary>
    bool VarMi(Expression<Func<T, bool>> filtre);
}
