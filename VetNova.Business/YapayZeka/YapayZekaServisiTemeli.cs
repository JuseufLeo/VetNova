using System.Text.Json;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Tüm yapay zeka sağlayıcılarının ortak kodu: komutu hazırlama, kural uyarılarını ekleme, cevabı okuma
/// ve hataları Türkçe mesaja çevirme. Alt sınıflar (OllamaServisi, GeminiServisi) yalnızca
/// isteğin kendi sağlayıcılarına nasıl gönderileceğini yazar (şablon metot + çok biçimlilik).
/// </summary>
public abstract class YapayZekaServisiTemeli : IYapayZekaServisi
{
    public abstract string SaglayiciAdi { get; }

    /// <summary>Cevabın yanında ekranda görünen kısa kaynak adı. Varsayılan: sağlayıcı adı.</summary>
    public virtual string KaynakEtiketi => SaglayiciAdi;

    /// <summary>Varsayılan: hayır (güvenli taraf). Yerel sağlayıcı ezer.</summary>
    public virtual bool BuBilgisayarda => false;

    /// <summary>Varsayılan: hazırlık gerekmez (bulut sağlayıcılar). Yerel sağlayıcılar modeli belleğe yüklemek için ezer.</summary>
    public virtual Task HazirlaAsync(CancellationToken iptal = default) => Task.CompletedTask;

    /// <summary>Sağlayıcıya hiç ulaşılamadığında gösterilecek mesaj.</summary>
    protected abstract string UlasilamadiMesaji { get; }

