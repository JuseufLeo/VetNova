using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yapay zeka çalışmadığında (Ollama kapalı, internet yok) kullanılan hazır hatırlatma metni.
/// Böylece hatırlatma özelliği yapay zekaya bağımlı kalmaz.
/// Parazit uygulamaları aşı olmadığı için metinde "aşı" yerine "uygulama" denir.
/// </summary>
public static class HatirlatmaSablonu
{
    public static string Olustur(IReadOnlyList<AsiKaydi> kayitlar, DateTime bugun)
    {
        if (kayitlar.Count == 0)
            throw new GecersizVeriException("Hatırlatılacak aşı veya uygulama seçilmedi.");

        var gecikmis = kayitlar.Where(k => AsiDurumKurali.Hesapla(k, bugun) == AsiDurumu.Gecikti).OrderBy(k => k.SonrakiTarih).ToList();
        var yaklasan = kayitlar.Except(gecikmis).OrderBy(k => k.SonrakiTarih).ToList();

        var cumleler = new List<string>();
        if (gecikmis.Count > 0)
        {
            cumleler.Add($"Kayıtlarımıza göre zamanı geçmiş {TurAdi(gecikmis)}: {Liste(gecikmis)}.");
            cumleler.Add($"{KorumaOzne(gecikmis)} can dostlarımızı hastalıklara karşı korur; en kısa sürede randevu almanızı rica ederiz.");
        }
        if (yaklasan.Count > 0)
        {
            cumleler.Add($"Zamanı yaklaşan {TurAdi(yaklasan)}: {Liste(yaklasan)}.");
            cumleler.Add("Uygun olduğunuz bir gün için randevu almanızı öneririz.");
        }
        cumleler.Add("Sorularınız için kliniğimize her zaman ulaşabilirsiniz.");

        return MesajBicimleyici.Tamamla(string.Join(" ", cumleler), kayitlar[0].Hayvan?.Sahip?.AdSoyad, MesajBicimleyici.KlinikImzasi);
    }

    private static bool Uygulama(AsiKaydi k) => k.Asi?.ParazitUygulamasi == true;

    /// <summary>"aşı", "aşılar", "uygulama", "uygulamalar" ya da karışıksa "aşı ve uygulamalar".</summary>
    private static string TurAdi(IReadOnlyCollection<AsiKaydi> kayitlar)
    {
        bool tek = kayitlar.Count == 1;
        if (kayitlar.All(Uygulama)) return tek ? "uygulama" : "uygulamalar";
        if (kayitlar.Any(Uygulama)) return "aşı ve uygulamalar";
        return tek ? "aşı" : "aşılar";
    }

    private static string KorumaOzne(IReadOnlyCollection<AsiKaydi> kayitlar)
        => kayitlar.All(Uygulama) ? "Düzenli koruyucu uygulamalar"
         : kayitlar.Any(Uygulama) ? "Aşılar ve koruyucu uygulamalar"
         : "Aşılar";

    /// <summary>"Mia – Karma aşı (kedi), 24 Kasım 2026; Mia – İç parazit uygulaması, 9 Aralık 2026"</summary>
    private static string Liste(IEnumerable<AsiKaydi> kayitlar)
        => string.Join("; ", kayitlar.Select(k =>
            $"{k.Hayvan?.Ad} – {k.Asi?.Ad}" + (k.SonrakiTarih is null ? string.Empty : $", {MesajBicimleyici.UzunTarih(k.SonrakiTarih.Value)}")));
}
