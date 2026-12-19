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

    /// <summary>
    /// Faturalar ekranının listesi: tarih aralığı, durum ve arama metnine göre süzülür, en yeni fatura önce.
    /// Arama hasta adında, sahip adında ve fatura numarasında yapılır.
    /// </summary>
    /// <param name="bugun">Testler "bugün"ü sabitleyebilsin diye; verilmezse gerçek bugün.</param>
    public List<FaturaListesiSatiri> Ara(FaturaTarihAraligi aralik = FaturaTarihAraligi.Tumu, FaturaDurumu? durum = null,
                                          string? aranan = null, DateTime? bugun = null)
        => Calistir(db =>
        {
            var sorgu = db.Faturalar.AsNoTracking();
            if (AralikBaslangici(aralik, bugun ?? DateTime.Today) is { } baslangic)
                sorgu = sorgu.Where(f => f.Tarih >= baslangic);
            if (durum is { } d)
                sorgu = sorgu.Where(f => f.Durum == d);

            var satirlar = sorgu
                .OrderByDescending(f => f.Tarih).ThenByDescending(f => f.Id)
                .Select(f => new
                {
                    f.Id, f.Tarih, f.Toplam, f.Odenen, f.Durum,
                    HastaAdi = f.Muayene.Hayvan.Ad, f.Muayene.Hayvan.Tur, SahipAdi = f.Muayene.Hayvan.Sahip.AdSoyad,
                })
                .ToList()
                .Select(f => new FaturaListesiSatiri
                {
                    Id = f.Id, FaturaNo = Fatura.NumaraUret(f.Tarih, f.Id), Tarih = f.Tarih,
                    HastaAdi = f.HastaAdi, HastaTuru = f.Tur, SahipAdi = f.SahipAdi,
                    Toplam = f.Toplam, Odenen = f.Odenen, Kalan = f.Toplam - f.Odenen, Durum = f.Durum,
                })
                .ToList();

            // Türkçe harfler (İ/ı) veritabanında doğru eşleşmeyebildiği için arama bellekte yapılır (HastaListesi gibi).
            var metin = Kucult(aranan);
            return metin.Length == 0
                ? satirlar
                : satirlar.Where(s => Kucult(string.Join(" ", s.FaturaNo, s.HastaAdi, s.SahipAdi)).Contains(metin)).ToList();
        });

    /// <summary>Tarih filtresinin başlangıç günü (Tümü için null).</summary>
    public static DateTime? AralikBaslangici(FaturaTarihAraligi aralik, DateTime bugun) => aralik switch
    {
        FaturaTarihAraligi.Bugun => bugun.Date,
        FaturaTarihAraligi.Son7Gun => bugun.Date.AddDays(-6),
        FaturaTarihAraligi.BuAy => new DateTime(bugun.Year, bugun.Month, 1),
        FaturaTarihAraligi.Son3Ay => bugun.Date.AddMonths(-3),
        FaturaTarihAraligi.BuYil => new DateTime(bugun.Year, 1, 1),
        _ => null,
    };

    /// <summary>Faturanın ekranda ve PDF'te gösterilecek tüm bilgisi (hasta, sahip, hekim, kalemler).</summary>
    public FaturaDetayi DetayGetir(int faturaId)
        => Calistir(db =>
        {
            var f = db.Faturalar.AsNoTracking()
                .Include(x => x.Muayene).ThenInclude(m => m.Hayvan).ThenInclude(h => h.Sahip)
                .Include(x => x.Muayene).ThenInclude(m => m.Veteriner)
                .Include(x => x.Muayene).ThenInclude(m => m.Kalemler).ThenInclude(k => k.Hizmet)
                .FirstOrDefault(x => x.Id == faturaId) ?? throw Bulunamadi();

            var m = f.Muayene;
            return new FaturaDetayi
            {
                FaturaId = f.Id, FaturaNo = f.FaturaNo, Tarih = f.Tarih, Durum = f.Durum,
                Toplam = f.Toplam, Odenen = f.Odenen, Kalan = f.Kalan,
                MuayeneId = m.Id, MuayeneTarihi = m.Tarih, Sikayet = m.Sikayet, HekimAdi = m.Veteriner.GosterimAdi(),
                HastaAdi = m.Hayvan.Ad, HastaTuru = m.Hayvan.Tur.GorunenAd(), Irk = m.Hayvan.Irk,
                SahipAdi = m.Hayvan.Sahip.GosterimAdi(), SahipTelefon = m.Hayvan.Sahip.Telefon, SahipAdres = m.Hayvan.Sahip.Adres,
                Kalemler = m.Kalemler.OrderBy(k => k.Id).Select(k => new FaturaKalemi
                {
                    Ad = k.Hizmet.Ad,
                    TurAdi = k.Hizmet.TurAdi,
                    Doz = k.Doz,
                    Adet = k.Adet,
                    // Kalemde o günkü toplam saklanır; ilaçta birim fiyat toplam/adet, işlemde toplamın kendisidir.
                    BirimFiyat = k.Hizmet is Ilac ? Math.Round(k.Fiyat / k.Adet, 2) : k.Fiyat,
                    Tutar = k.Fiyat,
                }).ToList(),
            };
        });

    /// <summary>Muayenenin faturası (kesilmediyse null). Muayene ekranındaki "Faturaya git" bunu kullanır.</summary>
    public int? MuayeneninFaturasi(int muayeneId)
        => Calistir(db => db.Faturalar.Where(f => f.MuayeneId == muayeneId).Select(f => (int?)f.Id).FirstOrDefault());

    private static readonly System.Globalization.CultureInfo Turkce = new("tr-TR");

    private static string Kucult(string? metin) => (metin ?? string.Empty).Trim().ToLower(Turkce);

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

        // Fatura tarihi, kesildiği andaki zamandır; sonradan değiştirilirse fatura numarası ve kayıtlar tutarsızlaşır.
        if (fatura.Tarih != mevcut.Tarih)
            throw new GecersizVeriException("Fatura tarihi, fatura kesildikten sonra değiştirilemez.");
    }

    protected override void SilmedenOnceKontrol(VetNovaDbContext db, Fatura fatura)
    {
        if (fatura.Odenen > 0)
            throw new GecersizVeriException("Ödeme alınmış fatura silinemez.");
    }
}
