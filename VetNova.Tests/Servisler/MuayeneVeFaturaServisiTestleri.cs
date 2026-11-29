using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Randevulu testler 50, 51, 52... gün sonrasını kullanır.</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class MuayeneVeFaturaServisiTestleri : VeritabaniTestiTemeli
{
    private readonly MuayeneServisi _muayeneler;
    private readonly FaturaServisi _faturalar;
    private readonly RandevuServisi _randevular;

    public MuayeneVeFaturaServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _muayeneler = new MuayeneServisi(Fabrika);
        _faturalar = new FaturaServisi(Fabrika);
        _randevular = new RandevuServisi(Fabrika);
    }

    private Randevu RandevuVer(string hayvan, int gunSonra)
    {
        var randevu = new Randevu { HayvanId = HayvanId(hayvan), VeterinerId = DrAhmet, Tarih = GunSonra(gunSonra, 10), Neden = "Kontrol muayenesi" };
        _randevular.Ekle(randevu);
        return randevu;
    }

    private Muayene AcilMuayene(string hayvan = "Karamel")
        => _muayeneler.AcilMuayeneBaslat(HayvanId(hayvan), DrAhmet, "Test şikayeti");

    [Fact]
    public void Randevudan_baslatilan_muayene_randevuyu_muayenede_yapar()
    {
        var randevu = RandevuVer("Karamel", 50);

        var muayene = _muayeneler.RandevudanBaslat(randevu.Id);

        Assert.Equal(randevu.Id, muayene.RandevuId);
        Assert.Equal("Kontrol muayenesi", muayene.Sikayet);
        Assert.Equal(RandevuDurumu.Muayenede, _randevular.Getir(randevu.Id).Durum);

        var hata = Assert.Throws<GecersizVeriException>(() => _muayeneler.RandevudanBaslat(randevu.Id));
        Assert.Contains("zaten", hata.Message);
    }

    [Fact]
    public void Kalem_fiyati_hizmetin_turune_gore_hesaplanir()
    {
        var muayene = AcilMuayene();

        var ilac = _muayeneler.KalemEkle(muayene.Id, HizmetId("Karprofen 50 mg tablet"), adet: 4, doz: "2x1");
        var islem = _muayeneler.KalemEkle(muayene.Id, HizmetId("Röntgen"), adet: 2);

        Assert.Equal(180, ilac.Fiyat);   // İlaç: 45 × 4
        Assert.Equal(1200, islem.Fiyat); // İşlem: adetten bağımsız
        Assert.Equal(1380, _muayeneler.DetayGetir(muayene.Id).ToplamTutar());
    }

    [Fact]
    public void Yapay_zeka_ciktisi_hekim_onayi_olmadan_kaydedilmez()
    {
        var muayene = AcilMuayene();

        var hata = Assert.Throws<GecersizVeriException>(() =>
            _muayeneler.YapayZekaCiktisiniKaydet(muayene.Id, "Anamnez: ...", "Merhaba ...", hekimOnayladi: false));
        Assert.Contains("hekim onayı", hata.Message);
        Assert.Null(_muayeneler.DetayGetir(muayene.Id).YzTibbiKayit);

        _muayeneler.YapayZekaCiktisiniKaydet(muayene.Id, "Anamnez: ...", "Merhaba ...", hekimOnayladi: true);
        Assert.Equal("Anamnez: ...", _muayeneler.DetayGetir(muayene.Id).YzTibbiKayit);
    }

    [Fact]
    public void Yapay_zeka_metni_normal_guncelleme_ile_degistirilemez()
    {
        var muayene = _muayeneler.Getir(AcilMuayene().Id);
        muayene.YzTibbiKayit = "Elle yazılmış metin";

        Assert.Throws<GecersizVeriException>(() => _muayeneler.Guncelle(muayene));
    }

    [Fact]
    public void Faturasi_kesilen_muayeneye_kalem_eklenemez_ve_muayene_silinemez()
    {
        var muayene = AcilMuayene();
        _muayeneler.KalemEkle(muayene.Id, HizmetId("Genel muayene"));

        var fatura = _faturalar.FaturaKes(muayene.Id);
        Assert.Equal(750, fatura.Toplam);

        Assert.Throws<GecersizVeriException>(() => _muayeneler.KalemEkle(muayene.Id, HizmetId("Pansuman")));
        var hata = Assert.Throws<GecersizVeriException>(() => _muayeneler.Sil(muayene.Id));
        Assert.Contains("Faturası kesilmiş muayene silinemez", hata.Message);
    }

    [Fact]
    public void Fatura_bos_muayeneye_kesilemez_ve_ikinci_kez_kesilemez()
    {
        var muayene = AcilMuayene();
        Assert.Throws<GecersizVeriException>(() => _faturalar.FaturaKes(muayene.Id));

        _muayeneler.KalemEkle(muayene.Id, HizmetId("Kontrol muayenesi"));
        _faturalar.FaturaKes(muayene.Id);

        var hata = Assert.Throws<GecersizVeriException>(() => _faturalar.FaturaKes(muayene.Id));
        Assert.Contains("zaten", hata.Message);
    }

    [Fact]
    public void Odeme_alininca_fatura_durumu_guncellenir()
    {
        var muayene = AcilMuayene();
        _muayeneler.KalemEkle(muayene.Id, HizmetId("Genel muayene"));
        var fatura = _faturalar.FaturaKes(muayene.Id);

        var kismen = _faturalar.OdemeAl(fatura.Id, 300);
        Assert.Equal(FaturaDurumu.KismenOdendi, kismen.Durum);
        Assert.Equal(450, kismen.Kalan);

        Assert.Throws<GecersizVeriException>(() => _faturalar.OdemeAl(fatura.Id, 1000));

        Assert.Equal(FaturaDurumu.Odendi, _faturalar.OdemeAl(fatura.Id, 450).Durum);
        Assert.DoesNotContain(_faturalar.BekleyenOdemeler(), f => f.Id == fatura.Id);
    }

    [Fact]
    public void Fatura_tutari_elle_degistirilemez()
    {
        var muayene = AcilMuayene();
        _muayeneler.KalemEkle(muayene.Id, HizmetId("Pansuman"));
        var fatura = _faturalar.Getir(_faturalar.FaturaKes(muayene.Id).Id);
        fatura.Toplam = 1;

        Assert.Throws<GecersizVeriException>(() => _faturalar.Guncelle(fatura));
    }

    [Fact]
    public void Tanisiz_muayene_tamamlanamaz_tamamlaninca_randevu_tamamlanir()
    {
        var randevu = RandevuVer("Boncuk", 51);
        var muayene = _muayeneler.RandevudanBaslat(randevu.Id);

        var hata = Assert.Throws<GecersizVeriException>(() => _muayeneler.Tamamla(muayene.Id));
        Assert.Equal("Tanı", hata.AlanAdi);

        var guncel = _muayeneler.Getir(muayene.Id);
        guncel.Tani = "Sağlıklı";
        _muayeneler.Guncelle(guncel);
        _muayeneler.Tamamla(muayene.Id);

        Assert.Equal(RandevuDurumu.Tamamlandi, _randevular.Getir(randevu.Id).Durum);
    }

    [Fact]
    public void Faturasiz_muayene_silinince_randevu_geldi_durumuna_doner()
    {
        var randevu = RandevuVer("Pamuk", 52);
        var muayene = _muayeneler.RandevudanBaslat(randevu.Id);

        _muayeneler.Sil(muayene.Id);

        Assert.Equal(RandevuDurumu.Geldi, _randevular.Getir(randevu.Id).Durum);
    }

    [Fact]
    public void Onceki_ziyaretler_acik_muayeneyi_icermez()
    {
        var acik = AcilMuayene("Duman");

        var onceki = _muayeneler.OncekiZiyaretler(HayvanId("Duman"), haricMuayeneId: acik.Id);

        Assert.DoesNotContain(onceki, m => m.Id == acik.Id);
        var topallama = Assert.Single(onceki, m => m.Tarih.Date == new DateTime(2026, 5, 12));
        Assert.Contains("topallama", topallama.Sikayet);
        Assert.All(topallama.Kalemler, k => Assert.NotNull(k.Hizmet));
    }
}
