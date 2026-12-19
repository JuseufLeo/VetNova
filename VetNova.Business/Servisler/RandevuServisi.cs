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

    /// <summary>
    /// Randevuyu başka bir saate (ve istenirse başka bir hekime) taşır; takvimde sürükle-bırak bunu kullanır.
    /// Geçmişe taşıma ve çakışma kuralları normal güncellemedeki gibi kontrol edilir.
    /// </summary>
    public void Tasi(int randevuId, DateTime yeniTarih, int sureDakika, int? veterinerId = null)
    {
        var randevu = Getir(randevuId);
        if (randevu.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Geldi))
            throw new GecersizVeriException("Tarih", $"\"{randevu.Durum.GorunenAd()}\" durumundaki randevu taşınamaz.");

        randevu.Tarih = yeniTarih;
        randevu.SureDakika = sureDakika;
        if (veterinerId is not null)
            randevu.VeterinerId = veterinerId.Value;
        Guncelle(randevu);
    }

    /// <summary>Haftanın pazartesi günü (takvim haftası Pazartesi başlar).</summary>
    public static DateTime HaftaBasi(DateTime gun)
        => gun.Date.AddDays(-(((int)gun.DayOfWeek + 6) % 7));

    /// <summary>
    /// Takvimdeki "Öneri" kartının metni (kural tabanlı, bkz. TakvimOneriKurali). Aşısı gecikmiş ya da 14 gün içinde
    /// yaklaşan hastalardan ileri tarihli aşı randevusu olanlar listeye girmez.
    /// </summary>
    public TakvimOnerisi TakvimOnerisi(DateTime haftaBasi, DateTime? simdi = null)
    {
        var an = simdi ?? DateTime.Now;
        var asilar = new AsiServisi(ContextFabrikasi);
        var asiKayitlari = asilar.Gecikmisler(an.Date).Concat(asilar.Yaklasanlar(14, an.Date)).ToList();

        return Calistir(db =>
        {
            var randevusuOlanlar = db.Randevular.AsNoTracking()
                .Where(r => r.Tur == RandevuTuru.Asi && r.Tarih >= an
                         && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Geldi))
                .Select(r => r.HayvanId)
                .ToHashSet();

            var bekleyenler = asiKayitlari
                .Where(a => !randevusuOlanlar.Contains(a.HayvanId))
                .DistinctBy(a => a.HayvanId)
                .Select(a => a.Hayvan.Ad)
                .ToList();

            var haftaSonu = haftaBasi.AddDays(7);
            var randevular = db.Randevular.AsNoTracking()
                .Where(r => r.Tarih >= haftaBasi && r.Tarih < haftaSonu)
                .ToList();

            return new TakvimOnerisi(TakvimOneriKurali.OneriYaz(randevular, bekleyenler, haftaBasi, an),
                                     TakvimOneriKurali.BosSaatler(randevular, haftaBasi, an));
        });
    }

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

            // Saat değiştirilirse (formdan ya da takvimde sürükleyerek) yeni saat geçmişte olamaz.
            if (randevu.Tarih != mevcut.Tarih)
            {
                if (mevcut.Durum == RandevuDurumu.Muayenede)
                    throw new GecersizVeriException("Tarih", "Muayenesi süren randevunun saati değiştirilemez.");
                if (randevu.Tarih < DateTime.Now.AddMinutes(-5))
                    throw new GecersizVeriException("Tarih", "Randevu geçmiş bir saate alınamaz.");
            }
        }

        if (randevu.Durum != RandevuDurumu.Iptal)
            CakismaKontrolu(db, randevu, veteriner);
    }

    /// <summary>
    /// Aynı saatlerde ne hekimin ne de hastanın (başka hekimde bile olsa) iptal edilmemiş başka bir randevusu olabilir.
    /// </summary>
    private static void CakismaKontrolu(VetNovaDbContext db, Randevu randevu, Veteriner veteriner)
    {
        // Önce hekimin ve hastanın o günün çevresindeki randevularını çeker, çakışmayı C# tarafında hesaplar.
        var aralikBasi = randevu.Tarih.Date.AddDays(-1);
        var aralikSonu = randevu.Tarih.Date.AddDays(2);

        var cakisanlar = db.Randevular.AsNoTracking()
            .Include(r => r.Hayvan)
            .Include(r => r.Veteriner)
            .Where(r => (r.VeterinerId == randevu.VeterinerId || r.HayvanId == randevu.HayvanId)
                     && r.Id != randevu.Id
                     && r.Durum != RandevuDurumu.Iptal
                     && r.Tarih >= aralikBasi && r.Tarih < aralikSonu)
            .ToList()
            .Where(r => r.Tarih < randevu.BitisZamani && randevu.Tarih < r.BitisZamani)
            .OrderBy(r => r.Tarih)
            .ToList();

        if (cakisanlar.FirstOrDefault(r => r.HayvanId == randevu.HayvanId) is { } hastanin)
            throw new GecersizVeriException("Tarih",
                $"{hastanin.Hayvan.Ad} için {hastanin.Tarih:HH:mm}–{hastanin.BitisZamani:HH:mm} arasında zaten bir randevu var " +
                $"({hastanin.Veteriner.GosterimAdi()}). Lütfen başka bir saat seçin.");

        if (cakisanlar.FirstOrDefault() is { } hekimin)
            throw new GecersizVeriException("Tarih",
                $"{veteriner.GosterimAdi()} {hekimin.Tarih:HH:mm}–{hekimin.BitisZamani:HH:mm} arasında " +
                $"başka bir randevuda ({hekimin.Hayvan.Ad}). Lütfen başka bir saat seçin.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Randevu randevu)
    {
        if (db.Muayeneler.Any(m => m.RandevuId == randevu.Id))
            throw new GecersizVeriException("Bu randevudan muayene yapılmış; silinemez. Gerekirse randevuyu iptal edin.");
    }
}
