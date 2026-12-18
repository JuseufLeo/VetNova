using System.Diagnostics;
using System.Globalization;

namespace VetNova.UI;

/// <summary>
/// Ölçüm modunda (bkz. <see cref="Olcum"/>) ana ekran açıldıktan sonra kendiliğinden çalışan senaryo:
/// yapay zeka özetini ve arka plan hazırlığını bekler, sonra Hastalar → Takvim → Muayene → Ana ekran
/// sırasıyla iki tur gezer; her geçişin süresini ve o sırada arayüzün en uzun donma süresini yazar, programı kapatır.
/// Hiçbir veri değiştirmez.
/// Etiket "test-" ile başlarsa ölçüm yerine bir deneme çalışır (bkz. <see cref="DenemeAsync"/>).
/// </summary>
internal static class OlcumSenaryosu
{
    private static readonly EkranTuru[] Sira = { EkranTuru.Hastalar, EkranTuru.Takvim, EkranTuru.Muayene, EkranTuru.AnaEkran };

    public static async Task CalistirAsync(AnaPencere pencere)
    {
        if (Olcum.Etiket.StartsWith("test-", StringComparison.OrdinalIgnoreCase))
        {
            await DenemeAsync(pencere, Olcum.Etiket.ToLowerInvariant());
            return;
        }

        var ek = new List<string>();
        try
        {
            // 1) Yapay zeka "Günün özeti" (açılış toplamına katılmaz, ayrı yazılır). En fazla 45 sn beklenir.
            var saat = Stopwatch.StartNew();
            if (pencere.Ekran(EkranTuru.AnaEkran) is AnaEkran ana)
                await Task.WhenAny(ana.OzetGorevi, Task.Delay(TimeSpan.FromSeconds(45)));
            Olcum.Kaydet("yz", saat.Elapsed.TotalMilliseconds);

            // 2) Arka planda ekran hazırlığı bitsin.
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

    /// <summary>
    /// Deneme senaryoları:
    /// test-kapat: ekran verisi arka planda yüklenirken ve hazırlık sürerken pencere hemen kapatılır.
    /// test-gecis: menüde art arda hızlı tıklama; sonunda görünen ekran, menü seçimi ve tek görünür ekran kontrol edilir.
    /// test-randevu: bugüne randevu eklenir, ana ekrana dönülünce sayının arttığı kontrol edilir; randevu silinir.
    /// </summary>
    private static async Task DenemeAsync(AnaPencere pencere, string etiket)
    {
        var ek = new List<string>();
        try
        {
            if (etiket.StartsWith("test-kapat"))
            {
                _ = pencere.GosterAsync(EkranTuru.Hastalar); // Verisi arka planda okunurken...
                Olcum.Yaz("kapatiliyor");
                pencere.Close();                             // ...pencere kapanır
                return;
            }

            await Task.WhenAny(pencere.HazirlikGorevi, Task.Delay(TimeSpan.FromSeconds(60)));

            if (etiket.StartsWith("test-gecis"))
            {
                for (int i = 0; i < 24; i++)
                {
                    _ = pencere.GosterAsync(Sira[i % Sira.Length]); // Beklemeden: önceki yükleme bitmeden yenisi
                    await Task.Delay(i % 3 == 0 ? 0 : 40);
                }
                await Task.Delay(3000);
                var (gecerli, menu, gorunen) = pencere.EkranDurumu();
                var beklenen = Sira[23 % Sira.Length];
                ek.Add($"gecis={(gecerli == beklenen && menu == beklenen && gorunen == 1 ? "TAMAM" : "HATA")} gecerli={gecerli} menu={menu} gorunen={gorunen}");
            }
            else if (etiket.StartsWith("test-yedek"))
            {
                // Randevusu olmayan bir hasta için acil muayene açılır, uydurma bir not yapay zekaya düzenletilir.
                // (Deneme öncesinde veritabanı dosyası yedeklenir, sonra geri yüklenir.)
                var hayvanId = new VetNova.Business.HayvanServisi().Listele().Last().Id;
                await pencere.MuayeneAcAsync(hayvanId: hayvanId);
                var muayene = (MuayeneEkrani)pencere.Ekran(EkranTuru.Muayene)!;
                const string not = "Deneme notu: 2 gündür iştahsız, ateş 39.2, kusma yok.";
                var saat = Stopwatch.StartNew();
                var (durum, taslak, kalanNot) = await muayene.YapayZekaDenemesiAsync(not);
                ek.Add($"yedek-sure={saat.Elapsed.TotalSeconds:0.0}sn durum=[{durum}] not-korundu={kalanNot == not} " +
                       $"taslak=[{taslak.Replace('\r', ' ').Replace('\n', ' ')[..Math.Min(160, taslak.Length)]}]");
                pencere.Refresh();
                await Task.Delay(1500);
            }
            else if (etiket.StartsWith("test-randevu"))
            {
                await pencere.GosterAsync(EkranTuru.AnaEkran);
                var ana = (AnaEkran)pencere.Ekran(EkranTuru.AnaEkran)!;
                int once = ana.BugunkuRandevuSayisi;

                await pencere.GosterAsync(EkranTuru.Takvim);
                var servis = new VetNova.Business.RandevuServisi();
                var tarih = DateTime.Now.AddMinutes(25);
                tarih = new DateTime(tarih.Year, tarih.Month, tarih.Day, tarih.Hour, tarih.Minute, 0);
                if (tarih.Date != DateTime.Today)
                    throw new InvalidOperationException("Gece yarısına çok yakın; bugüne randevu eklenemez.");
                var hayvanId = new VetNova.Business.HayvanServisi().Listele().First().Id;
                int? randevuId = null;
                foreach (var hekim in new VetNova.Business.VeterinerServisi().Listele())
                {
                    var randevu = new VetNova.Entities.Randevu
                    {
                        HayvanId = hayvanId, VeterinerId = hekim.Id, Tarih = tarih, SureDakika = 15, Neden = "Performans denemesi (silinecek)",
                    };
                    try
                    {
                        servis.Ekle(randevu);
                        randevuId = randevu.Id;
                        break;
                    }
                    catch (VetNova.Entities.GecersizVeriException)
                    {
                        // Bu hekim o saatte dolu; sıradaki denenir.
                    }
                }
                if (randevuId is null)
                    throw new InvalidOperationException("Deneme randevusu eklenemedi.");

                await pencere.GosterAsync(EkranTuru.AnaEkran);
                int sonra = ana.BugunkuRandevuSayisi;

                servis.Sil(randevuId.Value); // Deneme verisi temizlenir
                await pencere.GosterAsync(EkranTuru.AnaEkran);
                int silinince = ana.BugunkuRandevuSayisi;
                ek.Add($"randevu={(sonra == once + 1 && silinince == once ? "TAMAM" : "HATA")} once={once} eklenince={sonra} silinince={silinince}");
            }
        }
        catch (Exception hata)
        {
            ek.Add("hata=" + hata.GetType().Name + ":" + hata.Message.Replace('\t', ' ').Replace('\n', ' '));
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
