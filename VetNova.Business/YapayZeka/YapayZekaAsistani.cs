using VetNova.Data;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Arayüzün yapay zeka için kullanacağı tek sınıf. Gerekli bilgileri servislerden toplar ve sağlayıcıya gönderir.
/// Hiçbir şeyi kendisi kaydetmez: hekim taslağı onaylayınca arayüz
/// MuayeneServisi.YapayZekaCiktisiniKaydet(..., hekimOnayladi: true) metodunu çağırır.
/// </summary>
public class YapayZekaAsistani
{
    private const int EnFazlaGecmisZiyaret = 5;

    private readonly YedekliYapayZekaServisi _yapayZeka;
    private readonly MuayeneServisi _muayeneler;
    private readonly HayvanServisi _hayvanlar;
    private readonly OzetServisi _ozet;
    private readonly AsiHatirlatmaServisi _hatirlatmalar;
    private readonly GunOzetiOnbellegi _gunOzetiOnbellegi;
    private readonly AramaServisi _arama;

    /// <param name="yapayZeka">
    /// Verilmezse ayar dosyasındaki sağlayıcı yedeğiyle kullanılır (Ollama → Gemini). Yedeksiz bir sağlayıcı verilirse
    /// (testler) yedeksiz sarılır: yine en fazla 20 sn beklenir.
    /// </param>
    /// <param name="gunOzetiOnbellegi">Testler kendi geçici klasörünü verir; verilmezse %LOCALAPPDATA%\VetNova kullanılır.</param>
    public YapayZekaAsistani(IYapayZekaServisi? yapayZeka = null, Func<VetNovaDbContext>? contextFabrikasi = null,
                             GunOzetiOnbellegi? gunOzetiOnbellegi = null)
    {
        _yapayZeka = yapayZeka switch
        {
            null => YapayZekaFabrikasi.YedekliOlustur(),
            YedekliYapayZekaServisi yedekli => yedekli,
            _ => new YedekliYapayZekaServisi(yapayZeka, yedek: null),
        };
        _muayeneler = new MuayeneServisi(contextFabrikasi);
        _hayvanlar = new HayvanServisi(contextFabrikasi);
        _ozet = new OzetServisi(contextFabrikasi);
        _hatirlatmalar = new AsiHatirlatmaServisi(contextFabrikasi);
        _gunOzetiOnbellegi = gunOzetiOnbellegi ?? new GunOzetiOnbellegi();
        _arama = new AramaServisi(contextFabrikasi);
    }

    public string SaglayiciAdi => _yapayZeka.SaglayiciAdi;

    /// <summary>Uygulama açılırken arka planda çağrılır; yerel modeli belleğe yükler (hata fırlatmaz).</summary>
    public Task HazirlaAsync(CancellationToken iptal = default) => _yapayZeka.HazirlaAsync(iptal);

    /// <summary>
    /// Hekimin en kötü durumda bekleyeceği süre: yerel yapay zeka 20 sn + (yedek açıksa) Gemini 15 sn.
    /// Sonra anlaşılır bir mesaj çıkar.
    /// </summary>
    public TimeSpan EnFazlaBekleme => _yapayZeka.EnFazlaBekleme;

