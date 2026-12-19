using Microsoft.EntityFrameworkCore;
using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Süzgece uyan hastaları EF Core ile bulur. Yalnızca okur: kaydeden, değiştiren ya da silen bir metodu yoktur.
/// Tür, tarih ve ödeme veritabanında süzülür; şikayet ve ad karşılaştırması, veritabanı Türkçe İ/ı harflerini
/// doğru eşleştirmediği için diğer aramalardaki gibi bellekte yapılır.
/// </summary>
public class AramaServisi : ServisTemeli
{
    private static readonly System.Globalization.CultureInfo Turkce = new("tr-TR");

    public AramaServisi(Func<VetNovaDbContext>? contextFabrikasi = null) : base(contextFabrikasi)
    {
    }

    /// <summary>
    /// Süzgeçteki bütün ölçütleri sağlayan hastalar, ada göre sıralı. Şikayet, tarih ve ödeme aynı ziyarette aranır;
    /// aşı durumu bugüne göredir ve Aşılar ekranıyla aynı kuraldan gelir. Boş süzgeç sonuç döndürmez.
    /// </summary>
    public List<HastaListesiSatiri> Ara(AramaSuzgeci suzgec, DateTime? bugun = null)
    {
        if (suzgec.Bos)
            return [];
        var gun = (bugun ?? DateTime.Today).Date;
        return Calistir(db =>
        {
            var hayvanlar = db.Hayvanlar.AsNoTracking();
            if (suzgec.Turler.Count > 0)
                hayvanlar = hayvanlar.Where(h => suzgec.Turler.Contains(h.Tur));

            var nedenler = new List<Dictionary<int, string>>();
            if (suzgec.ZiyaretOlcutuVar)
                nedenler.Add(UyanZiyaretler(hayvanlar.SelectMany(h => h.Muayeneler), suzgec));
            if (suzgec.AsiDurumlari.Count > 0)
                nedenler.Add(UyanAsilar(suzgec.AsiDurumlari, gun));

            return HayvanServisi.ListeSatirlari(hayvanlar)
                .Where(s => nedenler.All(n => n.ContainsKey(s.Id)) && KisiUyar(s, suzgec))
                .Select(s =>
                {
                    s.EslesenKayit = string.Join(" · ", nedenler.Select(n => n[s.Id]));
                    return s;
                })
                .OrderBy(s => s.Ad, TurkceMetin.Sira)
                .ToList();
        });
    }

    /// <summary>
    /// Yapay zeka cevap vermeyince yapılan kelime araması: kelimelerin hepsi hastanın adında, türünde, ırkında, sahibinde
    /// ya da ziyaretlerinin şikayet/tanısında geçmelidir.
    /// </summary>
    public List<HastaListesiSatiri> KelimeAra(IReadOnlyList<string> kelimeler, AramaSuzgeci kisiler)
        => Calistir(db =>
        {
            if (kelimeler.Count == 0 && kisiler.Bos)
                return new List<HastaListesiSatiri>();
            var kokler = kelimeler.Select(KelimeKokleri).ToList();
            var ziyaretler = db.Muayeneler.AsNoTracking().Select(m => new { m.HayvanId, m.Sikayet, m.Tani }).ToList()
                .ToLookup(m => m.HayvanId, m => TurkceMetin.Kucult($"{m.Sikayet} {m.Tani}"));

            return HayvanServisi.ListeSatirlari(db.Hayvanlar)
                .Where(s => KisiUyar(s, kisiler))
                .Where(s =>
                {
                    var metin = TurkceMetin.Kucult($"{s.Ad} {s.TurAdi} {s.Irk} {s.SahipAdi}");
                    return kokler.All(k => k.Any(metin.Contains) || ziyaretler[s.Id].Any(z => k.Any(z.Contains)));
                })
                .OrderBy(s => s.Ad, TurkceMetin.Sira)
                .ToList();
        });

    private static string[] KelimeKokleri(string kelime)
        => AramaSozlugu.TurleriBul([kelime]).Select(t => TurkceMetin.Kucult(t.GorunenAd()))
            .Concat(AramaSozlugu.KavramlariBul([kelime]).SelectMany(AramaSozlugu.KayitKokleri))
            .DefaultIfEmpty(AramaMetni.Kok(kelime)).ToArray();

    /// <summary>Cümleden kişi ve hasta adlarını ayırmak için kayıtlı adlar (bu bilgisayarda kalır, yapay zekaya gitmez).</summary>
    internal (List<string> Sahipler, List<string> Hastalar) KayitliAdlar()
        => Calistir(db => (db.Sahipler.Select(s => s.AdSoyad).ToList(), db.Hayvanlar.Select(h => h.Ad).Distinct().ToList()));

