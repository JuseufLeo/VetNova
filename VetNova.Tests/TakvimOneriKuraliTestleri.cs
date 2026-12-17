using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>Takvimdeki kural tabanlı "Öneri" metni (veritabanı gerekmez).</summary>
public class TakvimOneriKuraliTestleri
{
    // 14.12.2026 Pazartesi; "şimdi" Çarşamba sabahı.
    private static readonly DateTime HaftaBasi = new(2026, 12, 14);
    private static readonly DateTime Simdi = new(2026, 12, 16, 9, 30, 0);

    private static Randevu Randevu(int gun, int saat, int sure = 60, RandevuDurumu durum = RandevuDurumu.Bekliyor)
        => new() { Tarih = HaftaBasi.AddDays(gun).AddHours(saat), SureDakika = sure, Durum = durum };

    [Fact]
    public void Gecmis_gunleri_atlar_ve_ogleden_sonrasi_bos_gunu_onerir()
    {
        // Çarşamba ve Perşembe öğleden sonra dolu; Pazartesi boş ama geçmişte kaldı.
        var randevular = new[] { Randevu(2, 14), Randevu(3, 15), Randevu(4, 13), Randevu(5, 14) };
        var metin = TakvimOneriKurali.OneriYaz(randevular, ["Pamuk", "Bulut"], HaftaBasi, Simdi);

        Assert.StartsWith("Bugün öğleden sonra en sakin", metin);
        Assert.Contains("2 hasta (Pamuk, Bulut)", metin);
    }

    [Fact]
    public void Iptal_edilen_randevular_dolu_sayilmaz()
    {
        var randevular = new[] { Randevu(2, 14, durum: RandevuDurumu.Iptal) };
        var metin = TakvimOneriKurali.OneriYaz(randevular, [], HaftaBasi, Simdi);

        Assert.Equal("Bugün öğleden sonra boş.", metin);
    }

    [Fact]
    public void Gun_adi_turkce_yazilir()
    {
        var randevular = new[] { Randevu(2, 13, 300), Randevu(3, 13, 300) };
        var metin = TakvimOneriKurali.OneriYaz(randevular, [], HaftaBasi, Simdi);

        Assert.StartsWith("Cuma öğleden sonra boş.", metin);
    }

    [Fact]
    public void Hafta_bittiyse_sonraki_haftaya_yonlendirir()
    {
        var metin = TakvimOneriKurali.OneriYaz([], ["Pamuk"], HaftaBasi, HaftaBasi.AddDays(5).AddHours(17.5));

        Assert.Contains("geride kaldı", metin);
        Assert.Contains("1 hasta (Pamuk)", metin);
    }

    [Fact]
    public void Bos_saatler_en_sakin_gunun_ogleden_sonrasindan_baslar_ve_cakismaz()
    {
        // Çarşamba (bugün) ve Perşembe öğleden sonra dolu; en sakin gün Cuma. Önce Cuma öğleden sonrası (2 saat),
        // sonra kalan günlerin ilk boş saati (bugün 09:30) önerilir; liste saate göre sıralıdır.
        var randevular = new[] { Randevu(2, 13, 300), Randevu(3, 13, 300) };
        var saatler = TakvimOneriKurali.BosSaatler(randevular, HaftaBasi, Simdi);

        Assert.Equal(3, saatler.Count);
        Assert.Equal(new[] { Simdi, HaftaBasi.AddDays(4).AddHours(13), HaftaBasi.AddDays(4).AddHours(14) }, saatler);
        Assert.All(saatler, s => Assert.True(s >= Simdi));
        Assert.DoesNotContain(saatler, s => randevular.Any(r => r.Tarih < s.AddMinutes(30) && s < r.BitisZamani));
    }

    [Fact]
    public void Gecmis_saat_ve_iptal_edilen_randevu_dikkate_alinir()
    {
        var randevular = new[] { Randevu(2, 13, 300, RandevuDurumu.Iptal) };
        var saatler = TakvimOneriKurali.BosSaatler(randevular, HaftaBasi, Simdi);

        Assert.Equal(HaftaBasi.AddDays(2).AddHours(13), saatler[0]); // İptal dolu sayılmaz: bugün 13:00
        Assert.Equal(HaftaBasi.AddDays(2).AddHours(14), saatler[1]); // Aynı günde en az 1 saat ara
    }
}
