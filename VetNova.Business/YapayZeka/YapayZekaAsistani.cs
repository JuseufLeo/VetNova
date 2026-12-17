using VetNova.Data;

namespace VetNova.Business;

/// <summary>
/// Arayüzün yapay zeka için kullanacağı tek sınıf. Gerekli bilgileri servislerden toplar ve sağlayıcıya gönderir.
/// Hiçbir şeyi kendisi kaydetmez: hekim taslağı onaylayınca arayüz
/// MuayeneServisi.YapayZekaCiktisiniKaydet(..., hekimOnayladi: true) metodunu çağırır.
/// </summary>
public class YapayZekaAsistani
{
    private const int EnFazlaGecmisZiyaret = 5;

    private readonly IYapayZekaServisi _yapayZeka;
    private readonly MuayeneServisi _muayeneler;
    private readonly HayvanServisi _hayvanlar;
    private readonly OzetServisi _ozet;
    private readonly AsiHatirlatmaServisi _hatirlatmalar;
    private readonly GunOzetiOnbellegi _gunOzetiOnbellegi;

    /// <param name="yapayZeka">Verilmezse ayar dosyasındaki sağlayıcı kullanılır.</param>
    /// <param name="gunOzetiOnbellegi">Testler kendi geçici klasörünü verir; verilmezse %LOCALAPPDATA%\VetNova kullanılır.</param>
    public YapayZekaAsistani(IYapayZekaServisi? yapayZeka = null, Func<VetNovaDbContext>? contextFabrikasi = null,
                             GunOzetiOnbellegi? gunOzetiOnbellegi = null)
    {
        _yapayZeka = yapayZeka ?? YapayZekaFabrikasi.Olustur();
        _muayeneler = new MuayeneServisi(contextFabrikasi);
        _hayvanlar = new HayvanServisi(contextFabrikasi);
        _ozet = new OzetServisi(contextFabrikasi);
        _hatirlatmalar = new AsiHatirlatmaServisi(contextFabrikasi);
        _gunOzetiOnbellegi = gunOzetiOnbellegi ?? new GunOzetiOnbellegi();
    }

    public string SaglayiciAdi => _yapayZeka.SaglayiciAdi;

    /// <summary>Uygulama açılırken arka planda çağrılır; yerel modeli belleğe yükler (hata fırlatmaz).</summary>
    public Task HazirlaAsync(CancellationToken iptal = default) => _yapayZeka.HazirlaAsync(iptal);

    /// <summary>Muayene ekranında hekimin en fazla bu kadar beklemesi gerekir; sonra anlaşılır bir mesaj çıkar.</summary>
    public static readonly TimeSpan MuayeneBeklemeSuresi = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Muayene ekranındaki "Yapay zeka ile düzenle" butonu: tıbbi kayıt + sahip mesajı + uyarılar.
    /// Cevap <paramref name="enFazlaBekleme"/> (varsayılan 20 sn) içinde gelmezse istek iptal edilir ve
    /// IslemHatasiException ile Türkçe mesaj döner; hekimin notu kaybolmaz, ekran donmaz.
    /// </summary>
    public async Task<MuayeneTaslagi> MuayeneTaslagiHazirlaAsync(int muayeneId, CancellationToken iptal = default,
                                                                 TimeSpan? enFazlaBekleme = null)
    {
        var muayene = _muayeneler.DetayGetir(muayeneId);
        var gecmis = _muayeneler.OncekiZiyaretler(muayene.HayvanId, muayene.Id).Take(EnFazlaGecmisZiyaret).ToList();

        var sure = enFazlaBekleme ?? MuayeneBeklemeSuresi;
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

    /// <summary>Hasta kartındaki "Hasta özeti" paneli.</summary>
    public Task<string> HastaOzetiAsync(int hayvanId, CancellationToken iptal = default)
        => _yapayZeka.HastaOzetiAsync(_hayvanlar.HastaKartiGetir(hayvanId), iptal);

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
            var metin = await _yapayZeka.GunOzetiAsync(pano, iptal).ConfigureAwait(false);
            var sonuc = new GunOzetiSonucu { Metin = metin, YapayZekaIle = true, HazirlanmaZamani = DateTime.Now };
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
    /// Hiçbir şey göndermez veya kaydetmez; hekim mesajı gönderince AsiHatirlatmaServisi.GonderildiOlarakKaydet çağrılır.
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

        foreach (var (sahipId, kayitlar) in adaylar)
        {
            iptal.ThrowIfCancellationRequested();

            string? metin = null;
            if (yapayZekaHatasi is null)
            {
                try
                {
                    metin = await _yapayZeka.AsiHatirlatmasiAsync(kayitlar, bugun, iptal).ConfigureAwait(false);
                }
                catch (IslemHatasiException hata)
                {
                    yapayZekaHatasi = hata.Message;
                }
            }

            var sahip = kayitlar[0].Hayvan.Sahip;
            taslaklar.Add(new HatirlatmaTaslagi
            {
                SahipId = sahipId,
                SahipAdi = sahip.AdSoyad,
                Telefon = sahip.Telefon,
                Eposta = sahip.Eposta,
                AsiKayitlari = kayitlar,
                GecikmisVar = kayitlar.Any(k => AsiZamani.Gecikmis(k, bugun)),
                Metin = metin ?? HatirlatmaSablonu.Olustur(kayitlar, bugun),
                YapayZekaIleHazirlandi = metin is not null,
                SablonNedeni = metin is null ? yapayZekaHatasi : null,
            });
            ilerleme?.Report((taslaklar.Count, adaylar.Count));
        }
        return taslaklar;
    }
}
