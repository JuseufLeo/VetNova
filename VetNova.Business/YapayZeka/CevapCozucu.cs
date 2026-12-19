using System.Text.Json;

namespace VetNova.Business;

/// <summary>
/// Yapay zekanın cevabını okur. Modeller her zaman tam istenen biçimde yazmaz
/// (```json bloğu, başlıkları ayrı alanlar olarak vermek gibi); bu sınıf bu farkları tolere eder.
/// </summary>
internal static class CevapCozucu
{
    /// <summary>Baştaki/sondaki boşlukları ve ``` kod bloğu işaretlerini temizler.</summary>
    public static string TemizMetin(string cevap)
    {
        var metin = cevap.Trim();
        if (metin.StartsWith("```"))
        {
            int satirSonu = metin.IndexOf('\n');
            metin = satirSonu < 0 ? string.Empty : metin[(satirSonu + 1)..];
            if (metin.TrimEnd().EndsWith("```"))
                metin = metin.TrimEnd()[..^3];
        }
        return metin.Trim();
    }

    /// <summary>
    /// Düz metin istenen cevaplardan (hasta özeti, günün özeti) Markdown işaretlerini temizler:
    /// "# Başlık" satırları atılır, **kalın** yazı işaretleri kaldırılır. "- " madde işaretleri korunur.
    /// </summary>
    public static string DuzMetin(string cevap)
    {
        var satirlar = TemizMetin(cevap)
            .Split('\n')
            .Select(s => s.TrimEnd('\r'))
            .Where(s => !s.TrimStart().StartsWith('#'))
            .Select(s => s.Replace("**", string.Empty).Replace("__", string.Empty))
            .ToList();

        // Modelin en başa eklediği "Klinik Ekibi Günlük Özeti:" gibi başlık satırları atılır (madde olmayan, ':' ile biten kısa satır).
        while (satirlar.Count > 1 && (string.IsNullOrWhiteSpace(satirlar[0])
               || (satirlar[0].TrimEnd().EndsWith(':') && !satirlar[0].TrimStart().StartsWith('-') && satirlar[0].Length <= 60)))
            satirlar.RemoveAt(0);

        // Maddeler arasındaki boş satırlar kaldırılır (dar panelde yer kaplamasın).
        return string.Join("\n", satirlar.Where((s, i) => !string.IsNullOrWhiteSpace(s) || i == 0)).Trim();
    }

    public static (string TibbiKayit, string SahipMesaji, List<string> Uyarilar) NotCevabi(string cevap, string saglayici)
    {
        var metin = TemizMetin(cevap);
        int bas = metin.IndexOf('{');
        int son = metin.LastIndexOf('}');
        if (bas < 0 || son <= bas)
            throw Okunamadi(saglayici);

        try
        {
            using var belge = JsonDocument.Parse(metin[bas..(son + 1)]);
            var kok = belge.RootElement;

            var kayit = Alan(kok, "tibbiKayit", "tibbi_kayit", "tıbbiKayıt", "tibbiKayıt") is { } k ? MetneCevir(k) : string.Empty;
            var mesaj = Alan(kok, "sahipMesaji", "sahip_mesaji", "sahipMesajı") is { } m ? MetneCevir(m) : string.Empty;
            var uyarilar = Alan(kok, "uyarilar", "uyarılar") is { } u ? Liste(u) : new List<string>();

            if (string.IsNullOrWhiteSpace(kayit))
                throw Okunamadi(saglayici);

            return (kayit.Trim(), mesaj.Trim(), uyarilar);
        }
        catch (JsonException hata)
        {
            throw Okunamadi(saglayici, hata);
        }
    }

    /// <summary>Arama ölçütlerini okur. Eksik alan boş sayılır; tek değer yerine liste (ya da tersi) gelebilir.</summary>
    public static AramaOnerisi AramaCevabi(string cevap, string saglayici)
    {
        var metin = TemizMetin(cevap);
        int bas = metin.IndexOf('{');
        int son = metin.LastIndexOf('}');
        if (bas < 0 || son <= bas)
            throw Okunamadi(saglayici);
        try
        {
            using var belge = JsonDocument.Parse(metin[bas..(son + 1)]);
            List<string> Degerler(params string[] adlar)
                => Alan(belge.RootElement, adlar) is { ValueKind: not (JsonValueKind.Null or JsonValueKind.False) } d
                    ? Liste(d).Where(x => x.ToLowerInvariant() is not ("null" or "yok")).ToList() : [];

            return new AramaOnerisi
            {
                Turler = Degerler("turler", "tur", "türler", "tür"),
                Sikayetler = Degerler("sikayetler", "sikayet", "şikayetler", "şikayet"),
                Tarih = Degerler("tarih").FirstOrDefault(),
                Asi = Degerler("asi", "aşı"),
                Odeme = Degerler("odeme", "ödeme").FirstOrDefault(),
            };
        }
        catch (JsonException hata)
        {
            throw Okunamadi(saglayici, hata);
        }
    }

    /// <summary>Alanı büyük/küçük harf farkı gözetmeden ve birkaç olası yazımla arar.</summary>
    private static JsonElement? Alan(JsonElement nesne, params string[] adlar)
    {
        if (nesne.ValueKind != JsonValueKind.Object)
            return null;
        foreach (var ozellik in nesne.EnumerateObject())
        {
            if (adlar.Any(ad => string.Equals(ad, ozellik.Name, StringComparison.OrdinalIgnoreCase)))
                return ozellik.Value;
        }
        return null;
    }

    /// <summary>Metin, nesne ya da liste gelse de okunabilir düz metne çevirir.</summary>
    private static string MetneCevir(JsonElement deger) => deger.ValueKind switch
    {
        JsonValueKind.String => deger.GetString() ?? string.Empty,
        JsonValueKind.Object => string.Join("\n", deger.EnumerateObject().Select(o => $"{BasligiDuzelt(o.Name)}: {MetneCevir(o.Value)}")),
        JsonValueKind.Array => string.Join("\n", deger.EnumerateArray().Select(MetneCevir)),
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        _ => deger.ToString(),
    };

    private static List<string> Liste(JsonElement deger)
    {
        var ogeler = deger.ValueKind == JsonValueKind.Array
            ? deger.EnumerateArray().Select(MetneCevir)
            : MetneCevir(deger).Split('\n');
        return ogeler.Select(o => o.Trim().TrimStart('-', '•', ' ')).Where(o => o.Length > 0).ToList();
    }

    /// <summary>"onTani" / "on_tani" gibi alan adlarını "Ön tanı" gibi okunur başlığa çevirir.</summary>
    private static string BasligiDuzelt(string ad) => ad.ToLowerInvariant().Replace("_", "") switch
    {
        "anamnez" => "Anamnez",
        "bulgular" => "Bulgular",
        "ontani" or "öntanı" or "ontanı" => "Ön tanı",
        "tedavi" => "Tedavi",
        "plan" => "Plan",
        _ => ad,
    };

    private static IslemHatasiException Okunamadi(string saglayici, Exception? ic = null)
        => new($"{saglayici} cevabı beklenen biçimde değil. Lütfen tekrar deneyin.", ic);
}
