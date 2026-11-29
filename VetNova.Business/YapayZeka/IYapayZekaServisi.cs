using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yapay zeka sağlayıcılarının (Ollama, Gemini...) ortak sözleşmesi. Arayüz yalnızca bu interface'i tanır;
/// hangi sağlayıcının kullanılacağı ayar dosyasında tek satırla değişir.
/// Hiçbir metot kayıt yapmaz: sonuçlar taslaktır, hekim onaylayınca MuayeneServisi ile kaydedilir.
/// </summary>
public interface IYapayZekaServisi
{
    /// <summary>Ekranda gösterilecek ad (ör. "Ollama (model-adı)").</summary>
    string SaglayiciAdi { get; }

    /// <summary>
    /// Uygulama açılırken arka planda çağrılır: yerel modeli belleğe önceden yükler ("ısıtma"),
    /// böylece hekimin ilk isteği beklemez. Bulut sağlayıcılarda bir şey yapmaz. Hata fırlatmaz.
    /// </summary>
    Task HazirlaAsync(CancellationToken iptal = default);

    /// <summary>
    /// Hekimin kısa notunu (1) düzenli tıbbi kayda ve (2) sahibe gidecek sade mesaja çevirir.
    /// Hastanın geçmiş muayenelerini de okur; tekrarlayan şikayet ve alerji çakışmasını uyarı olarak verir.
    /// </summary>
    Task<MuayeneTaslagi> NotuDuzenleAsync(Muayene muayene, IReadOnlyList<Muayene> gecmisMuayeneler, CancellationToken iptal = default);

    /// <summary>Hasta kartının üstünde gösterilecek kısa özet.</summary>
    Task<string> HastaOzetiAsync(Hayvan hastaKarti, CancellationToken iptal = default);

    /// <summary>Ana ekrandaki "Günün özeti" paneli.</summary>
    Task<string> GunOzetiAsync(PanoOzeti pano, CancellationToken iptal = default);
}
