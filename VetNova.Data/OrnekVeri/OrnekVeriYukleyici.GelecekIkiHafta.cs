using VetNova.Entities;

namespace VetNova.Data.OrnekVeri;

/// <summary>
/// Örnek verinin "önümüzdeki 2 hafta" bölümü: takvim ekranı dolu görünsün diye yarından itibaren
/// 14 güne (Pazar hariç) günde 3-5 randevu dağıtır. Türler karışıktır: muayene, aşı ve operasyon.
///
/// Rastgele sayı kullanılmaz: aynı gün yüklenen veri her seferinde aynıdır.
/// Elle yazılmış randevularla (ana dosyadaki "Önümüzdeki günler") aynı saate düşen aday saatler atlanır.
/// </summary>
public static partial class OrnekVeriYukleyici
{
    private static readonly TimeSpan[] GelecekSaatler =
    {
        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(13, 30, 0), new(14, 30, 0), new(15, 30, 0), new(16, 30, 0),
    };

    private static readonly string[] KopekNedenleri = ["Genel sağlık kontrolü", "Kulak kontrolü", "Deri kontrolü", "Kilo takibi", "İshal kontrolü"];
    private static readonly string[] KediNedenleri = ["Genel sağlık kontrolü", "Göz kontrolü", "Ağız ve diş kontrolü", "İdrar kontrolü", "Tüy dökülmesi"];
    private static readonly string[] EgzotikNedenleri = ["Genel sağlık kontrolü", "Tırnak / gaga kontrolü", "Diş kontrolü", "Beslenme danışmanlığı"];

    /// <param name="havuz">Randevu verilecek hayvanlar (demo senaryosundaki Duman, Mia, Boncuk dahil edilmez).</param>
    /// <param name="mevcutlar">Elle yazılmış gelecek randevular; aynı saate ikinci randevu konmaz.</param>
    private static List<Randevu> GelecekIkiHaftayiOlustur(IReadOnlyList<Hayvan> havuz, Veteriner drAhmet, Veteriner drElif,
                                                         DateTime bugun, IReadOnlyCollection<Randevu> mevcutlar)
    {
        var sonuc = new List<Randevu>();
        int sira = 0;
        for (int g = 1; g <= 14; g++)
        {
            var gun = bugun.AddDays(g);
            if (gun.DayOfWeek == DayOfWeek.Sunday)
                continue; // Klinik Pazar kapalı

            int mevcutSayisi = mevcutlar.Count(r => r.Tarih.Date == gun);
            int hedef = 3 + g % 3;                       // 3, 4, 5 sırayla
            int eklenecek = Math.Max(0, hedef - mevcutSayisi);
            int baslangic = g % 3;                       // Her gün farklı saatten başlasın

            for (int i = 0, s = 0; i < eklenecek && s < GelecekSaatler.Length; s++)
            {
                var saat = gun + GelecekSaatler[(baslangic + s * 2) % GelecekSaatler.Length];
                if (mevcutlar.Concat(sonuc).Any(r => Cakisir(r, saat)))
                    continue;

                // Aynı hastaya aynı gün ikinci randevu verilmez (RandevuServisi'ndeki çakışma kuralına da uyar).
                var aday = Enumerable.Range(0, havuz.Count).Select(k => havuz[(sira * 7 + g + k) % havuz.Count]);
                var hayvan = aday.First(h => !mevcutlar.Concat(sonuc).Any(r => r.Hayvan == h && r.Tarih.Date == gun));
                sonuc.Add(GelecekRandevu(hayvan, drAhmet, drElif, saat, sira));
                sira++;
                i++;
            }
        }
        return sonuc;
    }

    /// <summary>Türe göre hekim ve randevu türü seçer: her 6. randevu aşı, her 11. (kedi/köpek) operasyon.</summary>
    private static Randevu GelecekRandevu(Hayvan hayvan, Veteriner drAhmet, Veteriner drElif, DateTime saat, int sira)
    {
        bool kediKopek = hayvan.Tur is HayvanTuru.Kedi or HayvanTuru.Kopek;
        var randevu = new Randevu { Hayvan = hayvan, Veteriner = kediKopek ? drAhmet : drElif, Tarih = saat, Tur = RandevuTuru.Muayene };

        if (kediKopek && sira % 11 == 5 && saat.Hour >= 13 && saat.Hour <= 15)
        {
            randevu.Tur = RandevuTuru.Operasyon;
            randevu.SureDakika = 90;
            randevu.Neden = hayvan.Kisir ? "Diş taşı temizliği (anestezili)" : "Kısırlaştırma";
        }
        else if (sira % 3 == 1 && hayvan.Tur is HayvanTuru.Kedi or HayvanTuru.Kopek or HayvanTuru.Tavsan)
        {
            randevu.Tur = RandevuTuru.Asi;
            randevu.SureDakika = 15;
            randevu.Neden = hayvan.Tur switch
            {
                HayvanTuru.Kopek => sira % 2 == 0 ? "Kuduz aşısı" : "Karma aşı",
                HayvanTuru.Kedi => "Karma aşı",
                _ => "RHD aşısı",
            };
        }
        else
        {
            var nedenler = hayvan.Tur switch
            {
                HayvanTuru.Kopek => KopekNedenleri,
                HayvanTuru.Kedi => KediNedenleri,
                _ => EgzotikNedenleri,
            };
            randevu.Neden = nedenler[sira % nedenler.Length];
        }
        return randevu;
    }

    /// <summary>Yeni 30 dakikalık randevu, mevcut randevuyla aynı zamana denk geliyor mu?</summary>
    private static bool Cakisir(Randevu r, DateTime saat)
        => r.Tarih < saat.AddMinutes(30) && saat < r.Tarih.AddMinutes(Math.Max(r.SureDakika, 30));
}
