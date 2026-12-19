using Microsoft.Extensions.Configuration;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Faturalar ekranının kullandığı arama, detay ve kurallar (ödeme, tarih kilidi, klinik bilgisi).</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class FaturaServisiTestleri : VeritabaniTestiTemeli
{
    private readonly MuayeneServisi _muayeneler;
    private readonly FaturaServisi _faturalar;

    public FaturaServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _muayeneler = new MuayeneServisi(Fabrika);
        _faturalar = new FaturaServisi(Fabrika);
    }

    /// <summary>Acil muayene açar, kalemleri ekler ve faturasını keser.</summary>
    private Fatura FaturaliMuayene(string hayvan, params (string Hizmet, int Adet)[] kalemler)
    {
        var muayene = _muayeneler.AcilMuayeneBaslat(HayvanId(hayvan), DrAhmet, "Fatura testi");
        foreach (var (hizmet, adet) in kalemler)
            _muayeneler.KalemEkle(muayene.Id, HizmetId(hizmet), adet);
        return _faturalar.FaturaKes(muayene.Id);
    }

    [Fact]
    public void Fatura_tarihi_kesildikten_sonra_degistirilemez()
    {
        var fatura = _faturalar.Getir(FaturaliMuayene("Karamel", ("Pansuman", 1)).Id);
        fatura.Tarih = fatura.Tarih.AddDays(-3);

        var hata = Assert.Throws<GecersizVeriException>(() => _faturalar.Guncelle(fatura));
        Assert.Contains("tarihi", hata.Message);
    }

    [Fact]
    public void Sifir_veya_eksi_odeme_alinmaz()
    {
        var fatura = FaturaliMuayene("Karamel", ("Genel muayene", 1));

        Assert.Throws<GecersizVeriException>(() => _faturalar.OdemeAl(fatura.Id, 0));
        Assert.Throws<GecersizVeriException>(() => _faturalar.OdemeAl(fatura.Id, -50));
        Assert.Throws<GecersizVeriException>(() => _faturalar.OdemeAl(fatura.Id, fatura.Toplam + 0.01m));
        Assert.Equal(0, _faturalar.Getir(fatura.Id).Odenen);
    }

    [Fact]
    public void Detay_hasta_sahip_hekim_ve_kalemleri_getirir()
    {
        var fatura = FaturaliMuayene("Duman", ("Karprofen 50 mg tablet", 4), ("Röntgen", 2));

        var detay = _faturalar.DetayGetir(fatura.Id);

        Assert.Equal(Fatura.NumaraUret(fatura.Tarih, fatura.Id), detay.FaturaNo);
        Assert.Equal("Duman", detay.HastaAdi);
        Assert.Equal("Can Yıldız", detay.SahipAdi);
        Assert.Equal("Dr. Ahmet Kaya", detay.HekimAdi);
        Assert.Equal(1380, detay.Toplam);
        Assert.Equal(1380, detay.Kalan);
        Assert.True(detay.OdemeAlinabilir);

        var ilac = detay.Kalemler.Single(k => k.Ad == "Karprofen 50 mg tablet");
        Assert.Equal(("İlaç", 4, 45m, 180m), (ilac.TurAdi, ilac.Adet, ilac.BirimFiyat, ilac.Tutar));
        var islem = detay.Kalemler.Single(k => k.Ad == "Röntgen");
        Assert.Equal(("İşlem", 1200m, 1200m), (islem.TurAdi, islem.BirimFiyat, islem.Tutar));
    }

    [Fact]
    public void Tamami_odenen_faturada_odeme_alinamaz()
    {
        var fatura = FaturaliMuayene("Karamel", ("Pansuman", 1));
        _faturalar.OdemeAl(fatura.Id, fatura.Toplam);

        var detay = _faturalar.DetayGetir(fatura.Id);
        Assert.Equal(FaturaDurumu.Odendi, detay.Durum);
        Assert.False(detay.OdemeAlinabilir);
        Assert.Throws<GecersizVeriException>(() => _faturalar.OdemeAl(fatura.Id, 1));
    }

    [Fact]
    public void Arama_durum_ve_metinle_suzer()
    {
        var fatura = FaturaliMuayene("Karamel", ("Genel muayene", 1));

        Assert.Contains(_faturalar.Ara(durum: FaturaDurumu.Odenmedi, aranan: "karamel"), s => s.Id == fatura.Id);
        Assert.DoesNotContain(_faturalar.Ara(durum: FaturaDurumu.Odendi, aranan: "karamel"), s => s.Id == fatura.Id);

        var numarayla = _faturalar.Ara(aranan: Fatura.NumaraUret(fatura.Tarih, fatura.Id));
        Assert.Equal(fatura.Id, Assert.Single(numarayla).Id);

        Assert.Empty(_faturalar.Ara(aranan: "böyle bir hasta yok"));
    }

    [Fact]
    public void Arama_turkce_harflerde_buyuk_kucuk_ayirmaz()
    {
        // Demo verisinde Duman'ın (sahibi Can Yıldız) faturası var.
        var sonuc = _faturalar.Ara(aranan: "YILDIZ");

        Assert.NotEmpty(sonuc);
        Assert.All(sonuc, s => Assert.Equal("Can Yıldız", s.SahipAdi));
    }

    [Fact]
    public void Bugun_filtresi_yalnizca_bugunun_faturalarini_getirir()
    {
        var fatura = FaturaliMuayene("Karamel", ("Pansuman", 1));

        var bugunkuler = _faturalar.Ara(FaturaTarihAraligi.Bugun);

        Assert.Contains(bugunkuler, s => s.Id == fatura.Id);
        Assert.All(bugunkuler, s => Assert.True(s.Tarih >= DateTime.Today));
        Assert.True(_faturalar.Ara().Count >= bugunkuler.Count);
    }

    [Fact]
    public void Tarih_araliklari_dogru_gunden_baslar()
    {
        var bugun = new DateTime(2026, 12, 18, 15, 30, 0);

        Assert.Null(FaturaServisi.AralikBaslangici(FaturaTarihAraligi.Tumu, bugun));
        Assert.Equal(new DateTime(2026, 12, 18), FaturaServisi.AralikBaslangici(FaturaTarihAraligi.Bugun, bugun));
        Assert.Equal(new DateTime(2026, 12, 12), FaturaServisi.AralikBaslangici(FaturaTarihAraligi.Son7Gun, bugun));
        Assert.Equal(new DateTime(2026, 12, 1), FaturaServisi.AralikBaslangici(FaturaTarihAraligi.BuAy, bugun));
        Assert.Equal(new DateTime(2026, 9, 18), FaturaServisi.AralikBaslangici(FaturaTarihAraligi.Son3Ay, bugun));
        Assert.Equal(new DateTime(2026, 1, 1), FaturaServisi.AralikBaslangici(FaturaTarihAraligi.BuYil, bugun));
    }

    [Fact]
    public void Muayenenin_faturasi_bulunur()
    {
        var fatura = FaturaliMuayene("Karamel", ("Pansuman", 1));
        var faturasiz = _muayeneler.AcilMuayeneBaslat(HayvanId("Boncuk"), DrAhmet, "Faturasız");

        Assert.Equal(fatura.Id, _faturalar.MuayeneninFaturasi(fatura.MuayeneId));
        Assert.Null(_faturalar.MuayeneninFaturasi(faturasiz.Id));
    }
}

public class KlinikBilgisiTestleri
{
    [Fact]
    public void Ayar_yoksa_demo_degerleri_kullanilir()
    {
        var bos = new ConfigurationBuilder().Build();

        Assert.Equal(KlinikBilgisi.Varsayilan, KlinikBilgisi.Oku(bos));
        Assert.Equal("VetNova Veteriner Kliniği (Demo)", KlinikBilgisi.Varsayilan.Ad);
    }

    [Fact]
    public void Ayar_varsa_ayardan_okunur_bos_alan_varsayilana_doner()
    {
        var ayarlar = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Klinik:Ad"] = "Deneme Kliniği",
            ["Klinik:Adres"] = "  ",
            ["Klinik:Telefon"] = "0212 111 11 11",
        }).Build();

        var klinik = KlinikBilgisi.Oku(ayarlar);

        Assert.Equal("Deneme Kliniği", klinik.Ad);
        Assert.Equal(KlinikBilgisi.Varsayilan.Adres, klinik.Adres);
        Assert.Equal("0212 111 11 11", klinik.Telefon);
    }
}
