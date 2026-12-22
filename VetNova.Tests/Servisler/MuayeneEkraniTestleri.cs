using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Muayene ekranının kullandığı servis işlemleri: açma, formu kaydetme, kural uyarıları, fatura ve süre sınırı.</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class MuayeneEkraniTestleri : VeritabaniTestiTemeli
{
    private readonly MuayeneServisi _muayeneler;
    private readonly RandevuServisi _randevular;

    public MuayeneEkraniTestleri(TestVeritabani vt) : base(vt)
    {
        _muayeneler = new MuayeneServisi(Fabrika);
        _randevular = new RandevuServisi(Fabrika);
    }

    private Randevu RandevuVer(string hayvan, int gunSonra)
    {
        var randevu = new Randevu { HayvanId = HayvanId(hayvan), VeterinerId = DrAhmet, Tarih = GunSonra(gunSonra, 11), Neden = "Kontrol" };
        _randevular.Ekle(randevu);
        return randevu;
    }

    [Fact]
    public void Randevudan_ac_ikinci_kez_ayni_muayeneyi_dondurur_ve_durum_muayenede_olur()
    {
        var randevu = RandevuVer("Karamel", 53);

        var ilk = _muayeneler.RandevudanAc(randevu.Id);
        var ikinci = _muayeneler.RandevudanAc(randevu.Id);

        Assert.Equal(ilk, ikinci);
        Assert.Equal(RandevuDurumu.Muayenede, _randevular.Getir(randevu.Id).Durum);
    }

    [Fact]
    public void Form_kaydedilir_kilo_hastaya_da_yazilir_tamamlayinca_randevu_tamamlandi_olur()
    {
        var randevu = RandevuVer("Boncuk", 54);
        var id = _muayeneler.RandevudanAc(randevu.Id);

        _muayeneler.FormuKaydet(id, new MuayeneFormu
        {
            VeterinerId = DrElif, Sikayet = "  Kontrol  ", HekimNotu = "genel durum iyi", Tani = "Sağlıklı",
            Kilo = 3.1m, Ates = 38.6m, Nabiz = 110, Solunum = 24,
        });
        _muayeneler.Tamamla(id);

        var muayene = _muayeneler.DetayGetir(id);
        Assert.Equal("Kontrol", muayene.Sikayet);
        Assert.Equal(DrElif, muayene.VeterinerId);
        Assert.Equal(38.6m, muayene.Ates);
        Assert.Equal(3.1m, muayene.Hayvan.Kilo);
        Assert.Equal(RandevuDurumu.Tamamlandi, _randevular.Getir(randevu.Id).Durum);
    }

    [Fact]
    public void Hasta_icin_ac_ikinci_kez_ayni_muayeneyi_acar()
    {
        // Hasta kartındaki "Muayene başlat"a iki kez basılınca iki ayrı (acil) muayene oluşmamalı.
        var ilk = _muayeneler.HastaIcinAc(HayvanId("Pamuk"), DrAhmet);
        var ikinci = _muayeneler.HastaIcinAc(HayvanId("Pamuk"), DrAhmet);

        Assert.Equal(ilk, ikinci);
        Assert.Equal(HayvanId("Pamuk"), _muayeneler.DetayGetir(ilk).HayvanId);
    }

    [Fact]
    public void Bekleyen_listesi_durumu_guncel_gosterir_tamamlanan_ve_iptal_dusurulur()
    {
        var gun = DateTime.Today.AddDays(57);
        var randevu = RandevuVer("Karamel", 57);
        BekleyenHasta? Satir() => _muayeneler.BekleyenHastalar(gun).SingleOrDefault(b => b.RandevuId == randevu.Id);

        Assert.Equal(("Karamel", "Bekliyor", false), (Satir()!.HastaAdi, Satir()!.DurumAdi, Satir()!.Muayenede));
        _randevular.DurumDegistir(randevu.Id, RandevuDurumu.Geldi);
        Assert.Equal("Geldi", Satir()!.DurumAdi);

        var id = _muayeneler.RandevudanAc(randevu.Id);
        _muayeneler.FormuKaydet(id, new MuayeneFormu { VeterinerId = DrAhmet, Tani = "Sağlıklı" });
        Assert.Equal("Muayenede", Satir()!.DurumAdi); // Randevulu hasta, tanısı yazılsa da tamamlanana kadar listede kalır

        _muayeneler.Tamamla(id);
        Assert.Null(Satir());

        var iptal = RandevuVer("Boncuk", 58);
        _randevular.DurumDegistir(iptal.Id, RandevuDurumu.Iptal);
        Assert.DoesNotContain(_muayeneler.BekleyenHastalar(gun.AddDays(1)), b => b.RandevuId == iptal.Id);
    }

    [Fact]
    public void Acil_muayene_tanisi_yazilana_kadar_bekleyen_listesinde_durur()
    {
        var acil = _muayeneler.AcilMuayeneBaslat(HayvanId("Boncuk"), DrElif, null);
        BekleyenHasta? Satir() => _muayeneler.BekleyenHastalar(acil.Tarih).SingleOrDefault(b => b.AcilMuayeneId == acil.Id);

        Assert.Equal(("Acil", "Randevusuz geldi", true), (Satir()!.DurumAdi, Satir()!.Neden, Satir()!.Muayenede));
        Assert.False(AcilMuayeneKurali.BitmisSayilir(acil.RandevuId, " ", faturaVar: false));

        _muayeneler.FormuKaydet(acil.Id, new MuayeneFormu { VeterinerId = DrElif, Tani = "Sağlıklı" });

        Assert.Null(Satir());
        Assert.True(AcilMuayeneKurali.BitmisSayilir(acil.RandevuId, "Sağlıklı", faturaVar: false));
        Assert.False(AcilMuayeneKurali.BitmisSayilir(randevuId: 1, "Sağlıklı", faturaVar: true)); // Randevuluda duruma bakılır
    }

    [Fact]
    public void Bekleyen_hasta_yoksa_liste_bostur()
        => Assert.Empty(_muayeneler.BekleyenHastalar(DateTime.Today.AddYears(3)));

    [Fact]
    public void Hatali_vital_deger_anlasilir_hata_verir_ve_kaydedilmez()
    {
        var acik = _muayeneler.AcilMuayeneBaslat(HayvanId("Pamuk"), DrElif, "Kontrol");

        var hata = Assert.Throws<GecersizVeriException>(() =>
            _muayeneler.FormuKaydet(acik.Id, new MuayeneFormu { VeterinerId = DrElif, Ates = 52m }));

        Assert.Equal("Ateş", hata.AlanAdi);
        Assert.Null(_muayeneler.DetayGetir(acik.Id).Ates);
    }

    [Fact]
    public void Gecersiz_degerler_atlanir_digerleri_kaydedilir()
    {
        var acik = _muayeneler.AcilMuayeneBaslat(HayvanId("Karamel"), DrAhmet, "Kontrol");
        _muayeneler.FormuKaydet(acik.Id, new MuayeneFormu { VeterinerId = DrAhmet, Ates = 38.5m, Kilo = 5.2m, Nabiz = 120, Solunum = 25 });

        // Ateş aralık dışı, kilo sütuna sığmıyor, nabız ekranda sayı değil ("abc"): üçünün de eski değeri kalmalı.
        var hatalar = _muayeneler.GecerliOlanlariKaydet(acik.Id, new MuayeneFormu
        {
            VeterinerId = DrElif, Sikayet = "Öksürük", HekimNotu = "uzun not", Tani = "Bronşit", Tedavi = "İstirahat",
            Ates = 52m, Kilo = 99999m, Solunum = 30,
        }, ["Nabız"]);

        Assert.Equal(["Ateş", "Kilo"], hatalar.Select(h => h.AlanAdi));
        var m = _muayeneler.DetayGetir(acik.Id);
        Assert.Equal(("Öksürük", "uzun not", "Bronşit", "İstirahat"), (m.Sikayet, m.HekimNotu, m.Tani, m.Tedavi));
        Assert.Equal((38.5m, 5.2m, 120, 30), (m.Ates, m.Kilo, m.Nabiz, m.Solunum));
        Assert.Equal(DrElif, m.VeterinerId);
        Assert.Equal(5.2m, m.Hayvan.Kilo);
    }

    [Fact]
    public void Mia_demosunda_tekrarlayan_sikayet_ve_amoksisilin_alerji_uyarisi_cikar()
    {
        var acik = _muayeneler.AcilMuayeneBaslat(HayvanId("Mia"), DrAhmet, "Yine kusuyor, gastrit kontrolü");
        var asistan = new YapayZekaAsistani(new SahteYapayZeka("kullanılmamalı"), Fabrika);

        Assert.Contains(asistan.KuralUyarilari(acik.Id), u => u.Tur == UyariTuru.TekrarlayanSikayet);
        Assert.DoesNotContain(asistan.KuralUyarilari(acik.Id), u => u.Tur == UyariTuru.AlerjiCakismasi);

        _muayeneler.KalemEkle(acik.Id, HizmetId("Amoksisilin-klavulanat 250 mg tablet"), adet: 10, doz: "2x1");

        Assert.Contains(asistan.KuralUyarilari(acik.Id), u => u.Tur == UyariTuru.AlerjiCakismasi && u.Mesaj.Contains("amoksisilin"));
    }

    [Fact]
    public async Task Yapay_zeka_sure_sinirini_asarsa_anlasilir_mesaj_verir()
    {
        var acik = _muayeneler.AcilMuayeneBaslat(HayvanId("Duman"), DrAhmet, "Topallama");
        var asistan = new YapayZekaAsistani(new CevapVermeyenYapayZeka(), Fabrika);

        var hata = await Assert.ThrowsAsync<IslemHatasiException>(() =>
            asistan.MuayeneTaslagiHazirlaAsync(acik.Id, enFazlaBekleme: TimeSpan.FromMilliseconds(200)));

        Assert.Contains("cevap vermedi", hata.Message);
    }

    /// <summary>Hiç cevap vermeyen sağlayıcı: iptal edilene kadar bekler.</summary>
    private sealed class CevapVermeyenYapayZeka : YapayZekaServisiTemeli
    {
        public override string SaglayiciAdi => "Yavaş";
        protected override string UlasilamadiMesaji => "Ulaşılamadı.";

        protected override async Task<string> TamamlaAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
        {
            await Task.Delay(Timeout.Infinite, iptal);
            return string.Empty;
        }
    }
}
