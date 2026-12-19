using VetNova.Entities;

namespace VetNova.Business;

public enum OdemeOlcutu
{
    Odenmemis, // Kısmen ödenenler dahil: kalan borcu var
    Odenmis,
}

/// <summary>Aramanın tarih ölçütü: ekranda görünen adı ("Kasım 2026") ve kapsadığı günler.</summary>
public sealed record AramaTarihi(string Ad, TarihAraligi Aralik);

public enum EtiketTuru { Tur, Sikayet, Tarih, Asi, Odeme, Sahip, Hasta, Numara }

/// <summary>Ekranda görünen, tek tek kaldırılabilen ölçüt ("Tür: Kedi").</summary>
public sealed record AramaEtiketi(EtiketTuru Tur, string Deger, string Metin);

/// <summary>
/// Akıllı aramanın süzgeci: yapay zeka SQL yazmaz, cümle yalnızca bu sınırlı alanlara çevrilir.
/// Değiştirilemez (record): etiket kaldırılınca yeni bir süzgeç döner, yapay zeka yeniden çağrılmaz.
/// </summary>
public sealed record AramaSuzgeci
{
    public IReadOnlyList<HayvanTuru> Turler { get; init; } = [];
    /// <summary>Şikayet ya da tanıda aranacak kavramlar ("kusma"); birden fazlaysa biri yeter.</summary>
    public IReadOnlyList<string> Sikayetler { get; init; } = [];
    public AramaTarihi? Tarih { get; init; }
    public IReadOnlyList<AsiDurumu> AsiDurumlari { get; init; } = [];
    public OdemeOlcutu? Odeme { get; init; }
    public IReadOnlyList<string> Sahipler { get; init; } = [];
    public IReadOnlyList<string> Hastalar { get; init; } = [];
    /// <summary>Telefon ya da mikroçip numarasının yazılan rakamları.</summary>
    public IReadOnlyList<string> Numaralar { get; init; } = [];

    public bool Bos => Etiketler.Count == 0;

    /// <summary>Muayene üzerinden aranan ölçüt var mı? Bunların hepsi aynı ziyarette sağlanmalıdır.</summary>
    internal bool ZiyaretOlcutuVar => Sikayetler.Count > 0 || Tarih is not null || Odeme is not null;

    public IReadOnlyList<AramaEtiketi> Etiketler
    {
        get
        {
            var liste = new List<AramaEtiketi>();
            liste.AddRange(Sahipler.Select(s => new AramaEtiketi(EtiketTuru.Sahip, s, $"Sahip: {s}")));
            liste.AddRange(Hastalar.Select(h => new AramaEtiketi(EtiketTuru.Hasta, h, $"Hasta: {h}")));
            liste.AddRange(Numaralar.Select(n => new AramaEtiketi(EtiketTuru.Numara, n, n.Length == 15 ? $"Mikroçip: {n}" : $"Telefon: {n}")));
            liste.AddRange(Turler.Select(t => new AramaEtiketi(EtiketTuru.Tur, t.ToString(), $"Tür: {t.GorunenAd()}")));
            liste.AddRange(Sikayetler.Select(s => new AramaEtiketi(EtiketTuru.Sikayet, s, $"Şikayet: {s}")));
            if (Tarih is { } tarih)
                liste.Add(new AramaEtiketi(EtiketTuru.Tarih, tarih.Ad, tarih.Ad));
            liste.AddRange(AsiDurumlari.Select(a => new AramaEtiketi(EtiketTuru.Asi, a.ToString(), $"Aşı: {a.GorunenAd()}")));
            if (Odeme is { } odeme)
                liste.Add(new AramaEtiketi(EtiketTuru.Odeme, odeme.ToString(), odeme == OdemeOlcutu.Odenmis ? "Ödendi" : "Ödenmemiş borç"));
            return liste;
        }
    }

    /// <summary>Etiketin ölçütü çıkarılmış yeni süzgeç.</summary>
    public AramaSuzgeci Kaldir(AramaEtiketi e) => e.Tur switch
    {
        EtiketTuru.Tur => this with { Turler = Turler.Where(t => t.ToString() != e.Deger).ToList() },
        EtiketTuru.Sikayet => this with { Sikayetler = Sikayetler.Where(s => s != e.Deger).ToList() },
        EtiketTuru.Tarih => this with { Tarih = null },
        EtiketTuru.Asi => this with { AsiDurumlari = AsiDurumlari.Where(a => a.ToString() != e.Deger).ToList() },
        EtiketTuru.Odeme => this with { Odeme = null },
        EtiketTuru.Sahip => this with { Sahipler = Sahipler.Where(s => s != e.Deger).ToList() },
        EtiketTuru.Hasta => this with { Hastalar = Hastalar.Where(h => h != e.Deger).ToList() },
        _ => this with { Numaralar = Numaralar.Where(n => n != e.Deger).ToList() },
    };
}
