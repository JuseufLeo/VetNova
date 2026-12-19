using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VetNova.Business;

/// <summary>
/// Bilgisayarda çalışan Ollama ile yapay zeka. İnternet gerekmez; veriler bilgisayardan dışarı çıkmaz.
/// Ollama'nın yerel HTTP adresine (varsayılan http://localhost:11434) istek gönderir.
/// </summary>
public class OllamaServisi : YapayZekaServisiTemeli
{
    private static readonly JsonSerializerOptions JsonAyari = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly HttpClient _http;
    private readonly string _model;
    private readonly string _adres;

    /// <param name="baglanti">Testler giden isteği görmek için sahte bağlantı verir; verilmezse gerçek HTTP kullanılır.</param>
    public OllamaServisi(string adres, string model, TimeSpan zamanAsimi, HttpMessageHandler? baglanti = null)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new IslemHatasiException("Ollama modeli seçilmemiş. appsettings.Local.json içindeki \"OllamaModeli\" alanını doldurun.");

        _model = model.Trim();
        _adres = string.IsNullOrWhiteSpace(adres) ? "http://localhost:11434" : adres.Trim();
        _http = new HttpClient(baglanti ?? new HttpClientHandler()) { BaseAddress = new Uri(_adres), Timeout = zamanAsimi };
    }

    public override string SaglayiciAdi => $"Ollama ({_model})";

    public override string KaynakEtiketi => "Yerel yapay zeka";

    /// <summary>Ayarlarda başka bir bilgisayarın adresi yazıyorsa yerel sayılmaz.</summary>
    public override bool BuBilgisayarda => _http.BaseAddress!.IsLoopback;

    protected override string UlasilamadiMesaji =>
        $"Ollama'ya ulaşılamadı ({_adres}). Ollama uygulamasının açık olduğundan emin olun.";

    // Ollama bir modeli varsayılan olarak 5 dakika kullanılmazsa bellekten atar. Yeniden yüklemek disk ısınmışken
    // ~12 sn, bilgisayar yeni açıldığında ~80 sn sürer. Sunum boyunca bellekte kalsın diye 3 saat tutulur.
    private const string BellekteTutma = "3h";

    // Yeni modeller cevap vermeden önce uzun bir "düşünme" metni üretebilir; bu iş için gereksiz ve çok yavaş.
    // Düşünmeyi desteklemeyen bir model "think" ayarını reddederse bir daha göndermeyiz.
    private bool _dusunmeAyariDesteklenir = true;

    /// <summary>
    /// Modeli belleğe yükler ve muayene talimat metnini bir kez okutur. Model bu uzun metni önbelleğe aldığı için
    /// hekimin ilk "notu düzenle" isteği de hızlı cevaplanır. Uygulama açılırken arka planda çağrılır.
    /// Ollama kapalıysa sessizce geçer; asıl istekte zaten anlaşılır bir hata mesajı verilir.
    /// </summary>
    public override async Task HazirlaAsync(CancellationToken iptal = default)
    {
        try
        {
            var istek = IstekOlustur(IstemSablonlari.NotSistemMesaji, "Hazırlık.", jsonIste: true, enFazlaToken: 1);
            using var cevap = await _http.PostAsJsonAsync("/api/chat", istek, JsonAyari, iptal).ConfigureAwait(false);
            if (_dusunmeAyariDesteklenir && cevap.StatusCode == HttpStatusCode.BadRequest
                && (await cevap.Content.ReadAsStringAsync(iptal).ConfigureAwait(false)).Contains("think", StringComparison.OrdinalIgnoreCase))
            {
                _dusunmeAyariDesteklenir = false;
                using var ikinci = await _http.PostAsJsonAsync("/api/chat",
                    IstekOlustur(IstemSablonlari.NotSistemMesaji, "Hazırlık.", jsonIste: true, enFazlaToken: 1), JsonAyari, iptal).ConfigureAwait(false);
            }
        }
        catch (Exception hata) when (hata is HttpRequestException or TaskCanceledException && !iptal.IsCancellationRequested)
        {
            // Isıtma isteğe bağlı bir hızlandırmadır; başarısız olması uygulamayı durdurmamalı.
        }
    }

    protected override async Task<string> TamamlaAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
    {
        using var cevap = await GonderAsync(sistemMesaji, kullaniciMesaji, jsonIste, iptal).ConfigureAwait(false);

        if (cevap.StatusCode == HttpStatusCode.NotFound)
            throw new IslemHatasiException(
                $"Ollama'da \"{_model}\" modeli bulunamadı. Komut satırında \"ollama pull {_model}\" ile indirin.");
        if (!cevap.IsSuccessStatusCode)
            throw new IslemHatasiException(
                $"Ollama hata döndürdü ({(int)cevap.StatusCode}): {await cevap.Content.ReadAsStringAsync(iptal).ConfigureAwait(false)}");

        using var belge = JsonDocument.Parse(await cevap.Content.ReadAsStringAsync(iptal).ConfigureAwait(false));
        return belge.RootElement.GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
    }

    /// <summary>
    /// Ollama isteğini oluşturur. Isıtma ve asıl istek aynı ayarları kullanmalıdır;
    /// özellikle num_ctx farklı olursa Ollama modeli yeniden yükler ve ısıtmanın faydası kalmaz.
    /// </summary>
    private object IstekOlustur(string sistemMesaji, string kullaniciMesaji, bool jsonIste, int? enFazlaToken = null) => new
    {
        model = _model,
        stream = false,
        keep_alive = BellekteTutma,
        think = _dusunmeAyariDesteklenir ? false : (bool?)null,
        format = jsonIste ? "json" : null,
        // num_ctx: komut + geçmiş ziyaretler + cevap rahat sığsın diye 8 bin token'lık bağlam.
        // num_predict: ısıtmada tek token üretip durması için (asıl istekte sınır yok).
        options = new { temperature = 0.3, num_ctx = 8192, num_predict = enFazlaToken },
        messages = new[]
        {
            new { role = "system", content = sistemMesaji },
            new { role = "user", content = kullaniciMesaji },
        },
    };

    private async Task<HttpResponseMessage> GonderAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
    {
        var istek = IstekOlustur(sistemMesaji, kullaniciMesaji, jsonIste);
        var cevap = await _http.PostAsJsonAsync("/api/chat", istek, JsonAyari, iptal).ConfigureAwait(false);

        if (_dusunmeAyariDesteklenir && cevap.StatusCode == HttpStatusCode.BadRequest)
        {
            var govde = await cevap.Content.ReadAsStringAsync(iptal).ConfigureAwait(false);
            if (govde.Contains("think", StringComparison.OrdinalIgnoreCase))
            {
                cevap.Dispose();
                _dusunmeAyariDesteklenir = false;
                return await GonderAsync(sistemMesaji, kullaniciMesaji, jsonIste, iptal).ConfigureAwait(false);
            }
            // Başka bir 400 hatası: gövde okundu, çağıran tarafın tekrar okuyabilmesi için yeniden sarılır.
            cevap.Content = new StringContent(govde);
        }
        return cevap;
    }
}
