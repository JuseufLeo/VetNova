using System.Diagnostics;
using System.Globalization;

namespace VetNova.UI;

/// <summary>
/// Ölçüm modunda (bkz. <see cref="Olcum"/>) ana ekran açıldıktan sonra kendiliğinden çalışan senaryo:
/// yapay zeka özetini ve arka plan hazırlığını bekler, sonra Hastalar → Takvim → Muayene → Ana ekran
/// sırasıyla iki tur gezer; her geçişin süresini ve o sırada arayüzün en uzun donma süresini yazar, programı kapatır.
/// Hiçbir veri değiştirmez.
/// </summary>
internal static class OlcumSenaryosu
{
    private static readonly EkranTuru[] Sira = { EkranTuru.Hastalar, EkranTuru.Takvim, EkranTuru.Muayene, EkranTuru.AnaEkran };

    public static async Task CalistirAsync(AnaPencere pencere)
    {
        var ek = new List<string>();
        try
        {
            // 1) Yapay zeka "Günün özeti" (açılış toplamına katılmaz, ayrı yazılır). En fazla 45 sn beklenir.
            var saat = Stopwatch.StartNew();
            if (pencere.Ekran(EkranTuru.AnaEkran) is AnaEkran ana)
                await Task.WhenAny(ana.OzetGorevi, Task.Delay(TimeSpan.FromSeconds(45)));
            Olcum.Kaydet("yz", saat.Elapsed.TotalMilliseconds);

            // 2) Arka planda ekran hazırlığı (varsa) bitsin.
            saat.Restart();
            await Task.WhenAny(pencere.HazirlikGorevi, Task.Delay(TimeSpan.FromSeconds(120)));
            Olcum.Kaydet("hazirlikbekleme", saat.Elapsed.TotalMilliseconds);

            // DevExpress deneme (trial) penceresi gibi başka bir pencere açık mı?
            ek.Add("formlar=" + string.Join(",", Application.OpenForms.Cast<Form>().Select(f => f.GetType().Name)));

            await Task.Delay(1000);

            // 3) Ekranlar arası geçişler: iki tur.
            for (int tur = 1; tur <= 2; tur++)
            {
                foreach (var ekran in Sira)
                {
                    Olcum.DonmayiSifirla();
                    saat.Restart();
                    await pencere.GosterAsync(ekran);
                    pencere.Refresh(); // Ekran çizilene kadar
                    Olcum.Kaydet($"{Kisa(ekran)}{tur}", saat.Elapsed.TotalMilliseconds);
                    await Task.Delay(300); // Donma izleyicisi son ölçümü yapsın
                    Olcum.Kaydet($"{Kisa(ekran)}{tur}donma", Olcum.EnUzunDonma);
                    await Task.Delay(400);
                }
            }
        }
        catch (Exception hata)
        {
            ek.Add("hata=" + hata.GetType().Name);
            HataGunlugu.Yaz(hata);
        }
        Olcum.Yaz(string.Join(" ", ek));
        pencere.Close();
    }

    private static string Kisa(EkranTuru tur) => tur switch
    {
        EkranTuru.AnaEkran => "ana",
        EkranTuru.Hastalar => "hasta",
        EkranTuru.Takvim => "takvim",
        EkranTuru.Muayene => "muayene",
        _ => tur.ToString().ToLower(CultureInfo.InvariantCulture),
    };
}
