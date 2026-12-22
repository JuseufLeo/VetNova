using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Data.Depolar;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Muayene ekranının işlemleri: başlatma, işlem/ilaç ekleme, yapay zeka kaydı, tamamlama.</summary>
public class MuayeneServisi : BaseServis<Muayene>
{
    public MuayeneServisi(Func<VetNovaDbContext>? contextFabrikasi = null)
        : base(contextFabrikasi)
    {
    }

    protected override string VarlikAdi => "Muayene";

    protected override List<Muayene> ListeyiGetir(VetNovaDbContext db, IRepository<Muayene> depo)
        => depo.Listele(null, m => m.Hayvan, m => m.Veteriner).OrderByDescending(m => m.Tarih).ToList();

    // ---------- Başlatma ----------

    /// <summary>Randevusu olan hasta için muayene açar; randevu "Muayenede" olur.</summary>
    public Muayene RandevudanBaslat(int randevuId)
        => Calistir(db =>
        {
            var randevu = db.Randevular.Find(randevuId)
                ?? throw new GecersizVeriException("Randevu bulunamadı. Silinmiş olabilir; listeyi yenileyin.");

            if (db.Muayeneler.Any(m => m.RandevuId == randevuId))
                throw new GecersizVeriException("Bu randevu için muayene zaten başlatılmış.");

            RandevuDurumKurallari.GecisiKontrolEt(randevu.Durum, RandevuDurumu.Muayenede);
            randevu.Durum = RandevuDurumu.Muayenede;

            var muayene = new Muayene
            {
                HayvanId = randevu.HayvanId,
                VeterinerId = randevu.VeterinerId,
                RandevuId = randevu.Id,
                Tarih = DateTime.Now,
                Sikayet = randevu.Neden,
            };
            new Repository<Muayene>(db).Ekle(muayene); // Randevunun yeni durumu da aynı anda kaydedilir.
            return muayene;
        });

    /// <summary>Randevusuz gelen (acil) hasta için muayene açar.</summary>
    public Muayene AcilMuayeneBaslat(int hayvanId, int veterinerId, string? sikayet)
        => Calistir(db =>
        {
            if (!db.Hayvanlar.Any(h => h.Id == hayvanId))
                throw new GecersizVeriException("Hayvan", "Lütfen muayene edilecek hastayı seçin.");
            if (!db.Veterinerler.Any(v => v.Id == veterinerId))
                throw new GecersizVeriException("Veteriner", "Lütfen muayeneyi yapan veterineri seçin.");

            var muayene = new Muayene { HayvanId = hayvanId, VeterinerId = veterinerId, Tarih = DateTime.Now, Sikayet = sikayet };
            new Repository<Muayene>(db).Ekle(muayene);
            return muayene;
        });

    /// <summary>
    /// Muayene ekranının açılışı: randevunun muayenesi daha önce başlatıldıysa aynı muayene döner
    /// (ekrandan çıkıp geri gelince yazılanlar kaybolmaz), başlatılmadıysa yeni muayene açılır ve randevu "Muayenede" olur.
    /// </summary>
    public int RandevudanAc(int randevuId)
    {
        var acik = Calistir(db => db.Muayeneler.Where(m => m.RandevuId == randevuId).Select(m => (int?)m.Id).FirstOrDefault());
        return acik ?? RandevudanBaslat(randevuId).Id;
    }

    /// <summary>
    /// Hasta kartındaki "Muayene başlat": hastanın bugün açık (Bekliyor / Geldi / Muayenede) bir randevusu varsa
    /// onun muayenesi açılır; yoksa bugün açılmış, henüz bitmemiş randevusuz muayenesi; o da yoksa yeni acil muayene.
    /// </summary>
    public int HastaIcinAc(int hayvanId, int veterinerId)
    {
        var bugun = DateTime.Today;
        var randevuId = Calistir(db => db.Randevular
            .Where(r => r.HayvanId == hayvanId && r.Tarih >= bugun && r.Tarih < bugun.AddDays(1)
                     && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Geldi || r.Durum == RandevuDurumu.Muayenede))
            .OrderBy(r => r.Tarih)
            .Select(r => (int?)r.Id)
            .FirstOrDefault());
        if (randevuId is not null)
            return RandevudanAc(randevuId.Value);

