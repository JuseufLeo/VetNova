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
    /// test-istatistik: dönem düğmelerine art arda basılır; ekrandaki verinin son basılan dönem olduğu, Faturalar toplamıyla
    /// tuttuğu ve boş dönemde grafik yerine yazı çıktığı kontrol edilir. Ekran resimleri programın klasörüne kaydedilir.
    /// test-arama: akıllı arama cümleleri kutuya yazılıp Enter'a basılır; etiket kaldırma, kart dönüşü, art arda arama ve
    /// "Temizle" kontrol edilir. Sonuçlar olcum-arama.txt dosyasına yazılır. Yalnızca okur.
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
            else if (etiket.StartsWith("test-istatistik"))
            {
                await IstatistikDenemesiAsync(pencere, ek);
            }
            else if (etiket.StartsWith("test-arama"))
            {
                await AramaDenemesiAsync(pencere, kisa: etiket.Contains("kisa"));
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

    private static readonly string[] AramaCumleleri =
    [
        "geçen ay kusma şikayetiyle gelen kediler", "ödenmemiş faturası olan hastalar", "aşısı geciken köpekler", "bu hafta gelen kuşlar",
        "borcu olan kedi sahipleri", "topallayan köpekler", "Zeynep Arslan'ın hayvanları", "son 10 günde öksürükle gelenler",
        "kasımda ishal olan köpek ve kediler", "bugün hava nasıl",
        "kusan kedileri göster", "parasını ödemeyenler", "tavşanlardan aşısı yaklaşanlar", "geçen hafta gelen köpekler", "kdi kusma",
    ];

    /// <param name="kisa">Yalnızca üç cümle aranır (Ollama kapalıyken denemek için).</param>
    private static async Task AramaDenemesiAsync(AnaPencere pencere, bool kisa)
    {
        var satirlar = new List<string>();
        await pencere.GosterAsync(EkranTuru.Hastalar);
        var ekran = (HastalarEkrani)pencere.Ekran(EkranTuru.Hastalar)!;
        var liste = ekran.Liste;
        int toplam = liste.SatirSayisi;

        string Etiketler() => string.Join(" | ", liste.SeritKontrolleri.OfType<AramaEtiketiKutusu>().Select(k => k.Text));
        string Serit() => string.Join(" ; ", liste.SeritKontrolleri.Select(k => k.Text));
        void Kontrol(string ad, bool tamam, string ayrinti = "") => satirlar.Add($"{(tamam ? "TAMAM" : "HATA")}\t{ad}\t{ayrinti}");
        async Task Bekle(Func<bool> kosul, int enFazlaMs = 45000)
        {
            for (int i = 0; i < enFazlaMs / 20 && !kosul(); i++)
                await Task.Delay(20);
        }
        void Resim(string ad)
        {
            pencere.Refresh();
            using var resim = new Bitmap(pencere.Width, pencere.Height);
            pencere.DrawToBitmap(resim, new Rectangle(Point.Empty, resim.Size));
            resim.Save(Path.Combine(AppContext.BaseDirectory, $"olcum-arama-{ad}.png"));
        }

        Olcum.DonmayiSifirla();
        foreach (var (cumle, no) in (kisa ? AramaCumleleri.Where((_, i) => i is 0 or 1 or 14) : AramaCumleleri).Select((c, i) => (c, i)))
        {
            liste.KullaniciGibiYaz(cumle);
            var saat = Stopwatch.StartNew();
            await liste.EnterIleAraAsync();
            var sure = saat.Elapsed.TotalSeconds;
            var sonuc = liste.GosterilenArama;
            satirlar.Add($"CUMLE\t{cumle}\t{sonuc?.Durum}\t{Etiketler()}\t{liste.SatirSayisi}\t{sure:0.0} sn\t{sonuc?.Kaynak}\t{Serit()}\tkart={ekran.KartAcik}");
            pencere.Refresh();
            if (liste.Yerlesim is var y && (y.SeritAlti == 0 || y.SeritAlti > y.TabloUstu))
                Kontrol("etiket şeridi görünür ve tabloya binmez", false, liste.SeritOlculeri);
            if (no == 0 || cumle.StartsWith("bugün hava") || (kisa && no == 1))
                Resim((kisa ? "kisa-" : "") + (no == 0 ? "kusma" : "anlasilmadi"));
        }
        satirlar.Add($"DONMA\t{Olcum.EnUzunDonma:0} ms");

        if (!kisa)
        {
            // Yazarken yapay zeka çağrılmaz, hızlı arama çalışır.
            liste.KullaniciGibiYaz("Mia");
            bool sorulduMu = liste.Araniyor;
            await Bekle(() => { sorulduMu |= liste.Araniyor; return false; }, 800);
            Kontrol("yazarken yalnızca hızlı arama", !sorulduMu && liste.GosterilenArama is null && Serit().Length == 0 && liste.SatirSayisi is > 0 and < 10, $"{liste.SatirSayisi} satır");

            // Anlaşılmayan cümleden örneğe tıklama.
            liste.KullaniciGibiYaz("bugün hava nasıl");
            await liste.EnterIleAraAsync();
            Tikla(liste.SeritKontrolleri.First(k => k.Text.StartsWith("geçen ay")));
            await Task.Delay(50);
            await Bekle(() => !liste.Araniyor);
            Kontrol("örneğe tıklayınca arama", Etiketler() == "Tür: Kedi | Şikayet: kusma | Kasım 2026", Etiketler());

            // Kart aç, geri dön.
            var (onceEtiket, onceSayi) = (Etiketler(), liste.SatirSayisi);
            liste.HastayiAc();
            await Bekle(() => ekran.KartAcik, 10000);
            bool acildi = ekran.KartAcik;
            await ekran.ListeyiGosterAsync();
            Kontrol("karttan dönüş", acildi && Etiketler() == onceEtiket && liste.SatirSayisi == onceSayi && onceSayi > 0, $"{onceSayi} → {liste.SatirSayisi}");

            // × ile etiket kaldırma.
            var tarih = liste.SeritKontrolleri.OfType<AramaEtiketiKutusu>().Last();
            TiklaNokta(tarih, new Point(tarih.CarpiAlani.X + tarih.CarpiAlani.Width / 2, tarih.Height / 2));
            await Task.Delay(1500);
            Kontrol("etiket kaldırma", Etiketler() == "Tür: Kedi | Şikayet: kusma" && liste.SatirSayisi > onceSayi, $"{onceSayi} → {liste.SatirSayisi}");

            // Art arda iki arama: yalnızca sonuncu.
            liste.KullaniciGibiYaz("topallayan köpekler");
            Tikla(liste.AkilliAraDugmesi);
            await Task.Delay(30);
            liste.KullaniciGibiYaz("aşısı geciken köpekler");
            Tikla(liste.AkilliAraDugmesi);
            var gorulen = new HashSet<string>();
            await Bekle(() => { if (Etiketler() is { Length: > 0 } e) gorulen.Add(e); return false; }, 6000);
            Kontrol("art arda iki arama", gorulen.SetEquals(["Tür: Köpek | Aşı: Gecikti"]), string.Join(" / ", gorulen));

            // Çok etiket, küçük pencere.
            pencere.Size = new Size(1280, 720);
            liste.KullaniciGibiYaz("geçen ay kusan, öksüren ve ishal olan kedi, köpek, kuş, tavşan, balık ve sürüngenlerden borcu olan ve aşısı geciken veya yaklaşanlar");
            await liste.EnterIleAraAsync();
            await Task.Delay(300);
            var (seritAlti, tabloUstu) = liste.Yerlesim;
            int satirSayisi = liste.SeritKontrolleri.Select(k => k.Top).Distinct().Count();
            Kontrol("çok etiket alt satıra geçer, tabloya binmez", satirSayisi > 1 && seritAlti <= tabloUstu, $"{Etiketler()} şerit {seritAlti} tablo {tabloUstu}");
            Resim("cok-etiket");

            // Temizle.
            Tikla(liste.SeritKontrolleri.First(k => k.Text == "Temizle"));
            await Task.Delay(1500);
            Kontrol("Temizle", Serit().Length == 0 && liste.YazilanMetin().Length == 0 && liste.SatirSayisi == toplam && liste.Yerlesim.TabloUstu < tabloUstu, $"{liste.SatirSayisi}/{toplam}");
            Resim("temiz");
        }
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, $"olcum-arama{(kisa ? "-kisa" : "")}.txt"), satirlar);
    }

    private static async Task IstatistikDenemesiAsync(AnaPencere pencere, List<string> ek)
    {
        await pencere.GosterAsync(EkranTuru.Istatistikler);
        var ekran = (IstatistikEkrani)pencere.Ekran(EkranTuru.Istatistikler)!;
        var donemler = Enum.GetValues<VetNova.Business.IstatistikDonemi>();

        void ResimKaydet(string ad)
        {
            pencere.Refresh();
            using var resim = new Bitmap(pencere.Width, pencere.Height);
            pencere.DrawToBitmap(resim, new Rectangle(Point.Empty, resim.Size));
            resim.Save(Path.Combine(AppContext.BaseDirectory, $"olcum-istatistik-{ad}.png"));
        }

        // 1) Hızlı tıklama: önceki yükleme bitmeden yeni dönem. Son basılan dönem ekranda kalmalı.
        Olcum.DonmayiSifirla();
        foreach (var son in donemler)
        {
            for (int i = 0; i < 20; i++)
            {
                Tikla(ekran.DonemDugmesi(donemler[i % 3]));
                await Task.Delay(i % 4 == 0 ? 0 : 25);
            }
            Tikla(ekran.DonemDugmesi(son));
            await Task.Delay(1500);
            bool tamam = ekran.SeciliDonem == son && ekran.Gosterilen?.Donem == son && !ekran.GrafiklerBos;

            // 2) Ekrandaki tutar, Faturalar listesinin aynı tarih filtresindeki toplamıyla aynı mı?
            var filtre = son switch
            {
                VetNova.Business.IstatistikDonemi.BuAy => VetNova.Business.FaturaTarihAraligi.BuAy,
                VetNova.Business.IstatistikDonemi.Son3Ay => VetNova.Business.FaturaTarihAraligi.Son3Ay,
                _ => VetNova.Business.FaturaTarihAraligi.BuYil,
            };
            var liste = VetNova.Business.FaturaListeToplami.Hesapla(new VetNova.Business.FaturaServisi().Ara(filtre));
            bool tutar = ekran.Gosterilen is { } o && (o.FaturaSayisi, o.Kesilen.Simdiki, o.Odenen.Simdiki) == (liste.Sayi, liste.Toplam, liste.Odenen);
            ek.Add($"{son}: hizli={(tamam ? "TAMAM" : "HATA")} faturalar={(tutar ? "TAMAM" : "HATA")} ({liste.Sayi} fatura, {liste.Toplam:0.##}/{liste.Odenen:0.##})");
            ResimKaydet(son.ToString());
        }
        ek.Add($"donma={Olcum.EnUzunDonma:0}ms");

        // 3) Boş dönem, sonra normale dönüş.
        ekran.DenemeBugunu = new DateTime(2010, 6, 15);
        await ekran.YenileAsync();
        ek.Add($"bos={(ekran.GrafiklerBos ? "TAMAM" : "HATA")}");
        ResimKaydet("Bos");
        ekran.DenemeBugunu = null;
        await ekran.YenileAsync();
        ek.Add($"geri={(!ekran.GrafiklerBos ? "TAMAM" : "HATA")}");

        // 4) Küçük pencere ve ana ekran görünümü.
        Tikla(ekran.DonemDugmesi(VetNova.Business.IstatistikDonemi.Son3Ay));
        pencere.Size = new Size(1280, 720);
        await Task.Delay(800);
        ResimKaydet("Kucuk");
        pencere.Size = new Size(1440, 900);
        await pencere.GosterAsync(EkranTuru.Faturalar);
        ResimKaydet("Faturalar");
        await pencere.GosterAsync(EkranTuru.AnaEkran);
        ResimKaydet("AnaEkran");
    }

    /// <summary>Kontrolün ortasına gerçek fare basma/bırakma iletisi gönderir; kullanıcının tıklamasıyla aynı koddan geçer.</summary>
    private static void Tikla(Control kontrol) => TiklaNokta(kontrol, new Point(kontrol.Width / 2, kontrol.Height / 2));

    private static void TiklaNokta(Control kontrol, Point nokta)
    {
        const int SolBas = 0x0201, SolBirak = 0x0202;
        nint konum = (nokta.Y << 16) | nokta.X;
        SendMessage(kontrol.Handle, SolBas, 1, konum);
        SendMessage(kontrol.Handle, SolBirak, 0, konum);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint pencere, int ileti, nint w, nint l);

    private static string Kisa(EkranTuru tur) => tur switch
    {
        EkranTuru.AnaEkran => "ana",
        EkranTuru.Hastalar => "hasta",
        EkranTuru.Takvim => "takvim",
        EkranTuru.Muayene => "muayene",
        _ => tur.ToString().ToLower(CultureInfo.InvariantCulture),
    };
}