    /// <summary>Komutu sağlayıcıya gönderir ve cevabın metnini döndürür.</summary>
    /// <param name="jsonIste">true ise sağlayıcıdan sadece JSON döndürmesi istenir.</param>
    protected abstract Task<string> TamamlaAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal);

    public async Task<MuayeneTaslagi> NotuDuzenleAsync(Muayene muayene, IReadOnlyList<Muayene> gecmisMuayeneler, CancellationToken iptal = default)
    {
        if (muayene.Hayvan is null)
            throw new GecersizVeriException("Muayenenin hasta bilgileri yüklenmemiş.");
        if (string.IsNullOrWhiteSpace(muayene.HekimNotu) && string.IsNullOrWhiteSpace(muayene.Sikayet))
            throw new GecersizVeriException("Hekim notu", "Yapay zekanın düzenleyebilmesi için önce hekim notunu yazın.");

        // Kesin uyarılar önce kodla bulunur ve yapay zekaya da bildirilir.
        var kuralUyarilari = KlinikUyarilar.Hepsi(muayene, gecmisMuayeneler);

        var cevap = await GuvenliTamamlaAsync(
            IstemSablonlari.NotSistemMesaji,
            IstemSablonlari.NotKullaniciMesaji(muayene, gecmisMuayeneler, kuralUyarilari),
            jsonIste: true, new KisiselBilgiMaskesi([muayene.Hayvan.Sahip], [muayene.Hayvan]), iptal).ConfigureAwait(false);

        var (tibbiKayit, sahipMesaji, yzUyarilari) = CevapCozucu.NotCevabi(cevap, SaglayiciAdi);

        return new MuayeneTaslagi
        {
            TibbiKayit = tibbiKayit,
            SahipMesaji = SahipMesajiniTamamla(sahipMesaji, muayene),
            Uyarilar = kuralUyarilari
                .Concat(yzUyarilari
                    .Where(u => !KuralUyarisiniTekrarliyor(u, kuralUyarilari))
                    .Select(u => new KlinikUyari { Tur = UyariTuru.Diger, Mesaj = u, KuralKaynakli = false }))
                .ToList(),
            Saglayici = SaglayiciAdi,
            Kaynak = KaynakEtiketi,
        };
    }

    public async Task<string> HastaOzetiAsync(Hayvan hastaKarti, CancellationToken iptal = default)
    {
        var cevap = await GuvenliTamamlaAsync(
            IstemSablonlari.HastaOzetiSistemMesaji,
            IstemSablonlari.HastaOzetiKullaniciMesaji(hastaKarti, DateTime.Today),
            jsonIste: false, new KisiselBilgiMaskesi([hastaKarti.Sahip], [hastaKarti]), iptal).ConfigureAwait(false);
        return MesajBicimleyici.ParazitIfadesiniDuzelt(CevapCozucu.DuzMetin(cevap));
    }

    public async Task<string> GunOzetiAsync(PanoOzeti pano, CancellationToken iptal = default)
    {
        var cevap = await GuvenliTamamlaAsync(
            IstemSablonlari.GunOzetiSistemMesaji,
            IstemSablonlari.GunOzetiKullaniciMesaji(pano, DateTime.Today),
            jsonIste: false,
            new KisiselBilgiMaskesi(pano.BugununAkisi.Select(r => r.Hayvan?.Sahip), pano.BugununAkisi.Select(r => r.Hayvan)),
            iptal).ConfigureAwait(false);
        return MesajBicimleyici.ParazitIfadesiniDuzelt(CevapCozucu.DuzMetin(cevap));
    }

    public async Task<string> AsiHatirlatmasiAsync(IReadOnlyList<AsiKaydi> kayitlar, DateTime bugun, CancellationToken iptal = default)
    {
        if (kayitlar.Count == 0)
            throw new GecersizVeriException("Hatırlatılacak aşı seçilmedi.");
        if (kayitlar.Any(k => k.Hayvan is null || k.Asi is null))
            throw new GecersizVeriException("Aşı kayıtlarının hayvan ve aşı bilgileri yüklenmemiş.");
        if (kayitlar.Select(k => k.Hayvan.SahipId).Distinct().Count() > 1)
            throw new GecersizVeriException("Bir hatırlatma mesajı yalnızca tek bir sahibin hayvanlarını kapsayabilir.");

        var cevap = await GuvenliTamamlaAsync(
            IstemSablonlari.AsiHatirlatmaSistemMesaji,
            IstemSablonlari.AsiHatirlatmaKullaniciMesaji(kayitlar, bugun),
            jsonIste: false,
            new KisiselBilgiMaskesi(kayitlar.Select(k => k.Hayvan.Sahip), kayitlar.Select(k => k.Hayvan)),
            iptal).ConfigureAwait(false);

        var govde = MesajBicimleyici.ParazitIfadesiniDuzelt(CevapCozucu.DuzMetin(cevap));
        return MesajBicimleyici.Tamamla(govde, kayitlar[0].Hayvan.Sahip?.AdSoyad, MesajBicimleyici.KlinikImzasi);
    }

    public async Task<AramaOnerisi> AramaSuzgeciAsync(AramaCumlesi cumle, CancellationToken iptal = default)
    {
        // Son kontrol burada: yedek ya da ayar değişse bile tanınmayan kelime içeren cümle internete çıkamaz.
        if (!BuBilgisayarda && !cumle.InterneteGidebilir)
            throw new IslemHatasiException($"Cümlede tanınmayan bir kelime olduğu için {KaynakEtiketi} kullanılmadı.");

        var cevap = await GuvenliTamamlaAsync(IstemSablonlari.AramaSistemMesaji, cumle.GidecekMetin,
            jsonIste: true, KisiselBilgiMaskesi.Bos, iptal).ConfigureAwait(false);
        return CevapCozucu.AramaCevabi(cevap, SaglayiciAdi);
    }

    /// <summary>
    /// İsteği gönderir; ağ, süre aşımı ve okuma hatalarını anlaşılır Türkçe mesaja çevirir.
    /// Gizlilik: göndermeden hemen önce metindeki sahip bilgileri (ad, telefon, e-posta, adres, mikroçip) maskelenir.
    /// </summary>
    private async Task<string> GuvenliTamamlaAsync(string sistem, string kullanici, bool jsonIste, KisiselBilgiMaskesi maske, CancellationToken iptal)
    {
        string cevap;
        try
        {
            cevap = await TamamlaAsync(sistem, maske.Uygula(kullanici), jsonIste, iptal).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (iptal.IsCancellationRequested)
        {
            throw; // Kullanıcı kendisi iptal etti; hata değil.
        }
        catch (TaskCanceledException hata)
        {
            throw new IslemHatasiException(
                $"{SaglayiciAdi} zamanında cevap vermedi. Model ilk çalıştırmada yavaş olabilir; biraz sonra tekrar deneyin.", hata);
        }
        catch (HttpRequestException hata)
        {
            throw new IslemHatasiException(UlasilamadiMesaji, hata);
        }
        catch (JsonException hata)
        {
            throw new IslemHatasiException($"{SaglayiciAdi} cevabı okunamadı. Lütfen tekrar deneyin.", hata);
        }

        if (string.IsNullOrWhiteSpace(cevap))
            throw new IslemHatasiException($"{SaglayiciAdi} boş cevap döndürdü. Lütfen tekrar deneyin.");
        return cevap;
    }

    /// <summary>
    /// Yapay zeka, kodun zaten bulduğu bir konuyu (tekrarlayan şikayet, alerji) tekrar yazdıysa
    /// aynı uyarı ekranda iki kez görünmesin diye atlanır.
    /// </summary>
    private static bool KuralUyarisiniTekrarliyor(string yzUyarisi, IReadOnlyList<KlinikUyari> kuralUyarilari)
    {
        var metin = yzUyarisi.ToLower(new System.Globalization.CultureInfo("tr-TR"));
        return (metin.Contains("tekrarla") && kuralUyarilari.Any(k => k.Tur == UyariTuru.TekrarlayanSikayet))
            || (metin.Contains("alerji") && kuralUyarilari.Any(k => k.Tur == UyariTuru.AlerjiCakismasi));
    }

    /// <summary>Muayene mesajı: selamlama sahibin adıyla, imza muayeneyi yapan hekimle (ikisi de bilgisayarda eklenir).</summary>
    private static string SahipMesajiniTamamla(string govde, Muayene muayene)
        => MesajBicimleyici.Tamamla(govde, muayene.Hayvan.Sahip?.AdSoyad,
            muayene.Veteriner?.GosterimAdi() ?? MesajBicimleyici.KlinikImzasi);
}
