using VetNova.Entities;

namespace VetNova.Business;

public enum VitalTuru
{
    Ates,
    Nabiz,
    Solunum,
}

/// <summary>
/// Muayene ekranındaki vital kutularının altında yazan "Normal / Hafif yüksek / Düşük" etiketi.
/// Yalnızca bilgi amaçlıdır: hiçbir kaydı engellemez, tanı koymaz. Aralıklar türe göre bir Dictionary'de tutulur;
/// aralığı bilinmeyen türlerde (kuş, sürüngen...) etiket gösterilmez.
/// </summary>
public static class VitalKurallari
{
    /// <summary>Yetişkin hayvan için yaklaşık normal aralıklar (ateş °C, nabız ve solunum dakikada).</summary>
    private static readonly Dictionary<(HayvanTuru Tur, VitalTuru Vital), (decimal Alt, decimal Ust)> Araliklar = new()
    {
        [(HayvanTuru.Kopek, VitalTuru.Ates)] = (37.5m, 39.2m),
        [(HayvanTuru.Kopek, VitalTuru.Nabiz)] = (60, 140),
        [(HayvanTuru.Kopek, VitalTuru.Solunum)] = (10, 30),
        [(HayvanTuru.Kedi, VitalTuru.Ates)] = (38.0m, 39.2m),
        [(HayvanTuru.Kedi, VitalTuru.Nabiz)] = (140, 220),
        [(HayvanTuru.Kedi, VitalTuru.Solunum)] = (20, 30),
        [(HayvanTuru.Tavsan, VitalTuru.Ates)] = (38.5m, 40.0m),
        [(HayvanTuru.Tavsan, VitalTuru.Nabiz)] = (130, 325),
        [(HayvanTuru.Tavsan, VitalTuru.Solunum)] = (30, 60),
    };

    /// <summary>"Normal", "Hafif yüksek", "Yüksek", "Düşük"; değer girilmediyse ya da aralık bilinmiyorsa null.</summary>
    public static string? Degerlendir(HayvanTuru tur, VitalTuru vital, decimal? deger)
    {
        if (deger is null || !Araliklar.TryGetValue((tur, vital), out var aralik))
            return null;
        if (deger < aralik.Alt)
            return "Düşük";
        if (deger <= aralik.Ust)
            return "Normal";

        // Ateşte 0,6 °C'ye kadar, nabız/solunumda üst sınırın %15'ine kadar aşım "hafif" sayılır.
        decimal hafifSinir = vital == VitalTuru.Ates ? 0.6m : aralik.Ust * 0.15m;
        return deger - aralik.Ust <= hafifSinir ? "Hafif yüksek" : "Yüksek";
    }

    /// <summary>Kilo kutusu için önceki ölçüme göre değişim: "Stabil", "+%8", "−%12"; önceki yoksa null.</summary>
    public static string? KiloDegisimi(decimal? simdi, decimal? onceki)
    {
        if (simdi is null || onceki is null or 0)
            return null;
        var yuzde = (simdi.Value - onceki.Value) / onceki.Value * 100;
        if (Math.Abs(yuzde) < 3)
            return "Stabil";
        return (yuzde > 0 ? "+%" : "−%") + Math.Round(Math.Abs(yuzde)).ToString("0");
    }
}
