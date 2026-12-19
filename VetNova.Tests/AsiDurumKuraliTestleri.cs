using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>"Gecikti / Yaklaşıyor / Güncel" kuralının sınır günleri (veritabanı gerekmez).</summary>
public class AsiDurumKuraliTestleri
{
    private static readonly DateTime Bugun = new(2026, 12, 19);

    private static AsiKaydi Kayit(DateTime? sonraki, int uygulamaGunOnce = 400, int id = 0, int asiId = 1)
        => new() { Id = id, HayvanId = 1, AsiId = asiId, UygulamaTarihi = Bugun.AddDays(-uygulamaGunOnce), SonrakiTarih = sonraki };

    [Theory]
    [InlineData(-1, AsiDurumu.Gecikti)]
    [InlineData(0, AsiDurumu.Yaklasiyor)]
    [InlineData(30, AsiDurumu.Yaklasiyor)]
    [InlineData(31, AsiDurumu.Guncel)]
    public void Durum_kalan_gune_gore_belirlenir(int kalanGun, AsiDurumu beklenen)
    {
        var kayit = Kayit(Bugun.AddDays(kalanGun));

        Assert.Equal(beklenen, AsiDurumKurali.Hesapla(kayit, Bugun));
        Assert.Equal(kalanGun, AsiDurumKurali.KalanGun(kayit, Bugun));
    }

    [Fact]
    public void Sonraki_tarihi_olmayan_asi_guncel_sayilir()
    {
        Assert.Equal(AsiDurumu.Guncel, AsiDurumKurali.Hesapla(Kayit(null), Bugun));
        Assert.Null(AsiDurumKurali.KalanGun(Kayit(null), Bugun));
    }

    [Fact]
    public void Gunun_saati_durumu_degistirmez()
        => Assert.Equal(AsiDurumu.Yaklasiyor, AsiDurumKurali.Hesapla(Kayit(Bugun), Bugun.AddHours(23)));

    [Fact]
    public void Ayni_asinin_yalnizca_en_son_kaydi_kalir()
    {
        var eski = Kayit(Bugun.AddDays(-35), uygulamaGunOnce: 400, id: 1);
        var yeni = Kayit(Bugun.AddDays(365), uygulamaGunOnce: 0, id: 2);
        var baskaAsi = Kayit(Bugun.AddDays(-5), uygulamaGunOnce: 100, id: 3, asiId: 2);

        Assert.Equal([2, 3], AsiDurumKurali.EnSonKayitlar([eski, yeni, baskaAsi]).Select(k => k.Id).Order());
    }

    [Fact]
    public void Ayni_gun_iki_kayit_varsa_son_eklenen_gecerlidir()
    {
        var ilk = Kayit(Bugun.AddDays(90), uygulamaGunOnce: 0, id: 1);
        var ikinci = Kayit(Bugun.AddDays(365), uygulamaGunOnce: 0, id: 2);

        Assert.Equal(2, Assert.Single(AsiDurumKurali.EnSonKayitlar([ilk, ikinci])).Id);
    }
}
