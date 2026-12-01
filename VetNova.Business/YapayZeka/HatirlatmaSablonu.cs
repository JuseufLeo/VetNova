using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yapay zeka çalışmadığında (Ollama kapalı, internet yok) kullanılan hazır hatırlatma metni.
/// Böylece hatırlatma özelliği yapay zekaya bağımlı kalmaz.
/// </summary>
public static class HatirlatmaSablonu
{
    public static string Olustur(IReadOnlyList<AsiKaydi> kayitlar, DateTime bugun)
    {
        if (kayitlar.Count == 0)
            throw new GecersizVeriException("Hatırlatılacak aşı seçilmedi.");

        var gecikmis = kayitlar.Where(k => AsiZamani.Gecikmis(k, bugun)).OrderBy(k => k.SonrakiTarih).ToList();
        var yaklasan = kayitlar.Except(gecikmis).OrderBy(k => k.SonrakiTarih).ToList();

        var cumleler = new List<string>();
        if (gecikmis.Count > 0)
        {
            cumleler.Add($"Kayıtlarımıza göre zamanı geçmiş {(gecikmis.Count == 1 ? "aşı" : "aşılar")}: {Liste(gecikmis)}.");
            cumleler.Add("Aşılar can dostlarımızı hastalıklara karşı korur; en kısa sürede randevu almanızı rica ederiz.");
        }
        if (yaklasan.Count > 0)
        {
            cumleler.Add($"Zamanı yaklaşan {(yaklasan.Count == 1 ? "aşı" : "aşılar")}: {Liste(yaklasan)}.");
            cumleler.Add("Uygun olduğunuz bir gün için randevu almanızı öneririz.");
        }
        cumleler.Add("Sorularınız için kliniğimize her zaman ulaşabilirsiniz.");

        return MesajBicimleyici.Tamamla(string.Join(" ", cumleler), kayitlar[0].Hayvan?.Sahip?.AdSoyad, MesajBicimleyici.KlinikImzasi);
    }

    /// <summary>"Mia – Karma aşı (kedi), 24 Kasım 2026; Mia – İç parazit, 9 Aralık 2026"</summary>
    private static string Liste(IEnumerable<AsiKaydi> kayitlar)
        => string.Join("; ", kayitlar.Select(k =>
            $"{k.Hayvan?.Ad} – {k.Asi?.Ad}" + (k.SonrakiTarih is null ? string.Empty : $", {MesajBicimleyici.UzunTarih(k.SonrakiTarih.Value)}")));
}
