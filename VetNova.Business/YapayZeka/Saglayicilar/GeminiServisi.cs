using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VetNova.Business;

/// <summary>
/// Google Gemini API ile yapay zeka (internet ve API anahtarı gerekir).
/// Anahtar appsettings.Local.json içinde durur ve GitHub'a yüklenmez.
/// Ücretsiz katmanda Google gönderilen içeriği ürünlerini geliştirmek için kullanabildiğinden,
/// istemlerde sahibin kişisel bilgileri yer almaz (bkz. IstemSablonlari).
/// </summary>
public class GeminiServisi : YapayZekaServisiTemeli
{
    private static readonly JsonSerializerOptions JsonAyari = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly HttpClient _http;
    private readonly string _model;
    private readonly string? _dusunmeSeviyesi;

    /// <param name="baglanti">Testler internete çıkmadan cevap vermek için sahte bağlantı verir; verilmezse gerçek HTTP kullanılır.</param>
    /// <param name="dusunmeSeviyesi">
    /// Modelin cevaptan önce ne kadar "düşüneceği" (ör. "minimal", "low"). Az düşünme daha hızlı cevap demektir.
    /// Boşsa istekte gönderilmez, modelin kendi varsayılanı geçerli olur (her model her seviyeyi desteklemez).
    /// </param>
    /// <remarks>Gizlilik: anahtar yalnızca istek başlığına yazılır; hiçbir mesaja, günlüğe veya hata metnine eklenmez.</remarks>
    public GeminiServisi(string anahtar, string model, TimeSpan zamanAsimi, HttpMessageHandler? baglanti = null, string? dusunmeSeviyesi = null)
    {
        if (string.IsNullOrWhiteSpace(anahtar))
            throw new IslemHatasiException(
                "Gemini API anahtarı girilmemiş. Anahtarı Google AI Studio'dan alıp appsettings.Local.json içindeki \"GeminiAnahtari\" alanına yapıştırın.");
        if (string.IsNullOrWhiteSpace(model))
            throw new IslemHatasiException("Gemini modeli seçilmemiş. appsettings.Local.json içindeki \"GeminiModeli\" alanını doldurun.");

        _model = model.Trim();
        _dusunmeSeviyesi = string.IsNullOrWhiteSpace(dusunmeSeviyesi) ? null : dusunmeSeviyesi.Trim();
        _http = new HttpClient(baglanti ?? new HttpClientHandler()) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/"), Timeout = zamanAsimi };
        _http.DefaultRequestHeaders.Add("x-goog-api-key", anahtar.Trim());
    }

    public override string SaglayiciAdi => $"Gemini ({_model})";

    public override string KaynakEtiketi => "Gemini";

    protected override string UlasilamadiMesaji => "Gemini'ye ulaşılamadı. İnternet bağlantınızı kontrol edin.";

    protected override async Task<string> TamamlaAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
    {
        var istek = new
        {
            systemInstruction = new { parts = new[] { new { text = sistemMesaji } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = kullaniciMesaji } } } },
            generationConfig = new
            {
                temperature = 0.3,
                responseMimeType = jsonIste ? "application/json" : null,
                thinkingConfig = _dusunmeSeviyesi is null ? null : new { thinkingLevel = _dusunmeSeviyesi },
            },
        };

        // 503 (sunucu yoğun) genelde birkaç saniyede geçer: 2 saniye bekleyip bir kez daha denenir.
        var cevap = await _http.PostAsJsonAsync($"v1beta/models/{_model}:generateContent", istek, JsonAyari, iptal).ConfigureAwait(false);
        if (cevap.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            cevap.Dispose();
            await Task.Delay(TimeSpan.FromSeconds(2), iptal).ConfigureAwait(false);
            cevap = await _http.PostAsJsonAsync($"v1beta/models/{_model}:generateContent", istek, JsonAyari, iptal).ConfigureAwait(false);
        }

        using var kapatilacakCevap = cevap;
        var govde = await cevap.Content.ReadAsStringAsync(iptal).ConfigureAwait(false);

        if (!cevap.IsSuccessStatusCode)
            throw HataMesaji(cevap.StatusCode, govde);

        using var belge = JsonDocument.Parse(govde);
        var kok = belge.RootElement;

        if (!kok.TryGetProperty("candidates", out var adaylar) || adaylar.GetArrayLength() == 0)
        {
            if (kok.TryGetProperty("promptFeedback", out var geri) && geri.TryGetProperty("blockReason", out _))
                throw new IslemHatasiException("Gemini bu isteği güvenlik filtresi nedeniyle yanıtlamadı. Notu sadeleştirip tekrar deneyin.");
            return string.Empty;
        }

        var metin = new StringBuilder();
        if (adaylar[0].TryGetProperty("content", out var icerik) && icerik.TryGetProperty("parts", out var parcalar))
        {
            foreach (var parca in parcalar.EnumerateArray())
            {
                if (parca.TryGetProperty("text", out var yazi))
                    metin.Append(yazi.GetString());
            }
        }
        return metin.ToString();
    }

    private IslemHatasiException HataMesaji(HttpStatusCode kod, string govde) => kod switch
    {
        HttpStatusCode.BadRequest when govde.Contains("API key", StringComparison.OrdinalIgnoreCase)
            => new("Gemini API anahtarı geçersiz. appsettings.Local.json içindeki \"GeminiAnahtari\" değerini kontrol edin."),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            => new("Gemini API anahtarı geçersiz ya da bu modeli kullanma izni yok."),
        HttpStatusCode.NotFound
            => new($"Gemini'de \"{_model}\" modeli bulunamadı. appsettings.Local.json içindeki \"GeminiModeli\" adını kontrol edin."),
        HttpStatusCode.TooManyRequests
            => new("Gemini ücretsiz kullanım sınırı doldu. Biraz sonra tekrar deneyin ya da ayarlardan Ollama'ya geçin."),
        >= HttpStatusCode.InternalServerError
            => new("Gemini şu anda cevap veremiyor. Biraz sonra tekrar deneyin."),
        _ => new($"Gemini isteği reddetti ({(int)kod})."),
    };
}
