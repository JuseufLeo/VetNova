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

    public OllamaServisi(string adres, string model, TimeSpan zamanAsimi)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new IslemHatasiException("Ollama modeli seçilmemiş. appsettings.Local.json içindeki \"OllamaModeli\" alanını doldurun.");

        _model = model.Trim();
        _adres = string.IsNullOrWhiteSpace(adres) ? "http://localhost:11434" : adres.Trim();
        _http = new HttpClient { BaseAddress = new Uri(_adres), Timeout = zamanAsimi };
    }

    public override string SaglayiciAdi => $"Ollama ({_model})";

    protected override string UlasilamadiMesaji =>
        $"Ollama'ya ulaşılamadı ({_adres}). Ollama uygulamasının açık olduğundan emin olun.";

    // Yeni modeller cevap vermeden önce uzun bir "düşünme" metni üretebilir; bu iş için gereksiz ve çok yavaş.
    // Düşünmeyi desteklemeyen bir model "think" ayarını reddederse bir daha göndermeyiz.
    private bool _dusunmeAyariDesteklenir = true;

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

    private async Task<HttpResponseMessage> GonderAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
    {
        var istek = new
        {
            model = _model,
            stream = false,
            think = _dusunmeAyariDesteklenir ? false : (bool?)null,
            format = jsonIste ? "json" : null,
            // num_ctx: komut + geçmiş ziyaretler + cevap rahat sığsın diye 8 bin token'lık bağlam.
            options = new { temperature = 0.3, num_ctx = 8192 },
            messages = new[]
            {
                new { role = "system", content = sistemMesaji },
                new { role = "user", content = kullaniciMesaji },
            },
        };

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
