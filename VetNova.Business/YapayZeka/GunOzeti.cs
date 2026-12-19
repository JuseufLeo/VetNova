using System.Globalization;
using System.Text;
using System.Text.Json;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>Ana ekrandaki "Günün özeti" panelinin içeriği.</summary>
public class GunOzetiSonucu
{
    public string Metin { get; init; } = string.Empty;

    /// <summary>true: yapay zeka yazdı. false: yapay zeka çalışmadığı için sayılardan hazır özet oluşturuldu.</summary>
    public bool YapayZekaIle { get; init; }

    public DateTime HazirlanmaZamani { get; init; } = DateTime.Now;

    /// <summary>Yapay zeka yazdıysa kaynağı: "Yerel yapay zeka" ya da "Gemini (yedek)".</summary>
    public string? Kaynak { get; init; }

    /// <summary>Hazır özet kullanıldıysa nedeni (ör. "Ollama'ya ulaşılamadı").</summary>
    public string? SablonNedeni { get; init; }
}

/// <summary>
/// Günün özetini bir dosyada saklar; böylece yapay zeka günde bir kez çağrılır, ana ekrana her girişte beklenmez.
/// Dosya: %LOCALAPPDATA%\VetNova\gunun-ozeti.json. Yalnızca yapay zekanın yazdığı özetler saklanır.
/// </summary>
public class GunOzetiOnbellegi
{
    private readonly string _dosya;

    public GunOzetiOnbellegi(string? klasor = null)
    {
        klasor ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VetNova");
        _dosya = Path.Combine(klasor, "gunun-ozeti.json");
    }

    /// <summary>Verilen güne ait saklanmış özet; yoksa ya da okunamazsa null.</summary>
    public GunOzetiSonucu? Oku(DateTime gun)
    {
        try
        {
            if (!File.Exists(_dosya))
                return null;
            var sonuc = JsonSerializer.Deserialize<GunOzetiSonucu>(File.ReadAllText(_dosya, Encoding.UTF8));
            return sonuc is not null && sonuc.HazirlanmaZamani.Date == gun.Date ? sonuc : null;
        }
        catch (Exception)
        {
            return null; // Bozuk dosya: özet yeniden hazırlanır.
        }
    }

    public void Yaz(GunOzetiSonucu sonuc)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_dosya)!);
            File.WriteAllText(_dosya, JsonSerializer.Serialize(sonuc), Encoding.UTF8);
        }
        catch (Exception)
        {
            // Saklanamazsa bir sonraki girişte yeniden hazırlanır; uygulama etkilenmez.
        }
    }

    /// <summary>Demo verisi yenilendiğinde eski özet geçersiz olur.</summary>
    public void Temizle()
    {
        try
        {
            File.Delete(_dosya);
        }
        catch (Exception)
        {
            // Silinemezse (ör. dosya o an kullanımda) demo verisinin yenilenmesi durmasın; özet ↻ düğmesiyle yeniden hazırlanabilir.
        }
    }
}

/// <summary>Yapay zeka çalışmadığında sayılardan oluşturulan kısa günün özeti.</summary>
public static class GunOzetiSablonu
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    public static string Olustur(PanoOzeti pano)
    {
        var satirlar = new List<string>
        {
            $"- Bugün {pano.BugunkuRandevuSayisi} randevu var; {pano.TamamlananRandevuSayisi} tanesi tamamlandı.",
        };

        if (pano.SiradakiHasta is { } s)
            satirlar.Add($"- Sıradaki hasta: {s.Hayvan?.Ad} ({s.Hayvan?.Tur.GorunenAd()}), {s.Tarih:HH:mm}, {s.Neden ?? "neden belirtilmedi"}.");

        var operasyonlar = pano.BugununAkisi.Where(r => r.Tur == RandevuTuru.Operasyon && r.Durum != RandevuDurumu.Iptal).ToList();
        if (operasyonlar.Count > 0)
            satirlar.Add($"- {operasyonlar.Count} operasyon planlı: {string.Join(", ", operasyonlar.Select(o => $"{o.Hayvan?.Ad} {o.Tarih:HH:mm}"))}.");

        satirlar.Add($"- Aşısı 30 gün içinde yaklaşan {pano.AsisiYaklasanSayisi}, gecikmiş {pano.AsisiGecikmisSayisi} kayıt var.");
        satirlar.Add($"- Bekleyen ödeme: {pano.BekleyenOdemeSayisi} fatura, {pano.BekleyenOdemeTutari.ToString("N0", Turkce)} TL.");
        return string.Join("\n", satirlar);
    }
}
