using System.Globalization;

namespace VetNova.Business;

/// <summary>İstatistik ekranındaki dönem seçenekleri.</summary>
public enum IstatistikDonemi
{
    BuAy,
    Son3Ay,
    BuYil,
}

/// <summary>Bir tarih aralığı. <see cref="Baslangic"/> dahildir, <see cref="Bitis"/> dahil değildir (ertesi günün 00:00'ı).</summary>
public readonly record struct TarihAraligi(DateTime Baslangic, DateTime Bitis)
{
    public bool Icerir(DateTime tarih) => tarih >= Baslangic && tarih < Bitis;

    /// <summary>Aralığın son günü (dahil).</summary>
    public DateTime SonGun => Bitis.AddDays(-1);
}

/// <summary>
/// Dönemlerin hangi günleri kapsadığı tek yerde: seçilen dönem, karşılaştırılacak önceki dönem ve para grafiğinin dilimleri.
/// Önceki dönem her zaman aynı uzunluktadır; yarım ay tam ayla karşılaştırılmaz (ör. 1–19 Aralık ile 1–19 Kasım).
/// </summary>
public static class DonemKurali
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    /// <summary>Seçilen dönem; her zaman bugünle biter.</summary>
    public static TarihAraligi Aralik(IstatistikDonemi donem, DateTime bugun)
    {
        // Başlangıç günü Faturalar ekranının tarih filtresinden alınır; iki ekran farklı gün sayamaz.
        var filtre = donem switch
        {
            IstatistikDonemi.BuAy => FaturaTarihAraligi.BuAy,
            IstatistikDonemi.Son3Ay => FaturaTarihAraligi.Son3Ay,
            _ => FaturaTarihAraligi.BuYil,
        };
        return new TarihAraligi(FaturaServisi.AralikBaslangici(filtre, bugun)!.Value, bugun.Date.AddDays(1));
    }

    /// <summary>Karşılaştırılacak önceki dönem: geçen ayın / önceki 3 ayın / geçen yılın aynı günleri.</summary>
    public static TarihAraligi OncekiAralik(IstatistikDonemi donem, DateTime bugun)
    {
        var simdiki = Aralik(donem, bugun);
        switch (donem)
        {
            case IstatistikDonemi.BuAy:
                var gecenAy = simdiki.Baslangic.AddMonths(-1);
                var bitis = gecenAy.AddDays(bugun.Day);
                // Geçen ay daha kısaysa (31 Mart → Şubat) bu ayın içine taşmasın.
                return new TarihAraligi(gecenAy, bitis < simdiki.Baslangic ? bitis : simdiki.Baslangic);
            case IstatistikDonemi.Son3Ay:
                return new TarihAraligi(simdiki.Baslangic.AddMonths(-3), simdiki.Baslangic);
            default:
                return new TarihAraligi(simdiki.Baslangic.AddYears(-1), bugun.Date.AddYears(-1).AddDays(1));
        }
    }

    /// <summary>
    /// Para grafiğinin dilimleri: bu ay haftalık (1–7, 8–14...), son 3 ay üç eşit aylık parça, bu yıl takvim ayları.
    /// Dilimler dönemi boşluksuz ve çakışmadan böler; toplamları karttaki tutara eşittir.
    /// </summary>
    public static List<(string Ad, TarihAraligi Aralik)> Dilimler(IstatistikDonemi donem, DateTime bugun)
    {
        var tumu = Aralik(donem, bugun);
        var sonuc = new List<(string, TarihAraligi)>();
        for (var (bas, sira) = (tumu.Baslangic, 1); bas < tumu.Bitis; sira++)
        {
            var son = donem switch
            {
                IstatistikDonemi.BuAy => bas.AddDays(7),
                // Üçüncü parça bugünü de içine alır.
                IstatistikDonemi.Son3Ay => sira < 3 ? tumu.Baslangic.AddMonths(sira) : tumu.Bitis,
                _ => bas.AddMonths(1),
            };
            if (son > tumu.Bitis)
                son = tumu.Bitis;
            var dilim = new TarihAraligi(bas, son);
            sonuc.Add((donem == IstatistikDonemi.BuYil ? bas.ToString("MMM", Turkce) : GunAraligi(dilim), dilim));
            bas = son;
        }
        return sonuc;
    }

    /// <summary>"1–19 Ara" ya da ay değişiyorsa "19 Eyl–18 Eki".</summary>
    public static string GunAraligi(TarihAraligi aralik)
    {
        var (ilk, son) = (aralik.Baslangic, aralik.SonGun);
        if (ilk == son)
            return ilk.ToString("d MMM", Turkce);
        return ilk.Month == son.Month && ilk.Year == son.Year
            ? $"{ilk.Day}–{son.ToString("d MMM", Turkce)}"
            : $"{ilk.ToString("d MMM", Turkce)}–{son.ToString("d MMM", Turkce)}";
    }
}
