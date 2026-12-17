using System.Globalization;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Takvim ekranındaki "Öneri" kartının kısa metnini ve tıklanabilir boş saatlerini hesaplar. Yapay zeka değil,
/// basit kurallardır: haftanın kalan günleri içinde öğleden sonrası en boş günü bulur, aşısı gecikmiş/yaklaşan
/// (ama randevusu olmayan) hastaları sayar ve hiçbir randevuyla çakışmayan saatleri önerir. İnternet gerektirmez, anında çalışır.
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
        var adaylar = OgledenSonraDolulugu(aktifler, haftaBasi, simdi);

        if (adaylar.Count == 0)
            return "Bu haftanın mesai saatleri geride kaldı." + (asiCumlesi.Length > 0 ? " " + asiCumlesi : string.Empty);

        var enBos = EnBosGun(adaylar);
        string gun = GunAdi(enBos.Gun, simdi);
        string ilk = enBos.Adet == 0
            ? $"{gun} öğleden sonra boş."
            : $"{gun} öğleden sonra en sakin ({enBos.Adet} randevu).";
        return asiCumlesi.Length > 0 ? $"{ilk} {asiCumlesi}" : ilk;
    }

    /// <summary>
    /// Öneri kartındaki tıklanabilir "Önerilen boş saatler": önce en sakin günün öğleden sonrası, sonra haftanın
    /// diğer günleri. Hiçbir randevuyla çakışmayan 30 dakikalık aralıklardan, aynı günde en az 1 saat arayla,
    /// gün başına en fazla 2 saat seçilir. Geçmiş saatler önerilmez.
    /// </summary>
    public static List<DateTime> BosSaatler(IEnumerable<Randevu> randevular, DateTime haftaBasi, DateTime simdi, int adet = 3)
    {
        var aktifler = randevular.Where(r => r.Durum != RandevuDurumu.Iptal).ToList();
        var gunler = Enumerable.Range(0, 6).Select(i => haftaBasi.Date.AddDays(i)).Where(g => g >= simdi.Date).ToList();
        var adaylar = OgledenSonraDolulugu(aktifler, haftaBasi, simdi);
        DateTime? enBos = null;
        if (adaylar.Count > 0)
        {
            enBos = EnBosGun(adaylar).Gun;
            gunler.Remove(enBos.Value);
            gunler.Insert(0, enBos.Value);
        }

        var sonuc = new List<DateTime>();
        foreach (var gun in gunler)
        {
            int bugunSecilen = 0;
            DateTime? sonSecilen = null;
            // En sakin günde öğleden sonra, diğer günlerde sabahtan başlanır.
            var saat = gun.AddHours(gun == enBos ? OgleSonrasi : MesaiBasi);
            for (; saat.AddMinutes(30) <= gun.AddHours(MesaiSonu) && bugunSecilen < 2 && sonuc.Count < adet; saat = saat.AddMinutes(30))
            {
                if (saat < simdi || (sonSecilen is { } son && saat - son < TimeSpan.FromHours(1)))
                    continue;
                if (aktifler.Any(r => CakisanDakika(r, saat, saat.AddMinutes(30)) > 0))
                    continue;
                sonuc.Add(saat);
                sonSecilen = saat;
                bugunSecilen++;
            }
            if (sonuc.Count >= adet)
                break;
        }
        return sonuc.OrderBy(s => s).ToList();
    }

    /// <summary>Haftanın kalan günleri için öğleden sonra dolu dakika ve randevu sayısı.</summary>
    private static List<(DateTime Gun, int Dolu, int Adet)> OgledenSonraDolulugu(List<Randevu> aktifler, DateTime haftaBasi, DateTime simdi)
        => Enumerable.Range(0, 6)
            .Select(i => haftaBasi.Date.AddDays(i))
            .Select(gun => (Gun: gun, Baslangic: Max(gun.AddHours(OgleSonrasi), simdi), Bitis: gun.AddHours(MesaiSonu)))
            .Where(a => a.Bitis - a.Baslangic >= TimeSpan.FromHours(1)) // En az bir saat kalmış olmalı
            .Select(a => (a.Gun, Dolu: aktifler.Sum(r => CakisanDakika(r, a.Baslangic, a.Bitis)),
                          Adet: aktifler.Count(r => CakisanDakika(r, a.Baslangic, a.Bitis) > 0)))
            .ToList();

    private static (DateTime Gun, int Dolu, int Adet) EnBosGun(List<(DateTime Gun, int Dolu, int Adet)> adaylar)
        => adaylar.OrderBy(a => a.Dolu).ThenBy(a => a.Gun).First();

    /// <summary>"Aşı bekleyen 2 hasta (Pamuk, Bulut)."; liste boşsa boş metin.</summary>
    private static string AsiCumlesi(IReadOnlyList<string> adlar)
    {
        if (adlar.Count == 0)
            return string.Empty;
        string liste = string.Join(", ", adlar.Take(2)) + (adlar.Count > 2 ? "…" : string.Empty);
        return $"Aşı bekleyen {adlar.Count} hasta ({liste}).";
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
