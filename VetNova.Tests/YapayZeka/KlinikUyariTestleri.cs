using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Yapay zekadan bağımsız, kesin kurallı uyarılar.</summary>
public class KlinikUyariTestleri
{
    [Fact]
    public void Penisilin_alerjisi_olan_hastaya_amoksisilin_verilirse_uyari_cikar()
    {
        var muayene = Senaryolar.Mia("kontrol, iyi durumda", "Amoksisilin-klavulanat 250 mg tablet");

        var uyari = Assert.Single(KlinikUyarilar.Hepsi(muayene, []));

        Assert.Equal(UyariTuru.AlerjiCakismasi, uyari.Tur);
        Assert.Contains("amoksisilin", uyari.Mesaj);
        Assert.True(uyari.KuralKaynakli);
    }

    [Fact]
    public void Hekim_notunda_yazan_ilac_da_kontrol_edilir()
    {
        var muayene = Senaryolar.Mia("ampisilin 2x1 başlandı", "Probiyotik macun");

        Assert.Contains(KlinikUyarilar.Hepsi(muayene, []), u => u.Tur == UyariTuru.AlerjiCakismasi);
    }

    [Fact]
    public void Alerjinin_not_edilmesi_yanlis_uyari_uretmez()
    {
        // "penisilin alerjisi var" yazmak penisilin verildiği anlamına gelmez.
        var muayene = Senaryolar.Mia("penisilin alerjisi var dikkat! probiyotik verildi", "Probiyotik macun");

        Assert.Empty(KlinikUyarilar.Hepsi(muayene, []));
    }

    [Fact]
    public void Ayni_bacakta_tekrarlayan_topallama_tarihiyle_birlikte_uyarilir()
    {
        var (bugun, gecmis) = Senaryolar.Duman();

        var uyari = Assert.Single(KlinikUyarilar.Hepsi(bugun, gecmis));

        Assert.Equal(UyariTuru.TekrarlayanSikayet, uyari.Tur);
        Assert.Contains("12.05.2026", uyari.Mesaj);
        Assert.Contains("topallama (sol arka bacak)", uyari.Mesaj);
        Assert.Contains("1 hafta içinde tamamen düzeldi", uyari.Mesaj);
    }

    [Fact]
    public void Ilgisiz_gecmis_sikayet_uyari_uretmez()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        bugun.Sikayet = "Kulak kaşıntısı";
        bugun.HekimNotu = "sağ kulakta kızarıklık";

        Assert.Empty(KlinikUyarilar.Hepsi(bugun, gecmis));
    }

    [Fact]
    public void Bir_yildan_eski_sikayet_tekrarlayan_sayilmaz()
    {
        var (bugun, gecmis) = Senaryolar.Duman();
        gecmis[0].Tarih = bugun.Tarih.AddDays(-400);

        Assert.Empty(KlinikUyarilar.Hepsi(bugun, gecmis));
    }
}