    /// <summary>Sözlükte olmayan bir şikayet kelimesi herhangi bir kayıtta geçiyor mu?</summary>
    internal bool KayitlardaGeciyor(string sikayet)
        => Calistir(db =>
        {
            var kokler = AramaSozlugu.KayitKokleri(sikayet);
            return db.Muayeneler.AsNoTracking().Select(m => m.Sikayet + " " + m.Tani).Distinct().AsEnumerable()
                .Select(TurkceMetin.Kucult).Any(m => kokler.Any(m.Contains));
        });

    /// <summary>Hayvan numarası → ölçütlere uyan en son ziyaretinin kısa açıklaması.</summary>
    private static Dictionary<int, string> UyanZiyaretler(IQueryable<Muayene> muayeneler, AramaSuzgeci suzgec)
    {
        if (suzgec.Tarih is { } tarih)
            muayeneler = muayeneler.Where(m => m.Tarih >= tarih.Aralik.Baslangic && m.Tarih < tarih.Aralik.Bitis);
        if (suzgec.Odeme is { } odeme)
            muayeneler = odeme == OdemeOlcutu.Odenmemis
                ? muayeneler.Where(m => m.Fatura != null && m.Fatura.Durum != FaturaDurumu.Odendi)
                : muayeneler.Where(m => m.Fatura != null && m.Fatura.Durum == FaturaDurumu.Odendi);

        var kokler = suzgec.Sikayetler.SelectMany(AramaSozlugu.KayitKokleri).ToList();
        return muayeneler
            .Select(m => new { m.HayvanId, m.Tarih, m.Sikayet, m.Tani, Borc = m.Fatura == null ? 0 : m.Fatura.Toplam - m.Fatura.Odenen })
            .ToList()
            .Where(m => kokler.Count == 0 || kokler.Any(TurkceMetin.Kucult($"{m.Sikayet} {m.Tani}").Contains))
            .GroupBy(m => m.HayvanId)
            .ToDictionary(g => g.Key, g =>
            {
                var son = g.MaxBy(m => m.Tarih)!;
                var borc = suzgec.Odeme == OdemeOlcutu.Odenmemis ? $" · borç {g.Sum(m => m.Borc).ToString("N2", Turkce)} ₺" : string.Empty;
                return $"{son.Tarih:dd.MM.yyyy} · {son.Sikayet}{borc}";
            });
    }

    private Dictionary<int, string> UyanAsilar(IReadOnlyList<AsiDurumu> durumlar, DateTime bugun)
        => new AsiServisi(ContextFabrikasi).ListeGetir(null, durumlar, bugun).Satirlar
            .GroupBy(a => a.HayvanId)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(a => a.KalanGun switch
            {
                null => a.AsiAdi,
                < 0 and var k => $"{a.AsiAdi} {-k} gün gecikti",
                0 => $"{a.AsiAdi} bugün",
                var k => $"{a.AsiAdi} {k} gün kaldı",
            })));

    private static bool KisiUyar(HastaListesiSatiri s, AramaSuzgeci suzgec)
        => (suzgec.Sahipler.Count == 0 || suzgec.Sahipler.Any(a => AdUyar(s.SahipAdi, a)))
        && (suzgec.Hastalar.Count == 0 || suzgec.Hastalar.Any(a => AdUyar(s.Ad, a)))
        && (suzgec.Numaralar.Count == 0 || suzgec.Numaralar.Any(n => NumaraUyar(s.SahipTelefon, n) || NumaraUyar(s.MikrocipNo, n)));

    /// <summary>Aranan adın her kelimesi kayıttaki adda tam kelime olarak geçmeli ("Can", "Canan"ı bulmaz).</summary>
    private static bool AdUyar(string kayitli, string aranan)
    {
        var parcalar = AramaMetni.Sade(kayitli).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return AramaMetni.Sade(aranan).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(parcalar.Contains);
    }

    /// <summary>"+90 555 000 20 01", "05550002001" ve "2001" aynı telefonu bulur.</summary>
    private static bool NumaraUyar(string? kayitli, string aranan)
    {
        var rakamlar = string.Concat((kayitli ?? string.Empty).Where(char.IsDigit));
        var n = aranan.Length > 10 && aranan.Length < 15 ? aranan[^10..] : aranan;
        return rakamlar.Contains(n);
    }
}