    /// <summary>
    /// Muayene ekranındaki "Yapay zeka ile düzenle" butonu: tıbbi kayıt + sahip mesajı + uyarılar.
    /// Önce yerel yapay zeka (20 sn), olmazsa Gemini yedeği (15 sn); ikisi de olmazsa IslemHatasiException ile
    /// Türkçe mesaj döner; hekimin notu kaybolmaz, ekran donmaz. Taslağın Kaynak alanı cevabı kimin verdiğini söyler.
    /// <paramref name="enFazlaBekleme"/> verilirse toplam bekleme bununla da sınırlanır.
    /// </summary>
    public async Task<MuayeneTaslagi> MuayeneTaslagiHazirlaAsync(int muayeneId, CancellationToken iptal = default,
                                                                 TimeSpan? enFazlaBekleme = null)
    {
        var muayene = _muayeneler.DetayGetir(muayeneId);
        var gecmis = _muayeneler.OncekiZiyaretler(muayene.HayvanId, muayene.Id).Take(EnFazlaGecmisZiyaret).ToList();

        var sure = enFazlaBekleme ?? EnFazlaBekleme + TimeSpan.FromSeconds(5); // Yedekli servis kendi sınırlarını uygular
        using var zamanlayici = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        zamanlayici.CancelAfter(sure);
        try
        {
            return await _yapayZeka.NotuDuzenleAsync(muayene, gecmis, zamanlayici.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException hata) when (!iptal.IsCancellationRequested)
        {
            throw new IslemHatasiException(
                $"Yapay zeka {sure.TotalSeconds:0} saniye içinde cevap vermedi. Notunuz kayıtlı; " +
                "birazdan \"Yeniden yaz\" ile tekrar deneyebilir ya da kaydı kendiniz yazabilirsiniz.", hata);
        }
        catch (IslemHatasiException hata)
        {
            // Yerel yapay zeka (ve varsa Gemini yedeği) cevap veremedi: neden + hekimin notunun güvende olduğu söylenir.
            throw new IslemHatasiException(
                $"{hata.Message} Notunuz kayıtlı; birazdan \"Yeniden yaz\" ile tekrar deneyebilir ya da kaydı kendiniz yazabilirsiniz.", hata);
        }
    }

    /// <summary>
    /// Yapay zeka olmadan, sadece kurallarla bulunan uyarılar (alerji çakışması, tekrarlayan şikayet).
    /// İnternet yokken veya model kapalıyken de muayene ekranında gösterilebilir.
    /// </summary>
    public List<KlinikUyari> KuralUyarilari(int muayeneId)
    {
        var muayene = _muayeneler.DetayGetir(muayeneId);
        return KlinikUyarilar.Hepsi(muayene, _muayeneler.OncekiZiyaretler(muayene.HayvanId, muayene.Id));
    }

    /// <summary>Hasta kartındaki "Hasta özeti" paneli. Metin ve kaynağı ("Yerel yapay zeka" / "Gemini (yedek)") döner.</summary>
    public async Task<(string Metin, string Kaynak)> HastaOzetiAsync(int hayvanId, CancellationToken iptal = default)
    {
        var hasta = _hayvanlar.HastaKartiGetir(hayvanId);
        return await _yapayZeka.KaynakliAsync((yz, t) => yz.HastaOzetiAsync(hasta, t), iptal).ConfigureAwait(false);
    }

    /// <summary>
    /// Ana ekrandaki "Günün özeti" paneli. Yapay zeka günde bir kez çağrılır: bugünün özeti hazırsa saklanmış olan döner.
    /// <paramref name="yenidenHazirla"/> true ise (paneldeki "yenile" düğmesi) yapay zeka yeniden çağrılır.
    /// Yapay zeka çalışmazsa sayılardan hazır bir özet döner (saklanmaz; sonraki denemede yapay zeka tekrar denenir).
    /// </summary>
    public async Task<GunOzetiSonucu> GunOzetiAsync(bool yenidenHazirla = false, CancellationToken iptal = default)
    {
        if (!yenidenHazirla && _gunOzetiOnbellegi.Oku(DateTime.Today) is { } hazir)
            return hazir;

        var pano = _ozet.PanoyuGetir();
        try
        {
            var (metin, kaynak) = await _yapayZeka.KaynakliAsync((yz, t) => yz.GunOzetiAsync(pano, t), iptal).ConfigureAwait(false);
            var sonuc = new GunOzetiSonucu { Metin = metin, YapayZekaIle = true, HazirlanmaZamani = DateTime.Now, Kaynak = kaynak };
            _gunOzetiOnbellegi.Yaz(sonuc);
            return sonuc;
        }
        catch (IslemHatasiException hata)
        {
            return new GunOzetiSonucu
            {
                Metin = GunOzetiSablonu.Olustur(pano),
                YapayZekaIle = false,
                HazirlanmaZamani = DateTime.Now,
                SablonNedeni = hata.Message,
            };
        }
    }

    /// <summary>
    /// Aşısı yaklaşan veya geciken hayvanların sahiplerine, sahip başına tek bir kişisel hatırlatma mesajı hazırlar.
    /// Hiçbir şey göndermez veya kaydetmez; kullanıcı metni onaylayınca AsiHatirlatmaServisi.Onayla çağrılır.
    /// Yapay zeka çalışmazsa mesaj hazır şablonla oluşturulur; bir kez hata alınınca kalan sahipler için
    /// beklemeden doğrudan şablona geçilir.
    /// </summary>
    /// <param name="ilerleme">Ekranda "3 / 5 hazırlandı" göstermek için (isteğe bağlı).</param>
    public async Task<List<HatirlatmaTaslagi>> AsiHatirlatmalariHazirlaAsync(
        int gunIcinde = AsiHatirlatmaServisi.VarsayilanGun,
        IProgress<(int Tamamlanan, int Toplam)>? ilerleme = null,
        CancellationToken iptal = default)
    {
        var bugun = DateTime.Today;
        var adaylar = _hatirlatmalar.SahipBazindaAdaylar(gunIcinde, bugun);
        var taslaklar = new List<HatirlatmaTaslagi>();
        string? yapayZekaHatasi = null;

        foreach (var kayitlar in adaylar.Values)
        {
            iptal.ThrowIfCancellationRequested();

            string? metin = null;
            string? kaynak = null;
            if (yapayZekaHatasi is null)
            {
                try
                {
                    (metin, kaynak) = await _yapayZeka.KaynakliAsync((yz, t) => yz.AsiHatirlatmasiAsync(kayitlar, bugun, t), iptal)
                        .ConfigureAwait(false);
                }
                catch (IslemHatasiException hata)
                {
                    yapayZekaHatasi = hata.Message;
                }
            }

            taslaklar.Add(TaslakOlustur(kayitlar, bugun, metin, kaynak, yapayZekaHatasi));
            ilerleme?.Report((taslaklar.Count, adaylar.Count));
        }
        return taslaklar;
    }

    /// <summary>
    /// Aşılar ekranındaki "Hatırlatma hazırla": seçilen aşının sahibine tek mesaj yazar. Mesaj, sahibin bütün
    /// hayvanlarının geciken ve yaklaşan aşılarını kapsar. Hiçbir şey kaydetmez; onaylanınca AsiHatirlatmaServisi.Onayla çağrılır.
    /// Yapay zeka cevap vermezse hazır şablon döner. <paramref name="iptal"/> edilirse (başka satır seçildi) şablona geçilmez.
    /// </summary>
    public async Task<HatirlatmaTaslagi> HatirlatmaHazirlaAsync(int asiKaydiId, CancellationToken iptal = default)
    {
        var bugun = DateTime.Today;
        var kayitlar = _hatirlatmalar.SecileninAdaylari(asiKaydiId, bugun);
        var onceki = _hatirlatmalar.BuDonemdekiSonHatirlatma(kayitlar);

        string? metin = null, kaynak = null, hataMesaji = null;
        try
        {
            (metin, kaynak) = await _yapayZeka.KaynakliAsync((yz, t) => yz.AsiHatirlatmasiAsync(kayitlar, bugun, t), iptal)
                .ConfigureAwait(false);
        }
        catch (IslemHatasiException hata)
        {
            hataMesaji = hata.Message;
        }
        iptal.ThrowIfCancellationRequested();
        return TaslakOlustur(kayitlar, bugun, metin, kaynak, hataMesaji, asiKaydiId, onceki);
    }

    /// <summary>
    /// Doğal dille hasta arama: "geçen ay kusma şikayetiyle gelen kediler". Adlar ve numaralar bu bilgisayarda ayrılır,
    /// yapay zeka kalan cümleyi ölçütlere çevirir, ölçütler doğrulanır ve sorguyu AramaServisi yapar. Hiçbir şey kaydedilmez.
    /// Etiket kaldırılınca bu metot değil, doğrudan AramaServisi.Ara çağrılır. <paramref name="iptal"/> yeni arama başlayınca edilir.
    /// </summary>
    /// <param name="bugun">Testler "bugün"ü sabitleyebilsin diye; verilmezse gerçek bugün.</param>
    public async Task<AkilliAramaSonucu> AkilliAraAsync(string cumle, CancellationToken iptal = default, DateTime? bugun = null)
    {
        var gun = (bugun ?? DateTime.Today).Date;
        var (sahipler, hastalar) = _arama.KayitliAdlar();
        var ayiklanan = AramaCumlesi.Ayikla(cumle, sahipler, hastalar);
        iptal.ThrowIfCancellationRequested();

        var oneri = new AramaOnerisi();
        string? kaynak = null;
        if (ayiklanan.SorulacakVar) // "Zeynep Arslan'ın hayvanları": sorulacak bir şey kalmadı, beklemeye gerek yok
        {
            try
            {
                (oneri, kaynak) = await _yapayZeka.AramaSuzgeciKaynakliAsync(ayiklanan, iptal).ConfigureAwait(false);
            }
            catch (IslemHatasiException hata)
            {
                iptal.ThrowIfCancellationRequested();
                return KelimelerleAra(ayiklanan, hata.Message);
            }
        }
        iptal.ThrowIfCancellationRequested();

        var (suzgec, anlasilmayanlar) = AramaDogrulayici.Dogrula(oneri, ayiklanan, gun, _arama.KayitlardaGeciyor);
        var satirlar = _arama.Ara(suzgec, gun);
        iptal.ThrowIfCancellationRequested();
        return new AkilliAramaSonucu
        {
            Durum = suzgec.Bos ? AramaDurumu.Anlasilmadi : AramaDurumu.Anlasildi,
            Suzgec = suzgec,
            Satirlar = satirlar,
            Anlasilmayanlar = anlasilmayanlar,
            Kaynak = kaynak,
        };
    }

    /// <summary>Yapay zeka cevap vermedi: cümlenin anlamlı kelimeleriyle normal arama. Tarih, aşı ve ödeme burada aranamaz.</summary>
    private AkilliAramaSonucu KelimelerleAra(AramaCumlesi cumle, string neden)
    {
        var atlanan = new List<string>();
        bool Aranabilir(string k) => !AramaSozlugu.OdemeKonusuVar([k]) && !AramaSozlugu.AsiIpucuVar([k]) && !AramaSozlugu.AsiKonusuVar([k]);
        if (TarihIfadesiKurali.CumledenBul(string.Join(" ", cumle.Kelimeler)) is not null)
            atlanan.Add("tarih");
        if (AramaSozlugu.OdemeKonusuVar(cumle.Kelimeler))
            atlanan.Add("ödeme durumu");
        if (AramaSozlugu.AsiKonusuVar(cumle.Kelimeler))
            atlanan.Add("aşı durumu");

        var kelimeler = AramaSozlugu.KarsilanmayanOlumsuzlukVar(cumle.Kelimeler)
            ? [] // "Kusmayan" kelimesini aramak kusanları getirirdi
            : cumle.Kelimeler.Where(k => !AramaSozlugu.IcerikDegil(k) && Aranabilir(k)).Distinct().ToList();
        bool aranacakVar = kelimeler.Count > 0 || !cumle.Kisiler.Bos;
        return new AkilliAramaSonucu
        {
            Durum = aranacakVar ? AramaDurumu.KelimeAramasi : AramaDurumu.Anlasilmadi,
            Suzgec = cumle.Kisiler,
            Kelimeler = kelimeler,
            Satirlar = aranacakVar ? _arama.KelimeAra(kelimeler, cumle.Kisiler) : [],
            Anlasilmayanlar = atlanan,
            Aciklama = aranacakVar
                ? $"Yapay zeka cevap vermedi, normal kelime araması yapıldı. {neden}"
                : $"Yapay zeka cevap vermedi; cümlede normal aramayla bulunabilecek bir kelime yok. {neden}",
        };
    }

    /// <summary>Yapay zekanın metninden (yoksa hazır şablondan) ekranda gösterilecek taslağı kurar.</summary>
    private static HatirlatmaTaslagi TaslakOlustur(List<AsiKaydi> kayitlar, DateTime bugun, string? metin, string? kaynak,
                                                   string? hataMesaji, int? secilenAsiKaydiId = null, DateTime? oncekiHazirlanma = null)
    {
        var sahip = kayitlar[0].Hayvan.Sahip;
        return new HatirlatmaTaslagi
        {
            SecilenAsiKaydiId = secilenAsiKaydiId,
            SahipId = sahip.Id,
            SahipAdi = sahip.AdSoyad,
            Telefon = sahip.Telefon,
            Eposta = sahip.Eposta,
            AsiKayitlari = kayitlar,
            Kapsam = kayitlar
                .GroupBy(k => k.HayvanId)
                .Select(g => $"{g.First().Hayvan.Ad}: {string.Join(", ", g.Select(k => $"{k.Asi.Ad} ({KalanGunMetni(k, bugun)})"))}")
                .ToList(),
            OncekiHazirlanmaTarihi = oncekiHazirlanma,
            GecikmisVar = kayitlar.Any(k => AsiDurumKurali.Hesapla(k, bugun) == AsiDurumu.Gecikti),
            Metin = metin ?? HatirlatmaSablonu.Olustur(kayitlar, bugun),
            YapayZekaIleHazirlandi = metin is not null,
            Kaynak = kaynak,
            SablonNedeni = metin is null ? hataMesaji : null,
        };
    }

    private static string KalanGunMetni(AsiKaydi kayit, DateTime bugun) => AsiDurumKurali.KalanGun(kayit, bugun) switch
    {
        null => "tarih yok",
        < 0 and var g => $"{-g} gün gecikti",
        0 => "bugün",
        var g => $"{g} gün kaldı",
    };
}
