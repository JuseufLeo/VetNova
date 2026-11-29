using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Randevu takvimi ve "Bugünün akışı" ile ilgili işlemler ve kurallar.</summary>
public class RandevuServisi : BaseServis<Randevu>
{
    public RandevuServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Randevu";

    protected override List<Randevu> ListeyiGetir(VetNovaDbContext db, IRepository<Randevu> depo)
        => depo.Listele(null, r => r.Hayvan, r => r.Veteriner).OrderBy(r => r.Tarih).ToList();

    /// <summary>Bir günün randevuları, saat sırasıyla (ana ekrandaki "Bugünün akışı").</summary>
    public List<Randevu> GunlukAkis(DateTime gun)
        => Aralik(gun.Date, gun.Date.AddDays(1));

    /// <summary>İki tarih arasındaki randevular; istenirse tek bir hekim için (takvim ekranı).</summary>
    public List<Randevu> Aralik(DateTime baslangic, DateTime bitis, int? veterinerId = null)
        => Calistir(db =>
        {
            var sorgu = db.Randevular.AsNoTracking()
                .Include(r => r.Hayvan).ThenInclude(h => h.Sahip)
                .Include(r => r.Veteriner)
                .Where(r => r.Tarih >= baslangic && r.Tarih < bitis);

            if (veterinerId is not null)
                sorgu = sorgu.Where(r => r.VeterinerId == veterinerId);

            return sorgu.OrderBy(r => r.Tarih).ToList();
        });

    /// <summary>
    /// Randevunun durumunu değiştirir (ör. Bekliyor → Geldi). "Muayenede" ve "Tamamlandı"
    /// buradan verilemez; onları muayene ekranı otomatik verir.
    /// </summary>
    public void DurumDegistir(int randevuId, RandevuDurumu yeniDurum)
        => Calistir(db =>
        {
            if (yeniDurum is RandevuDurumu.Muayenede or RandevuDurumu.Tamamlandi)
                throw new GecersizVeriException("Durum", $"\"{yeniDurum.GorunenAd()}\" durumu muayene ekranından otomatik verilir.");

            var randevu = db.Randevular.Find(randevuId) ?? throw Bulunamadi();
            RandevuDurumKurallari.GecisiKontrolEt(randevu.Durum, yeniDurum);
            randevu.Durum = yeniDurum;
            db.SaveChanges();
        });

    public void IptalEt(int randevuId) => DurumDegistir(randevuId, RandevuDurumu.Iptal);

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Randevu randevu, Randevu? mevcut)
    {
        if (!db.Hayvanlar.Any(h => h.Id == randevu.HayvanId))
            throw new GecersizVeriException("Hayvan", "Lütfen randevu için bir hasta seçin.");

        var veteriner = db.Veterinerler.Find(randevu.VeterinerId)
            ?? throw new GecersizVeriException("Veteriner", "Lütfen randevu için bir veteriner seçin.");

        if (mevcut is null)
        {
            // 5 dakikalık tolerans: formu doldururken saat birkaç dakika geçebilir.
            if (randevu.Tarih < DateTime.Now.AddMinutes(-5))
                throw new GecersizVeriException("Tarih", "Geçmiş bir saate randevu verilemez.");
            if (randevu.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Geldi))
                throw new GecersizVeriException("Durum", "Yeni randevu \"Bekliyor\" ya da \"Geldi\" durumunda oluşturulabilir.");
        }
        else
        {
            if (mevcut.Durum is RandevuDurumu.Tamamlandi or RandevuDurumu.Iptal)
                throw new GecersizVeriException("Tamamlanmış veya iptal edilmiş randevu değiştirilemez.");
            RandevuDurumKurallari.GecisiKontrolEt(mevcut.Durum, randevu.Durum);
        }

        if (randevu.Durum != RandevuDurumu.Iptal)
            CakismaKontrolu(db, randevu, veteriner);
    }

    /// <summary>Aynı veterinerin aynı saatlerde başka bir randevusu (iptal edilmemiş) olamaz.</summary>
    private static void CakismaKontrolu(VetNovaDbContext db, Randevu randevu, Veteriner veteriner)
    {
        // Önce aynı hekimin o günün çevresindeki randevularını çeker, çakışmayı C# tarafında hesaplar.
        var aralikBasi = randevu.Tarih.Date.AddDays(-1);
        var aralikSonu = randevu.Tarih.Date.AddDays(2);

        var cakisan = db.Randevular.AsNoTracking()
            .Include(r => r.Hayvan)
            .Where(r => r.VeterinerId == randevu.VeterinerId
                     && r.Id != randevu.Id
                     && r.Durum != RandevuDurumu.Iptal
                     && r.Tarih >= aralikBasi && r.Tarih < aralikSonu)
            .ToList()
            .FirstOrDefault(r => r.Tarih < randevu.BitisZamani && randevu.Tarih < r.BitisZamani);

        if (cakisan is not null)
            throw new GecersizVeriException("Tarih",
                $"{veteriner.GosterimAdi()} {cakisan.Tarih:HH:mm}–{cakisan.BitisZamani:HH:mm} arasında " +
                $"başka bir randevuda ({cakisan.Hayvan.Ad}). Lütfen başka bir saat seçin.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Randevu randevu)
    {
        if (db.Muayeneler.Any(m => m.RandevuId == randevu.Id))
            throw new GecersizVeriException("Bu randevudan muayene yapılmış; silinemez. Gerekirse randevuyu iptal edin.");
    }
}
