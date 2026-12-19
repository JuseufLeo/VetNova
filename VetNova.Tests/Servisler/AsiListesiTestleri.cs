using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Aşılar ekranının listesi: arama, durum filtresi, sayılar ve son hatırlatma tarihi.</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class AsiListesiTestleri : VeritabaniTestiTemeli
{
    private readonly AsiServisi _asilar;

    public AsiListesiTestleri(TestVeritabani vt) : base(vt)
    {
        _asilar = new AsiServisi(Fabrika);
    }

    /// <summary>Teste özel hasta: kuduzu 35 gün gecikmiş, iç paraziti 10 gün sonra, karması güncel.</summary>
    private (int SahipId, int HayvanId, int KuduzKaydi) HastaOlustur(string ad)
    {
        var sahip = new Sahip { AdSoyad = $"Listesahibi {ad}", Telefon = "0555 999 00 01" };
        new SahipServisi(Fabrika).Ekle(sahip);
        var hayvan = new Hayvan { SahipId = sahip.Id, Ad = $"Listehasta {ad}", Tur = HayvanTuru.Kopek };
        new HayvanServisi(Fabrika).Ekle(hayvan);

        int kuduz = _asilar.AsiUygula(hayvan.Id, AsiId("Kuduz"), DrAhmet, DateTime.Today.AddDays(-400)).Id;
        _asilar.AsiUygula(hayvan.Id, AsiId("İç parazit uygulaması"), DrAhmet, DateTime.Today.AddDays(-80));
        _asilar.AsiUygula(hayvan.Id, AsiId("Karma aşı (köpek)"), DrAhmet, DateTime.Today.AddDays(-100));
        return (sahip.Id, hayvan.Id, kuduz);
    }

    [Fact]
    public void Arama_hasta_sahip_ve_asi_adinda_yapilir()
    {
        var h = HastaOlustur("Irmak");

        Assert.Equal(3, _asilar.ListeGetir("LİSTEHASTA IRMAK").Satirlar.Count); // Türkçe büyük/küçük harf: I → ı, İ → i
        Assert.Equal(3, _asilar.ListeGetir("listesahibi ırmak").Satirlar.Count);
        Assert.Contains(_asilar.ListeGetir("iç parazit").Satirlar, s => s.HayvanId == h.HayvanId);
        Assert.DoesNotContain(_asilar.ListeGetir("kuduz").Satirlar, s => s.AsiAdi != "Kuduz");
        Assert.Empty(_asilar.ListeGetir("böyle bir kayıt yok").Satirlar);
    }

    [Fact]
    public void Gecikenler_once_gelir_ve_durum_filtresi_suzer()
    {
        HastaOlustur("Filtre");

        var satirlar = _asilar.ListeGetir("Listehasta Filtre").Satirlar;
        Assert.Equal([AsiDurumu.Gecikti, AsiDurumu.Yaklasiyor, AsiDurumu.Guncel], satirlar.Select(s => s.Durum));
        Assert.Equal(-35, satirlar[0].KalanGun);

        var yaklasan = Assert.Single(_asilar.ListeGetir("Listehasta Filtre", [AsiDurumu.Yaklasiyor]).Satirlar);
        Assert.Equal("İç parazit uygulaması", yaklasan.AsiAdi);
        Assert.Equal("Yaklaşıyor", yaklasan.DurumAdi);
    }

    [Fact]
    public void Geciken_ve_yaklasanlar_birlikte_suzulebilir_ve_eski_tarih_once_gelir()
    {
        HastaOlustur("Ikili");

        var satirlar = _asilar.ListeGetir(null, [AsiDurumu.Gecikti, AsiDurumu.Yaklasiyor]).Satirlar;

        Assert.DoesNotContain(satirlar, s => s.Durum == AsiDurumu.Guncel);
        Assert.Contains(satirlar, s => s.Durum == AsiDurumu.Gecikti);
        Assert.Contains(satirlar, s => s.Durum == AsiDurumu.Yaklasiyor);
        Assert.Equal(satirlar.OrderBy(s => s.Durum).ThenBy(s => s.SonrakiTarih).Select(s => s.AsiKaydiId), satirlar.Select(s => s.AsiKaydiId));
    }

    [Fact]
    public void Sayilar_filtreden_etkilenmez_ve_ana_ekranla_aynidir()
    {
        HastaOlustur("Sayi");

        var tumu = _asilar.ListeGetir();
        var suzulmus = _asilar.ListeGetir("Listehasta Sayi", [AsiDurumu.Gecikti]);
        var pano = new OzetServisi(Fabrika).PanoyuGetir();

        Assert.Equal(tumu.Sayilar, suzulmus.Sayilar);
        Assert.Equal(tumu.Satirlar.Count, tumu.Sayilar.Values.Sum());
        Assert.Equal(pano.AsisiGecikmisSayisi, tumu.Sayilar[AsiDurumu.Gecikti]);
        Assert.Equal(pano.AsisiYaklasanSayisi, tumu.Sayilar[AsiDurumu.Yaklasiyor]);
    }

    [Fact]
    public void Yeni_doz_yapilinca_eski_kayit_listeden_cikar_ve_sayilar_yenilenir()
    {
        var h = HastaOlustur("Yenidoz");
        int oncekiGeciken = _asilar.ListeGetir().Sayilar[AsiDurumu.Gecikti];

        _asilar.AsiUygula(h.HayvanId, AsiId("Kuduz"), DrAhmet, DateTime.Today);

        var sonra = _asilar.ListeGetir();
        var kuduz = Assert.Single(sonra.Satirlar, s => s.HayvanId == h.HayvanId && s.AsiAdi == "Kuduz");
        Assert.NotEqual(h.KuduzKaydi, kuduz.AsiKaydiId);
        Assert.Equal(AsiDurumu.Guncel, kuduz.Durum);
        Assert.Equal(oncekiGeciken - 1, sonra.Sayilar[AsiDurumu.Gecikti]);
    }

    [Fact]
    public void Son_hatirlatma_tarihi_listede_gorunur()
    {
        var h = HastaOlustur("Hatirlatma");
        Assert.All(_asilar.ListeGetir("Listehasta Hatirlatma").Satirlar, s => Assert.Null(s.SonHatirlatma));

        new AsiHatirlatmaServisi(Fabrika).HazirlandiOlarakKaydet(h.SahipId, [h.KuduzKaydi], "Metin", yapayZekaIleHazirlandi: false);

        var satirlar = _asilar.ListeGetir("Listehasta Hatirlatma").Satirlar;
        Assert.Equal(DateTime.Today, satirlar.Single(s => s.AsiKaydiId == h.KuduzKaydi).SonHatirlatma?.Date);
        Assert.Equal(2, satirlar.Count(s => s.SonHatirlatma is null));
    }

    [Fact]
    public void Ileri_tarihli_asi_kaydedilemez()
    {
        var h = HastaOlustur("Ileri");

        var hata = Assert.Throws<GecersizVeriException>(
            () => _asilar.AsiUygula(h.HayvanId, AsiId("Kuduz"), DrAhmet, DateTime.Today.AddDays(1)));

        Assert.Equal("Uygulama tarihi", hata.AlanAdi);
        Assert.Contains("bugünden sonra olamaz", hata.Message);
        Assert.Equal(3, _asilar.HayvaninAsilari(h.HayvanId).Count); // Kayıt eklenmedi
    }
}
