using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yapay zekanın önerdiği ölçütler. Henüz doğrulanmamış ham metinlerdir; AramaDogrulayici'dan geçmeden aramada kullanılmaz.
/// </summary>
public sealed record AramaOnerisi
{
    public IReadOnlyList<string> Turler { get; init; } = [];
    public IReadOnlyList<string> Sikayetler { get; init; } = [];
    public string? Tarih { get; init; }
    public IReadOnlyList<string> Asi { get; init; } = [];
    public string? Odeme { get; init; }
}

/// <summary>
/// Yapay zekanın önerisini süzgece çevirir. Kural: ölçütün cümlede karşılığı yoksa kabul edilmez ("kedi" geçmiyorsa
/// "Tür: Kedi" olmaz); cümlede açıkça yazan ölçüt ise yapay zeka atlamış olsa da eklenir. Eş anlamlılar kabul edilir:
/// "kusan" → kusma, "borcu olan" → ödenmemiş. Yazım hatası da karşılık sayılır, ama yalnızca yapay zeka ile yazım benzerliği
/// aynı şeyi söylüyorsa: "kdi" + "Kedi" önerisi → kedi. Tarihi her zaman kodumuz hesaplar.
/// </summary>
internal static class AramaDogrulayici
{
    private const int EnFazlaSikayet = 3;

    /// <param name="kayitlardaGeciyor">Sözlükte olmayan bir şikayet kelimesi gerçek kayıtlarda var mı? ("hava" → yok)</param>
    /// <returns>Süzgeç ve ekranda "Anlaşılmadı: ..." diye gösterilecek parçalar. Hiçbir şey anlaşılmadıysa süzgeç boştur.</returns>
    public static (AramaSuzgeci Suzgec, IReadOnlyList<string> Anlasilmayanlar) Dogrula(
        AramaOnerisi oneri, AramaCumlesi cumle, DateTime bugun, Func<string, bool> kayitlardaGeciyor)
    {
        var kelimeler = cumle.Kelimeler;
        var anlasilmayan = cumle.Gizlenenler.ToList();

        // "Kusmayan", "olmayan", "hariç": tersini gösterip yanıltmaktansa hiç arama yapılmaz.
        if (AramaSozlugu.KarsilanmayanOlumsuzlukVar(kelimeler))
            return (new AramaSuzgeci(), ["olumsuz istek (\"olmayan\", \"hariç\" gibi)"]);

        var bilinmeyen = cumle.Bilinmeyenler.ToList();
        bool HataliYazilmis(Func<string, bool> benziyor)
        {
            var kelime = bilinmeyen.FirstOrDefault(benziyor);
            return kelime is not null && bilinmeyen.Remove(kelime);
        }

        var turler = AramaSozlugu.TurleriBul(kelimeler).ToList();
        foreach (var tur in AramaSozlugu.TurleriBul(oneri.Turler.Select(TurkceMetin.Kucult)).Except(turler).ToList())
            if (HataliYazilmis(k => AramaSozlugu.YazimHatasiOlabilir(k, tur)))
                turler.Add(tur);

        var sikayetler = AramaSozlugu.KavramlariBul(kelimeler).ToList();
        foreach (var onerilen in oneri.Sikayetler.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            var parcalar = TurkceMetin.Kucult(onerilen).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (AramaSozlugu.KavramlariBul(parcalar) is { Count: > 0 } kavramlar)
            {
                // Sözlükteki kavramlar cümleden zaten bulundu; cümlede yoksa ya yazım hatasıdır ya da uydurma.
                foreach (var eksik in kavramlar.Except(sikayetler).ToList())
                    if (HataliYazilmis(k => AramaSozlugu.YazimHatasiOlabilir(k, eksik)))
                        sikayetler.Add(eksik);
                continue;
            }
            foreach (var kelime in bilinmeyen.Where(b => parcalar.Any(p => AyniKok(p, b))).ToList())
            {
                var kavram = parcalar.First(p => AyniKok(p, kelime));
                if (!kayitlardaGeciyor(kavram))
                    continue;
                bilinmeyen.Remove(kelime);
                if (!sikayetler.Contains(kavram))
                    sikayetler.Add(kavram);
            }
        }

        var tarihKodu = TarihIfadesiKurali.CumledenBul(string.Join(" ", kelimeler))
            ?? (AramaSozlugu.TarihIpucuVar(kelimeler) ? oneri.Tarih : null);
        var odeme = AramaSozlugu.OdemeBul(kelimeler)
            ?? (AramaSozlugu.OdemeKonusuVar(kelimeler) ? OdemeCoz(oneri.Odeme) : null);
        var asi = AramaSozlugu.AsiBul(kelimeler);
        if (asi.Count == 0 && AramaSozlugu.AsiIpucuVar(kelimeler))
            asi = oneri.Asi.Select(AsiCoz).OfType<AsiDurumu>().Distinct().ToList();

        var suzgec = cumle.Kisiler with
        {
            Turler = turler,
            Sikayetler = sikayetler.Take(EnFazlaSikayet).ToList(),
            Tarih = TarihIfadesiKurali.Coz(tarihKodu, bugun),
            Odeme = odeme,
            AsiDurumlari = asi,
        };

        // Konusu geçen ama ölçüte çevrilemeyen parçalar sessizce atlanmaz.
        if (odeme is null && AramaSozlugu.OdemeKonusuVar(kelimeler))
            anlasilmayan.Add("ödeme durumu");
        if (asi.Count == 0 && AramaSozlugu.AsiKonusuVar(kelimeler))
            anlasilmayan.Add("aşı durumu");
        anlasilmayan.AddRange(bilinmeyen);

        // "Bugün hava nasıl": yalnızca tarih tanındı, cümlenin asıl konusu tanınmadı. Bugünün hastalarını göstermek uydurma olur.
        bool yalnizcaTarih = suzgec.Etiketler.All(e => e.Tur == EtiketTuru.Tarih);
        return (yalnizcaTarih && anlasilmayan.Count > 0 ? new AramaSuzgeci() : suzgec, anlasilmayan.Distinct().ToList());
    }

    private static bool AyniKok(string a, string b)
    {
        if (a.Length < 3 || b.Length < 3)
            return false;
        var (x, y) = (AramaMetni.Sade(a), AramaMetni.Sade(b));
        int ortak = x.Zip(y).TakeWhile(h => h.First == h.Second).Count();
        return ortak >= Math.Max(3, Math.Min(x.Length, y.Length) - 2);
    }

    private static OdemeOlcutu? OdemeCoz(string? deger) => AramaMetni.Sade(deger ?? string.Empty) switch
    {
        "odenmemis" => OdemeOlcutu.Odenmemis,
        "odenmis" => OdemeOlcutu.Odenmis,
        _ => null,
    };

    private static AsiDurumu? AsiCoz(string deger) => AramaMetni.Sade(deger) switch
    {
        "gecikti" or "gecikmis" => AsiDurumu.Gecikti,
        "yaklasiyor" or "yaklasan" => AsiDurumu.Yaklasiyor,
        _ => null,
    };
}
