using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Her test kendi randevularını farklı bir güne (40, 41, 42... gün sonra) koyar; testler birbirini etkilemez.</summary>
[Collection(VeritabaniKoleksiyonu.Ad)]
public class RandevuServisiTestleri : VeritabaniTestiTemeli
{
    private readonly RandevuServisi _randevular;

    public RandevuServisiTestleri(TestVeritabani vt) : base(vt)
    {
        _randevular = new RandevuServisi(Fabrika);
    }

    private Randevu RandevuVer(string hayvan, int veterinerId, DateTime tarih, int sure = 30)
    {
        var randevu = new Randevu { HayvanId = HayvanId(hayvan), VeterinerId = veterinerId, Tarih = tarih, SureDakika = sure, Neden = "Test" };
        _randevular.Ekle(randevu);
        return randevu;
    }

    [Fact]
    public void Ayni_veterinere_cakisan_randevu_verilemez()
    {
        RandevuVer("Duman", DrAhmet, GunSonra(40, 10));

        var hata = Assert.Throws<GecersizVeriException>(() => RandevuVer("Mia", DrAhmet, GunSonra(40, 10, 15)));
        Assert.Contains("Dr. Ahmet Kaya", hata.Message);
        Assert.Contains("10:00–10:30", hata.Message);
    }

    [Fact]
    public void Biri_bitince_baslayan_randevular_cakisma_sayilmaz()
    {
        RandevuVer("Duman", DrAhmet, GunSonra(41, 10));
        var ikinci = RandevuVer("Mia", DrAhmet, GunSonra(41, 10, 30));
        Assert.True(ikinci.Id > 0);
    }

    [Fact]
    public void Farkli_veterinerlere_ayni_saatte_randevu_verilebilir()
    {
        RandevuVer("Duman", DrAhmet, GunSonra(42, 10));
        var ikinci = RandevuVer("Limon", DrElif, GunSonra(42, 10));
        Assert.True(ikinci.Id > 0);
    }

    [Fact]
    public void Ayni_hastaya_cakisan_randevu_baska_hekimde_de_verilemez()
    {
        RandevuVer("Duman", DrAhmet, GunSonra(60, 10), sure: 45);

        var hata = Assert.Throws<GecersizVeriException>(() => RandevuVer("Duman", DrElif, GunSonra(60, 10, 30)));

        Assert.Equal("Tarih", hata.AlanAdi);
        Assert.Contains("Duman için 10:00–10:45", hata.Message);
        Assert.Contains("Dr. Ahmet Kaya", hata.Message);
        Assert.True(RandevuVer("Duman", DrElif, GunSonra(60, 10, 45)).Id > 0); // Biri bitince başlayan çakışma değildir
    }

    [Fact]
    public void Hastanin_iptal_edilen_randevusu_cakisma_sayilmaz()
    {
        var ilk = RandevuVer("Duman", DrAhmet, GunSonra(61, 10));
        _randevular.IptalEt(ilk.Id);

        Assert.True(RandevuVer("Duman", DrElif, GunSonra(61, 10)).Id > 0);
    }

    [Fact]
    public void Randevu_hastanin_baska_hekimdeki_randevusunun_ustune_tasinamaz()
    {
        // Takvimde sürükle-bırak da Tasi metodunu kullanır.
        RandevuVer("Duman", DrAhmet, GunSonra(62, 10));
        var ikinci = RandevuVer("Duman", DrElif, GunSonra(62, 14));

        var hata = Assert.Throws<GecersizVeriException>(() => _randevular.Tasi(ikinci.Id, GunSonra(62, 10, 15), 30));

        Assert.Contains("Duman için", hata.Message);
        Assert.Equal(GunSonra(62, 14), _randevular.Getir(ikinci.Id).Tarih);
        _randevular.Tasi(ikinci.Id, GunSonra(62, 14, 15), 30); // Kendi eski saatiyle çakışması sayılmaz
    }

    [Fact]
    public void Iptal_edilen_randevunun_saati_tekrar_kullanilabilir()
    {
        var ilk = RandevuVer("Duman", DrAhmet, GunSonra(43, 10));
        _randevular.IptalEt(ilk.Id);

        var yeni = RandevuVer("Mia", DrAhmet, GunSonra(43, 10));
        Assert.True(yeni.Id > 0);
    }

    [Fact]
    public void Gecmis_saate_randevu_verilemez()
    {
        var hata = Assert.Throws<GecersizVeriException>(() => RandevuVer("Duman", DrAhmet, DateTime.Now.AddHours(-3)));
        Assert.Equal("Tarih", hata.AlanAdi);
    }

