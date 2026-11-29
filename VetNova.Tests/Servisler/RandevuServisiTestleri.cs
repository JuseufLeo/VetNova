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
}
