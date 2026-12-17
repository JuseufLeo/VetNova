using System.Globalization;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Hasta kartındaki bir aşı uyarısı (ör. "Kuduz: 15 gün kaldı"). Gecikmişse kırmızı gösterilir.</summary>
public record AsiUyarisi(string Metin, bool Gecikmis);

/// <summary>
/// Hasta kartının üst kısmında gösterilen hesaplanmış bilgiler: kilo, yaş, son ziyaret, toplam ziyaret ve aşı uyarıları.
/// Hesaplar arayüzde değil burada yapılır; böylece testle denetlenebilir ve başka ekranlar da kullanabilir.
/// Boş alanlar hata vermez: kilo veya doğum tarihi yoksa "—" / "Bilinmiyor" yazılır.
/// </summary>
public class HastaKartiBilgileri
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    /// <summary>Kartta "yaklaşıyor" uyarısı verilecek gün sayısı (ana ekrandaki "Aşısı yaklaşan" kartıyla aynı).</summary>
    public const int YaklasanGun = 30;

    public HastaKartiBilgileri(Hayvan hayvan, DateTime? bugun = null)
    {
        var gun = (bugun ?? DateTime.Today).Date;
        Hayvan = hayvan;

        var muayeneler = hayvan.Muayeneler.OrderByDescending(m => m.Tarih).ToList();
        ZiyaretSayisi = muayeneler.Count;
        SonZiyaret = muayeneler.FirstOrDefault()?.Tarih;
        IlkZiyaret = muayeneler.LastOrDefault()?.Tarih;

        KiloMetni = hayvan.Kilo is { } kilo ? $"{kilo.ToString("0.###", Turkce)} kg" : "—";
        YasMetni = hayvan.YasMetni(gun);
        SonZiyaretMetni = SonZiyaret?.ToString("d MMM", Turkce) ?? "—";
        SonZiyaretAciklamasi = SonZiyaret is { } son ? GunOnce(son, gun) : "Henüz ziyaret yok";

        AsiUyarilari = AsiUyarilariniBul(hayvan, gun);
    }

    public Hayvan Hayvan { get; }
    public int ZiyaretSayisi { get; }
    public DateTime? SonZiyaret { get; }
    public DateTime? IlkZiyaret { get; }

    /// <summary>"4,2 kg"; kilo girilmemişse "—".</summary>
    public string KiloMetni { get; }

    /// <summary>"3 yaş", "5 aylık" ya da "Bilinmiyor".</summary>
    public string YasMetni { get; }

    /// <summary>"2 Ara"; hiç ziyaret yoksa "—".</summary>
    public string SonZiyaretMetni { get; }

    /// <summary>"Bugün", "Dün", "42 gün önce" ya da "Henüz ziyaret yok".</summary>
    public string SonZiyaretAciklamasi { get; }

    /// <summary>Gecikmiş veya 30 gün içinde yapılacak aşılar ve uygulamalar; önce gecikmişler.</summary>
    public List<AsiUyarisi> AsiUyarilari { get; }

    /// <summary>"Kedi · British Shorthair · Dişi, kısır · 6 yaş"</summary>
    public string KimlikSatiri
    {
        get
        {
            var cinsiyet = Hayvan.Cinsiyet == Cinsiyet.Bilinmiyor ? "Cinsiyet bilinmiyor" : Hayvan.Cinsiyet.GorunenAd();
            if (Hayvan.Kisir)
                cinsiyet += ", kısır";
            var yas = Hayvan.DogumTarihi is null ? "Yaş bilinmiyor" : YasMetni;
            return string.Join(" · ", new[] { Hayvan.Tur.GorunenAd(), Hayvan.Irk, cinsiyet, yas }.Where(p => !string.IsNullOrWhiteSpace(p)));
        }
    }

    private static string GunOnce(DateTime tarih, DateTime bugun)
    {
        int gun = (bugun - tarih.Date).Days;
        return gun switch
        {
            <= 0 => "Bugün",
            1 => "Dün",
            _ => $"{gun} gün önce",
        };
    }

    /// <summary>Her aşının yalnızca son kaydına bakılır: yeniden yapılmış eski dozlar uyarı vermez.</summary>
    private static List<AsiUyarisi> AsiUyarilariniBul(Hayvan hayvan, DateTime bugun)
    {
        var uyarilar = new List<(int KalanGun, AsiUyarisi Uyari)>();
        foreach (var grup in hayvan.AsiKayitlari.Where(a => a.SonrakiTarih is not null).GroupBy(a => a.AsiId))
        {
            var son = grup.OrderByDescending(a => a.UygulamaTarihi).First();
            int kalan = (son.SonrakiTarih!.Value.Date - bugun).Days;
            if (kalan > YaklasanGun)
                continue;

            var ad = son.Asi?.Ad ?? "Aşı";
            var metin = kalan switch
            {
                < 0 => $"{ad}: {-kalan} gün gecikti",
                0 => $"{ad}: bugün",
                _ => $"{ad}: {kalan} gün kaldı",
            };
            uyarilar.Add((kalan, new AsiUyarisi(metin, kalan < 0)));
        }
        return uyarilar.OrderBy(u => u.KalanGun).Select(u => u.Uyari).ToList();
    }
}
