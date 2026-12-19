using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// İstatistik hesapları. Elle hesaplanabilen küçük bir veri, diğer testlerin kullanmadığı bir yıla (2015) konur;
/// eşitlik testleri ise örnek verinin tamamıyla Faturalar listesini ve ana ekranı karşılaştırır.
/// </summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class IstatistikServisiTestleri : VeritabaniTestiTemeli
{
    private static readonly DateTime Bugun = new(2015, 5, 20);
    private static TestVeritabani? _hazirlanan;

    private readonly IstatistikServisi _servis;

    public IstatistikServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _servis = new IstatistikServisi(Fabrika);
        if (!ReferenceEquals(_hazirlanan, vt)) // Her test için yeni nesne oluşur; veri bir kez eklenir
            VeriyiEkle();
        _hazirlanan = vt;
    }

    /// <summary>
    /// Mayıs: köpek 2 kez (biri günün son anında), kuş 1 kez; biri faturasız. Nisan: sınırın içinde 1, dışında 1 muayene.
    /// </summary>
    private void VeriyiEkle()
    {
        using var db = Fabrika();
        var sahip = new Sahip { AdSoyad = "İstatistik Sahibi", Telefon = "0555 777 00 01", OlusturmaTarihi = new DateTime(2015, 1, 1) };
        var kopek = new Hayvan { Sahip = sahip, Ad = "İstatköpek", Tur = HayvanTuru.Kopek, OlusturmaTarihi = new DateTime(2015, 4, 5) };
        var kus = new Hayvan { Sahip = sahip, Ad = "İstatkuş", Tur = HayvanTuru.Kus, OlusturmaTarihi = new DateTime(2015, 5, 10, 8, 0, 0) };
        var ahmet = db.Veterinerler.Single(v => v.AdSoyad == "Ahmet Kaya");
        var elif = db.Veterinerler.Single(v => v.AdSoyad == "Elif Demir");
        var genel = db.Hizmetler.Single(h => h.Ad == "Genel muayene");         // 750
        var pansuman = db.Hizmetler.Single(h => h.Ad == "Pansuman");           // 350
        var ilac = db.Hizmetler.Single(h => h.Ad == "Karprofen 50 mg tablet"); // 45 / adet

        void Ekle(Hayvan hayvan, Veteriner hekim, DateTime tarih, decimal? odenen, params (Hizmet Hizmet, int Adet)[] kalemler)
        {
            var m = new Muayene { Hayvan = hayvan, Veteriner = hekim, Tarih = tarih, Sikayet = "İstatistik testi" };
            foreach (var (hizmet, adet) in kalemler)
            {
                var kalem = new MuayeneKalemi { Hizmet = hizmet, Adet = adet };
                kalem.FiyatiHesapla();
                m.Kalemler.Add(kalem);
            }
            if (odenen is { } o)
            {
                m.Fatura = new Fatura { Tarih = tarih, Toplam = m.ToplamTutar() };
                if (o > 0)
                    m.Fatura.OdemeAl(o);
            }
            db.Muayeneler.Add(m);
        }

        Ekle(kopek, ahmet, new DateTime(2015, 4, 20, 23, 59, 0), 750, (genel, 1));
        Ekle(kopek, ahmet, new DateTime(2015, 4, 21), 0, (genel, 1));               // Karşılaştırmanın bir gün dışında
        Ekle(kopek, ahmet, new DateTime(2015, 5, 1), 1100, (genel, 1), (pansuman, 1));
        Ekle(kopek, ahmet, new DateTime(2015, 5, 20, 23, 59, 59), 100, (genel, 1), (ilac, 10)); // 1200, kısmi ödeme
        Ekle(kus, elif, new DateTime(2015, 5, 10, 9, 0, 0), null, (pansuman, 3));   // Faturası kesilmemiş
        db.SaveChanges();
    }

    [Fact]
    public void Bu_ay_kesilen_ve_odenen_ayri_hesaplanir()
    {
        var o = _servis.Getir(IstatistikDonemi.BuAy, Bugun);

        Assert.Equal(2, o.FaturaSayisi);
        Assert.Equal(2300, o.Kesilen.Simdiki);
        Assert.Equal(1200, o.Odenen.Simdiki);
        Assert.Equal(1100, o.Kalan);
        Assert.Equal(3, o.Muayene.Simdiki); // Faturası kesilmemiş muayene de sayılır
        Assert.Equal(1, o.YeniHasta.Simdiki);
    }

    [Fact]
    public void Onceki_donem_ayni_gunlerle_sinirlidir_ve_az_kayitta_yuzde_yoktur()
    {
        var o = _servis.Getir(IstatistikDonemi.BuAy, Bugun);

        Assert.Equal(1, o.Muayene.Onceki); // 21 Nisan'daki muayene sayılmaz
        Assert.Equal(750, o.Kesilen.Onceki);
        Assert.Null(o.Muayene.Yuzde);
        Assert.Null(o.Kesilen.Yuzde);
    }

    [Fact]
    public void Grafikler_hastayi_bir_kez_islemi_her_muayenede_sayar()
    {
        var o = _servis.Getir(IstatistikDonemi.BuAy, Bugun);

        Assert.Equal([new("Köpek", 1), new("Kuş", 1)], o.TureGoreHasta);
        // İlaç listede yok; adet (3 pansuman) değil, kaç muayenede yapıldığı sayılır.
        Assert.Equal([new("Genel muayene", 2), new("Pansuman", 2)], o.EnSikIslemler);
        Assert.Equal([new("Dr. Ahmet Kaya", 2), new("Dr. Elif Demir", 1)], o.HekimeGoreMuayene);
        Assert.Equal([1100m, 0m, 1200m], o.ParaDilimleri.Select(d => d.Kesilen));
        Assert.Equal([1100m, 0m, 100m], o.ParaDilimleri.Select(d => d.Odenen));
    }

    [Fact]
    public void Bos_donemde_listeler_bos_tutarlar_sifirdir()
    {
        var o = _servis.Getir(IstatistikDonemi.BuYil, new DateTime(2010, 6, 1));

        Assert.Equal(0, o.FaturaSayisi);
        Assert.Equal(0, o.Kesilen.Simdiki + o.Odenen.Simdiki + o.Muayene.Simdiki + o.YeniHasta.Simdiki);
        Assert.Empty(o.TureGoreHasta);
        Assert.Empty(o.EnSikIslemler);
        Assert.Empty(o.HekimeGoreMuayene);
        Assert.All(o.ParaDilimleri, d => Assert.Equal(0, d.Kesilen));
        Assert.Equal("önceki dönemde kayıt yok", o.Muayene.Metin(s => s.ToString("0")));
    }

    [Theory]
    [InlineData(IstatistikDonemi.BuAy, FaturaTarihAraligi.BuAy)]
    [InlineData(IstatistikDonemi.Son3Ay, FaturaTarihAraligi.Son3Ay)]
    [InlineData(IstatistikDonemi.BuYil, FaturaTarihAraligi.BuYil)]
    public void Kartlar_grafikler_ve_faturalar_listesi_ayni_toplami_verir(IstatistikDonemi donem, FaturaTarihAraligi filtre)
    {
        var o = _servis.Getir(donem);
        var liste = FaturaListeToplami.Hesapla(new FaturaServisi(Fabrika).Ara(filtre));

        Assert.True(o.FaturaSayisi > 0);
        Assert.Equal(new FaturaListeToplami(o.FaturaSayisi, o.Kesilen.Simdiki, o.Odenen.Simdiki), liste);
        Assert.Equal(o.Kesilen.Simdiki, o.ParaDilimleri.Sum(d => d.Kesilen));
        Assert.Equal(o.Odenen.Simdiki, o.ParaDilimleri.Sum(d => d.Odenen));
        Assert.Equal(o.Muayene.Simdiki, o.HekimeGoreMuayene.Sum(h => h.Sayi));
    }

    [Fact]
    public void Yeni_hasta_ana_ekranla_aynidir()
        => Assert.Equal(new OzetServisi(Fabrika).PanoyuGetir().BuAyYeniHastaSayisi,
                        (int)_servis.Getir(IstatistikDonemi.BuAy).YeniHasta.Simdiki);
}