        var acil = Calistir(db => db.Muayeneler
            .Where(AcilMuayeneKurali.Acik)
            .Where(m => m.HayvanId == hayvanId && m.Tarih >= bugun)
            .Select(m => (int?)m.Id)
            .FirstOrDefault());
        return acil ?? AcilMuayeneBaslat(hayvanId, veterinerId, null).Id;
    }

    /// <summary>
    /// Ekrandaki alanları (vital değerler, şikayet, hekim notu, tanı, tedavi, hekim) kaydeder.
    /// Kilo girildiyse hastanın güncel kilosu da güncellenir. Yapay zeka metinlerine dokunmaz.
    /// </summary>
    public void FormuKaydet(int muayeneId, MuayeneFormu form)
        => Calistir(db =>
        {
            var muayene = db.Muayeneler.Include(m => m.Hayvan).FirstOrDefault(m => m.Id == muayeneId) ?? throw Bulunamadi();
            if (!db.Veterinerler.Any(v => v.Id == form.VeterinerId))
                throw new GecersizVeriException("Hekim", "Lütfen muayeneyi yapan hekimi seçin.");

            // Doğrulamalar varlıkların property'lerinde (kapsülleme): hatalı değer GecersizVeriException fırlatır.
            muayene.VeterinerId = form.VeterinerId;
            muayene.Sikayet = Temiz(form.Sikayet);
            muayene.HekimNotu = Temiz(form.HekimNotu);
            muayene.Tani = Temiz(form.Tani);
            muayene.Tedavi = Temiz(form.Tedavi);
            muayene.Kilo = form.Kilo;
            muayene.Ates = form.Ates;
            muayene.Nabiz = form.Nabiz;
            muayene.Solunum = form.Solunum;
            if (form.Kilo is { } kilo)
                muayene.Hayvan.Kilo = kilo;
            db.SaveChanges();
        });

    /// <summary>
    /// Alanları tek tek kaydeder: kurala uymayan değer atlanır (eski hali kalır), diğerleri kaydedilir. Otomatik kayıtta ve
    /// ekrandan çıkarken kullanılır; böylece tek bir hatalı değer yüzünden hekimin yazdıkları kaybolmaz.
    /// </summary>
    /// <param name="atlanacaklar">Ekranda sayıya çevrilemeyen alanlar (ör. "Ateş"); bunlara dokunulmaz.</param>
    /// <returns>Kaydedilemeyen değerlerin uyarıları (hepsi kaydedildiyse boş).</returns>
    public List<GecersizVeriException> GecerliOlanlariKaydet(int muayeneId, MuayeneFormu form, IReadOnlyCollection<string>? atlanacaklar = null)
        => Calistir(db =>
        {
            var muayene = db.Muayeneler.Include(m => m.Hayvan).FirstOrDefault(m => m.Id == muayeneId) ?? throw Bulunamadi();
            var hatalar = new List<GecersizVeriException>();

            Dene("Hekim", () =>
            {
                if (!db.Veterinerler.Any(v => v.Id == form.VeterinerId))
                    throw new GecersizVeriException("Hekim", "Lütfen muayeneyi yapan hekimi seçin.");
                muayene.VeterinerId = form.VeterinerId;
            });
            Dene("Şikayet", () => muayene.Sikayet = Temiz(form.Sikayet));
            Dene("Hekim notu", () => muayene.HekimNotu = Temiz(form.HekimNotu));
            Dene("Tanı", () => muayene.Tani = Temiz(form.Tani));
            Dene("Tedavi", () => muayene.Tedavi = Temiz(form.Tedavi));
            Dene("Ateş", () => muayene.Ates = form.Ates);
            Dene("Nabız", () => muayene.Nabiz = form.Nabiz);
            Dene("Solunum", () => muayene.Solunum = form.Solunum);
            Dene("Kilo", () =>
            {
                muayene.Kilo = form.Kilo;
                if (form.Kilo is { } kilo)
                    muayene.Hayvan.Kilo = kilo;
            });
            return hatalar;

            void Dene(string alan, Action ata)
            {
                if (atlanacaklar?.Contains(alan) == true)
                    return;
                try
                {
                    ata();
                    db.SaveChanges();
                }
                catch (GecersizVeriException hata)
                {
                    hatalar.Add(hata);
                    // Yarım kalan değişiklik geri alınır ki sonraki alanların kaydını engellemesin.
                    foreach (var kayit in db.ChangeTracker.Entries().Where(k => k.State == EntityState.Modified))
                        kayit.CurrentValues.SetValues(kayit.OriginalValues);
                }
            }
        });

    private static string? Temiz(string? metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    // ---------- Okuma ----------

    /// <summary>
    /// Muayene ekranındaki "Bekleyen hastalar" listesi, saate göre: o günün bitmemiş randevuları (Bekliyor / Geldi / Muayenede)
    /// ve henüz bitmemiş acil muayeneler. Tamamlanan ve iptal edilenler listede yer almaz.
    /// </summary>
    public List<BekleyenHasta> BekleyenHastalar(DateTime gun)
        => Calistir(db =>
        {
            DateTime baslangic = gun.Date, bitis = baslangic.AddDays(1);
            var randevular = db.Randevular.AsNoTracking()
                .Include(r => r.Hayvan).ThenInclude(h => h.Sahip)
                .Include(r => r.Veteriner)
                .Where(r => r.Tarih >= baslangic && r.Tarih < bitis
                         && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Geldi || r.Durum == RandevuDurumu.Muayenede))
                .ToList()
                .Select(r => new BekleyenHasta
                {
                    RandevuId = r.Id, Durum = r.Durum, Saat = r.Tarih,
                    HastaAdi = r.Hayvan.Ad, HastaTuru = r.Hayvan.Tur, SahipAdi = r.Hayvan.Sahip.AdSoyad,
                    Neden = r.Neden ?? string.Empty, HekimAdi = r.Veteriner.GosterimAdi(),
                });
            var aciller = db.Muayeneler.AsNoTracking()
                .Include(m => m.Hayvan).ThenInclude(h => h.Sahip)
                .Include(m => m.Veteriner)
                .Where(AcilMuayeneKurali.Acik)
                .Where(m => m.Tarih >= baslangic && m.Tarih < bitis)
                .ToList()
                .Select(m => new BekleyenHasta
                {
                    AcilMuayeneId = m.Id, Saat = m.Tarih,
                    HastaAdi = m.Hayvan.Ad, HastaTuru = m.Hayvan.Tur, SahipAdi = m.Hayvan.Sahip.AdSoyad,
                    Neden = m.Sikayet ?? "Randevusuz geldi", HekimAdi = m.Veteriner.GosterimAdi(),
                });
            return randevular.Concat(aciller).OrderBy(b => b.Saat).ToList();
        });

    /// <summary>Muayene ekranı için tüm ayrıntılarıyla tek muayene.</summary>
    public Muayene DetayGetir(int muayeneId)
        => Calistir(db => DetaySorgusu(db).FirstOrDefault(m => m.Id == muayeneId) ?? throw Bulunamadi());

    /// <summary>
    /// Hastanın önceki ziyaretleri, yeniden eskiye ("Önceki ziyaretler" kartları ve yapay zekanın okuyacağı geçmiş).
    /// Açık olan muayene listeye dahil edilmez.
    /// </summary>
    public List<Muayene> OncekiZiyaretler(int hayvanId, int? haricMuayeneId = null)
        => Calistir(db => DetaySorgusu(db)
            .Where(m => m.HayvanId == hayvanId && m.Id != haricMuayeneId)
            .OrderByDescending(m => m.Tarih)
            .ToList());

    private static IQueryable<Muayene> DetaySorgusu(VetNovaDbContext db)
        => db.Muayeneler.AsNoTracking()
            .AsSplitQuery()
            .Include(m => m.Hayvan).ThenInclude(h => h.Sahip)
            .Include(m => m.Veteriner)
            .Include(m => m.Randevu)
            .Include(m => m.Kalemler).ThenInclude(k => k.Hizmet)
            .Include(m => m.Fatura);

    // ---------- İşlem / ilaç kalemleri ----------

    /// <summary>Muayeneye işlem veya ilaç ekler; fiyat hizmetin kendi kuralıyla hesaplanır.</summary>
    public MuayeneKalemi KalemEkle(int muayeneId, int hizmetId, int adet = 1, string? doz = null)
        => Calistir(db =>
        {
            if (!db.Muayeneler.Any(m => m.Id == muayeneId))
                throw Bulunamadi();
            FaturaKesilmemisOlmali(db, muayeneId);

            var hizmet = db.Hizmetler.Find(hizmetId)
                ?? throw new GecersizVeriException("Hizmet", "Lütfen bir işlem veya ilaç seçin.");

            var kalem = new MuayeneKalemi { MuayeneId = muayeneId, Hizmet = hizmet, Adet = adet, Doz = doz };
            kalem.FiyatiHesapla();
            new Repository<MuayeneKalemi>(db).Ekle(kalem);
            return kalem;
        });

    public void KalemSil(int kalemId)
        => Calistir(db =>
        {
            var kalem = db.MuayeneKalemleri.Find(kalemId)
                ?? throw new GecersizVeriException("Silinecek işlem bulunamadı. Listeyi yenileyin.");
            FaturaKesilmemisOlmali(db, kalem.MuayeneId);
            new Repository<MuayeneKalemi>(db).Sil(kalemId);
        });

    private static void FaturaKesilmemisOlmali(VetNovaDbContext db, int muayeneId)
    {
        if (db.Faturalar.Any(f => f.MuayeneId == muayeneId))
            throw new GecersizVeriException("Faturası kesilmiş muayenenin işlemleri ve ilaçları değiştirilemez.");
    }

    // ---------- Yapay zeka ve tamamlama ----------

    /// <summary>
    /// Yapay zekanın hazırladığı tıbbi kaydı ve sahip mesajını kaydeder.
    /// Hekim onaylamadıysa hiçbir şey kaydedilmez ("Onayla ve kayda ekle" butonu).
    /// </summary>
    public void YapayZekaCiktisiniKaydet(int muayeneId, string? tibbiKayit, string? sahipMesaji, bool hekimOnayladi)
        => Calistir(db =>
        {
            if (!hekimOnayladi)
                throw new GecersizVeriException("Yapay zeka çıktısı hekim onayı olmadan kaydedilemez.");
            if (string.IsNullOrWhiteSpace(tibbiKayit) && string.IsNullOrWhiteSpace(sahipMesaji))
                throw new GecersizVeriException("Kaydedilecek yapay zeka metni boş.");

            var muayene = db.Muayeneler.Find(muayeneId) ?? throw Bulunamadi();
            muayene.YzTibbiKayit = tibbiKayit?.Trim();
            muayene.YzSahipMesaji = sahipMesaji?.Trim();
            db.SaveChanges();
        });

    /// <summary>Muayeneyi bitirir: tanı zorunludur; randevusu varsa randevu "Tamamlandı" olur.</summary>
    public void Tamamla(int muayeneId)
        => Calistir(db =>
        {
            var muayene = db.Muayeneler.Find(muayeneId) ?? throw Bulunamadi();
            if (string.IsNullOrWhiteSpace(muayene.Tani))
                throw new GecersizVeriException("Tanı", "Muayeneyi tamamlamak için tanı girilmelidir.");

            if (muayene.RandevuId is not null)
            {
                var randevu = db.Randevular.Find(muayene.RandevuId);
                if (randevu is not null && randevu.Durum == RandevuDurumu.Muayenede)
                    randevu.Durum = RandevuDurumu.Tamamlandi;
            }
            db.SaveChanges();
        });

    // ---------- Kurallar ----------

    protected override void KaydetmedenOnceKontrol(VetNovaDbContext db, Muayene muayene, Muayene? mevcut)
    {
        if (mevcut is null)
            throw new GecersizVeriException("Yeni muayene \"Randevudan başlat\" ya da \"Acil muayene\" ile açılmalıdır.");

        if (muayene.HayvanId != mevcut.HayvanId || muayene.RandevuId != mevcut.RandevuId)
            throw new GecersizVeriException("Muayenenin hastası ve randevusu sonradan değiştirilemez.");

        // Yapay zeka metinleri sadece hekim onayıyla (YapayZekaCiktisiniKaydet) değişebilir.
        if (muayene.YzTibbiKayit != mevcut.YzTibbiKayit || muayene.YzSahipMesaji != mevcut.YzSahipMesaji)
            throw new GecersizVeriException("Yapay zeka metinleri yalnızca hekim onayıyla (\"Onayla ve kayda ekle\") kaydedilebilir.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Muayene muayene)
    {
        if (db.Faturalar.Any(f => f.MuayeneId == muayene.Id))
            throw new GecersizVeriException("Faturası kesilmiş muayene silinemez. Mali kayıtlar korunmalıdır.");

        // Muayene silinince bağlı randevu "Geldi" durumuna döner; hasta yeniden muayeneye alınabilir.
        if (muayene.RandevuId is not null && db.Randevular.Find(muayene.RandevuId) is { } randevu)
            randevu.Durum = RandevuDurumu.Geldi;
    }
}
