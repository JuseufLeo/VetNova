using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Fatura kesme, ödeme alma ve bekleyen ödemeler.</summary>
public class FaturaServisi : BaseServis<Fatura>
{
    public FaturaServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Fatura";

    protected override List<Fatura> ListeyiGetir(VetNovaDbContext db, IRepository<Fatura> depo)
        => FaturaSorgusu(db).OrderByDescending(f => f.Tarih).ToList();

    /// <summary>Muayenenin faturasını keser. Toplam, muayenedeki kalemlerden otomatik hesaplanır.</summary>
    public Fatura FaturaKes(int muayeneId)
        => Calistir(db =>
        {
            var muayene = db.Muayeneler.Include(m => m.Kalemler).FirstOrDefault(m => m.Id == muayeneId)
                ?? throw new GecersizVeriException("Muayene bulunamadı. Silinmiş olabilir; listeyi yenileyin.");

            if (db.Faturalar.Any(f => f.MuayeneId == muayeneId))
                throw new GecersizVeriException("Bu muayenenin faturası zaten kesilmiş.");
            if (muayene.Kalemler.Count == 0)
                throw new GecersizVeriException("Fatura kesmek için muayeneye en az bir işlem veya ilaç eklenmelidir.");

            var fatura = new Fatura { MuayeneId = muayeneId, Tarih = DateTime.Now, Toplam = muayene.ToplamTutar() };
            new Repository<Fatura>(db).Ekle(fatura);
            return fatura;
        });

    /// <summary>Ödeme alır; fatura durumu (Ödenmedi / Kısmen ödendi / Ödendi) kendiliğinden güncellenir.</summary>
    public Fatura OdemeAl(int faturaId, decimal tutar)
        => Calistir(db =>
        {
            var fatura = db.Faturalar.Find(faturaId) ?? throw Bulunamadi();
            fatura.OdemeAl(tutar);
            db.SaveChanges();
            return fatura;
        });

    /// <summary>Tamamı ödenmemiş faturalar, en eskisi önce (ana ekrandaki "Bekleyen ödeme").</summary>
    public List<Fatura> BekleyenOdemeler()
        => Calistir(db => FaturaSorgusu(db)
            .Where(f => f.Durum != FaturaDurumu.Odendi)
            .OrderBy(f => f.Tarih)
            .ToList());

    private static IQueryable<Fatura> FaturaSorgusu(VetNovaDbContext db)
        => db.Faturalar.AsNoTracking()
            .Include(f => f.Muayene).ThenInclude(m => m.Hayvan).ThenInclude(h => h.Sahip);

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Fatura fatura, Fatura? mevcut)
    {
        if (mevcut is null)
            throw new GecersizVeriException("Fatura doğrudan eklenemez; muayene ekranındaki \"Fatura kes\" ile oluşturulur.");

        if (fatura.Toplam != mevcut.Toplam || fatura.MuayeneId != mevcut.MuayeneId)
            throw new GecersizVeriException("Fatura tutarı muayene kalemlerinden hesaplanır, elle değiştirilemez.");

        if (fatura.Odenen != mevcut.Odenen)
            throw new GecersizVeriException("Ödemeler yalnızca \"Ödeme al\" ile kaydedilebilir.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Fatura fatura)
    {
        if (fatura.Odenen > 0)
            throw new GecersizVeriException("Ödeme alınmış fatura silinemez.");
    }
}
