using System.Globalization;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Takvim ekranındaki "Öneri" kartının metnini yazar. Yapay zeka değil, basit kurallardır:
/// haftanın kalan günleri içinde öğleden sonrası en boş günü bulur ve aşısı gecikmiş/yaklaşan
/// (ama randevusu olmayan) hastalar için o saatleri önerir. İnternet gerektirmez, anında çalışır.
/// </summary>
/// <remarks>Veritabanına dokunmaz; sadece verilen listelerle çalışır. Bu yüzden kolayca test edilir.</remarks>
public static class TakvimOneriKurali
{
    /// <summary>Kliniğin mesai saatleri (takvimde de bu aralık gösterilir).</summary>
    public const int MesaiBasi = 9;
    public const int MesaiSonu = 18;
    private const int OgleSonrasi = 13;

    private static readonly CultureInfo Turkce = new("tr-TR");

    /// <param name="randevular">Haftanın randevuları (iptaller dikkate alınmaz).</param>
    /// <param name="asiBekleyenler">Aşısı gecikmiş ya da yaklaşan ve aşı randevusu olmayan hastaların adları.</param>
    /// <param name="haftaBasi">Haftanın pazartesi günü.</param>
    public static string OneriYaz(IEnumerable<Randevu> randevular, IReadOnlyList<string> asiBekleyenler,
                                  DateTime haftaBasi, DateTime simdi)
    {
        var aktifler = randevular.Where(r => r.Durum != RandevuDurumu.Iptal).ToList();
        string asiCumlesi = AsiCumlesi(asiBekleyenler);

        // Pazartesi–Cumartesi, bugünden önceki günler atlanır; her gün için öğleden sonra dolu dakika hesaplanır.
        var adaylar = Enumerable.Range(0, 6)
            .Select(i => haftaBasi.Date.AddDays(i))
            .Select(gun => (Gun: gun, Baslangic: Max(gun.AddHours(OgleSonrasi), simdi), Bitis: gun.AddHours(MesaiSonu)))
            .Where(a => a.Bitis - a.Baslangic >= TimeSpan.FromHours(1)) // En az bir saat kalmış olmalı
            .Select(a => (a.Gun, Dolu: aktifler.Sum(r => CakisanDakika(r, a.Baslangic, a.Bitis)),
                          Adet: aktifler.Count(r => CakisanDakika(r, a.Baslangic, a.Bitis) > 0)))
            .ToList();

        if (adaylar.Count == 0)
            return "Bu haftanın mesai saatleri geride kaldı. Yeni randevular için sonraki haftaya geçin."
                   + (asiCumlesi.Length > 0 ? " " + asiCumlesi : string.Empty);

        var enBos = adaylar.OrderBy(a => a.Dolu).ThenBy(a => a.Gun).First();
        string gun = GunAdi(enBos.Gun, simdi);
        string ilk = enBos.Adet == 0
            ? $"{gun} öğleden sonra boş."
            : $"{gun} öğleden sonra en sakin zaman ({enBos.Adet} randevu).";

        if (asiBekleyenler.Count == 0)
            return ilk + " Kontrol ve aşı randevuları için uygun.";
        return $"{ilk} {asiCumlesi} için o saatlere randevu önerilebilir.";
    }

    /// <summary>"Aşısı gecikmiş ya da yaklaşan 2 hasta (Pamuk, Bulut)"; liste boşsa boş metin.</summary>
    private static string AsiCumlesi(IReadOnlyList<string> adlar)
    {
        if (adlar.Count == 0)
            return string.Empty;
        string liste = string.Join(", ", adlar.Take(3)) + (adlar.Count > 3 ? " ve diğerleri" : string.Empty);
        return $"Aşısı gecikmiş ya da yaklaşan {adlar.Count} hasta ({liste})";
    }

    /// <summary>"Bugün", "Yarın" ya da gün adı ("Perşembe").</summary>
    private static string GunAdi(DateTime gun, DateTime simdi)
    {
        if (gun.Date == simdi.Date)
            return "Bugün";
        if (gun.Date == simdi.Date.AddDays(1))
            return "Yarın";
        var ad = Turkce.DateTimeFormat.GetDayName(gun.DayOfWeek);
        return char.ToUpper(ad[0], Turkce) + ad[1..];
    }

    private static int CakisanDakika(Randevu r, DateTime bas, DateTime son)
    {
        var b = Max(r.Tarih, bas);
        var s = r.BitisZamani < son ? r.BitisZamani : son;
        return s > b ? (int)(s - b).TotalMinutes : 0;
    }

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
}
