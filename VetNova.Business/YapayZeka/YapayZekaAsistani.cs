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

    /// <param name="yapayZeka">Verilmezse ayar dosyasındaki sağlayıcı kullanılır.</param>
    public YapayZekaAsistani(IYapayZekaServisi? yapayZeka = null, Func<VetNovaDbContext>? contextFabrikasi = null)
    {
        _yapayZeka = yapayZeka ?? YapayZekaFabrikasi.Olustur();
        _muayeneler = new MuayeneServisi(contextFabrikasi);
        _hayvanlar = new HayvanServisi(contextFabrikasi);
        _ozet = new OzetServisi(contextFabrikasi);
    }

    public string SaglayiciAdi => _yapayZeka.SaglayiciAdi;

    /// <summary>Uygulama açılırken arka planda çağrılır; yerel modeli belleğe yükler (hata fırlatmaz).</summary>
    public Task HazirlaAsync(CancellationToken iptal = default) => _yapayZeka.HazirlaAsync(iptal);

    /// <summary>Muayene ekranındaki "Yapay zeka ile düzenle" butonu: tıbbi kayıt + sahip mesajı + uyarılar.</summary>
    public Task<MuayeneTaslagi> MuayeneTaslagiHazirlaAsync(int muayeneId, CancellationToken iptal = default)
    {
        var muayene = _muayeneler.DetayGetir(muayeneId);
        var gecmis = _muayeneler.OncekiZiyaretler(muayene.HayvanId, muayene.Id).Take(EnFazlaGecmisZiyaret).ToList();
        return _yapayZeka.NotuDuzenleAsync(muayene, gecmis, iptal);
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

    /// <summary>Ana ekrandaki "Günün özeti" paneli.</summary>
    public Task<string> GunOzetiAsync(CancellationToken iptal = default)
        => _yapayZeka.GunOzetiAsync(_ozet.PanoyuGetir(), iptal);
}