    [Fact]
    public void Iptal_edilmis_randevu_degistirilemez()
    {
        var randevu = RandevuVer("Fındık", DrElif, GunSonra(44, 10));
        _randevular.IptalEt(randevu.Id);

        var iptalEdilmis = _randevular.Getir(randevu.Id);
        iptalEdilmis.Neden = "Değiştirmeye çalışıyorum";

        Assert.Throws<GecersizVeriException>(() => _randevular.Guncelle(iptalEdilmis));
    }

    [Fact]
    public void Muayenesiz_tamamlandi_durumu_elle_verilemez()
    {
        var randevu = RandevuVer("Tosbi", DrElif, GunSonra(45, 10));

        Assert.Throws<GecersizVeriException>(() => _randevular.DurumDegistir(randevu.Id, RandevuDurumu.Tamamlandi));
        Assert.Equal(RandevuDurumu.Bekliyor, _randevular.Getir(randevu.Id).Durum);
    }

    [Fact]
    public void Durum_gecis_kurallari()
    {
        Assert.True(RandevuDurumKurallari.GecisMumkunMu(RandevuDurumu.Bekliyor, RandevuDurumu.Geldi));
        Assert.True(RandevuDurumKurallari.GecisMumkunMu(RandevuDurumu.Muayenede, RandevuDurumu.Tamamlandi));
        Assert.False(RandevuDurumKurallari.GecisMumkunMu(RandevuDurumu.Tamamlandi, RandevuDurumu.Bekliyor));
        Assert.False(RandevuDurumKurallari.GecisMumkunMu(RandevuDurumu.Iptal, RandevuDurumu.Geldi));
    }

    [Fact]
    public void Gunluk_akis_bugunun_randevularini_saat_sirasiyla_getirir()
    {
        var akis = _randevular.GunlukAkis(DateTime.Today);

        Assert.Contains(akis, r => r.Hayvan.Ad == "Duman" && r.Durum == RandevuDurumu.Geldi);
        Assert.Equal(akis.OrderBy(r => r.Tarih).Select(r => r.Id), akis.Select(r => r.Id));
        Assert.All(akis, r => Assert.Equal(DateTime.Today, r.Tarih.Date));
    }

    [Fact]
    public void Randevu_baska_saate_tasinabilir()
    {
        var randevu = RandevuVer("Duman", DrAhmet, GunSonra(46, 10));

        _randevular.Tasi(randevu.Id, GunSonra(46, 15), 45);

        var tasinan = _randevular.Getir(randevu.Id);
        Assert.Equal(GunSonra(46, 15), tasinan.Tarih);
        Assert.Equal(45, tasinan.SureDakika);
    }

    [Fact]
    public void Randevu_gecmise_ya_da_dolu_saate_tasinamaz()
    {
        RandevuVer("Mia", DrAhmet, GunSonra(47, 11));
        var randevu = RandevuVer("Duman", DrAhmet, GunSonra(47, 10));

        var gecmis = Assert.Throws<GecersizVeriException>(() => _randevular.Tasi(randevu.Id, DateTime.Now.AddDays(-1), 30));
        Assert.Equal("Tarih", gecmis.AlanAdi);
        Assert.Throws<GecersizVeriException>(() => _randevular.Tasi(randevu.Id, GunSonra(47, 11, 15), 30));
        Assert.Equal(GunSonra(47, 10), _randevular.Getir(randevu.Id).Tarih);
    }

    [Fact]
    public void Iptal_edilmis_randevu_tasinamaz()
    {
        var randevu = RandevuVer("Limon", DrElif, GunSonra(48, 10));
        _randevular.IptalEt(randevu.Id);

        Assert.Throws<GecersizVeriException>(() => _randevular.Tasi(randevu.Id, GunSonra(48, 12), 30));
    }

    [Fact]
    public void Hafta_basi_pazartesidir()
    {
        Assert.Equal(new DateTime(2026, 12, 14), RandevuServisi.HaftaBasi(new DateTime(2026, 12, 17, 15, 0, 0)));
        Assert.Equal(new DateTime(2026, 12, 14), RandevuServisi.HaftaBasi(new DateTime(2026, 12, 20)));
        Assert.Equal(new DateTime(2026, 12, 14), RandevuServisi.HaftaBasi(new DateTime(2026, 12, 14)));
    }

    [Fact]
    public void Takvim_onerisi_ornek_veriyle_bir_metin_uretir()
    {
        var oneri = _randevular.TakvimOnerisi(RandevuServisi.HaftaBasi(DateTime.Today));
        Assert.False(string.IsNullOrWhiteSpace(oneri.Metin));
    }
}
