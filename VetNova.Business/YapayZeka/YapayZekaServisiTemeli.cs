using System.Text.Json;
using System.Text.RegularExpressions;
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
            jsonIste: true, iptal).ConfigureAwait(false);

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
        };
    }

    public async Task<string> HastaOzetiAsync(Hayvan hastaKarti, CancellationToken iptal = default)
    {
        var cevap = await GuvenliTamamlaAsync(
            IstemSablonlari.HastaOzetiSistemMesaji,
            IstemSablonlari.HastaOzetiKullaniciMesaji(hastaKarti, DateTime.Today),
            jsonIste: false, iptal).ConfigureAwait(false);
        return CevapCozucu.DuzMetin(cevap);
    }

    public async Task<string> GunOzetiAsync(PanoOzeti pano, CancellationToken iptal = default)
    {
        var cevap = await GuvenliTamamlaAsync(
            IstemSablonlari.GunOzetiSistemMesaji,
            IstemSablonlari.GunOzetiKullaniciMesaji(pano, DateTime.Today),
            jsonIste: false, iptal).ConfigureAwait(false);
        return CevapCozucu.DuzMetin(cevap);
    }

    /// <summary>İsteği gönderir; ağ, süre aşımı ve okuma hatalarını anlaşılır Türkçe mesaja çevirir.</summary>
    private async Task<string> GuvenliTamamlaAsync(string sistem, string kullanici, bool jsonIste, CancellationToken iptal)
    {
        string cevap;
        try
        {
            cevap = await TamamlaAsync(sistem, kullanici, jsonIste, iptal).ConfigureAwait(false);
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

    // Modelin kendi eklediği selamlama ("Sayın Duman sahibim," gibi) ve kapanış/imza satırları.
    private static readonly Regex SelamlamaIfadesi =
        new(@"^\s*(Sayın|Değerli|Sevgili|Merhaba|Kıymetli)\b[^,\n]{0,60}[,!]\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex KapanisSatiri =
        new(@"^\s*(Saygı|Sevgi|Sağlıklı günler|Geçmiş olsun|Dr\.|VetNova).*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Sahip mesajının selamlamasını ve imzasını bilgisayarda ekler. Böylece sahibin adı yapay zekaya hiç gönderilmez
    /// ve her model aynı düzgün biçimde başlayıp biter (küçük modeller yer tutucuları her zaman doğru kullanamıyor).
    /// </summary>
    private static string SahipMesajiniTamamla(string govde, Muayene muayene)
    {
        var metin = govde
            .Replace(IstemSablonlari.SahipYeri, string.Empty)
            .Replace(IstemSablonlari.HekimYeri, string.Empty);
        metin = SelamlamaIfadesi.Replace(metin.Trim(), string.Empty, 1);

        var satirlar = metin.Split('\n').Select(s => s.TrimEnd('\r')).ToList();
        while (satirlar.Count > 0 && (string.IsNullOrWhiteSpace(satirlar[^1]) || KapanisSatiri.IsMatch(satirlar[^1])))
            satirlar.RemoveAt(satirlar.Count - 1);
        metin = string.Join("\n", satirlar).Trim();

        var selamlama = muayene.Hayvan.Sahip?.AdSoyad is { Length: > 0 } ad ? $"Sayın {ad}," : "Değerli hayvan sahibimiz,";
        var imza = muayene.Veteriner?.GosterimAdi() ?? "VetNova Veteriner Kliniği";
        return $"{selamlama}\n\n{metin}\n\nSağlıklı günler dileriz,\n{imza}";
    }
}
