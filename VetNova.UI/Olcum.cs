using System.Diagnostics;
using System.Globalization;

namespace VetNova.UI;

/// <summary>
/// Performans ölçümü. Programın klasöründe "olcum.ac" dosyası varsa açılır; yoksa hiçbir şey yapmaz.
/// Ölçüm modunda açılışın aşamaları (program başlangıcı, veritabanı, pencere, ana ekran) ve ekran geçişleri
/// milisaniye olarak kaydedilir, sonuç "olcum-sonuclari.txt" dosyasına eklenir ve program kendini kapatır.
/// </summary>
/// <remarks>
/// Neden uygulamanın içinde: dışarıdan kronometreyle ölçmek tekrarlanabilir değildir. Kronometre (Stopwatch)
/// programın kendisinde çalışınca her koşu aynı noktalardan ölçülür.
/// "olcum.ac" dosyasının içine yazılan metin koşunun etiketi olur (ör. "once-soguk-1").
/// </remarks>
internal static class Olcum
{
    private static readonly string Klasor = AppContext.BaseDirectory;
    private static readonly string AcmaDosyasi = Path.Combine(Klasor, "olcum.ac");
    private static readonly string SonucDosyasi = Path.Combine(Klasor, "olcum-sonuclari.txt");

    private static readonly Stopwatch Saat = Stopwatch.StartNew();
    private static readonly List<(string Ad, double Ms)> Kayitlar = new();

    /// <summary>İşletim sisteminin programı başlatması ile Main'in çalışması arasında geçen süre (.NET'in yüklenmesi).</summary>
    private static readonly double MainOncesiMs = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;

    public static bool Etkin { get; } = File.Exists(AcmaDosyasi);

    /// <summary>"olcum.ac" dosyasındaki koşu etiketi ("test-" ile başlıyorsa ölçüm yerine bir deneme senaryosu çalışır).</summary>
    public static string Etiket => Etkin ? File.ReadAllText(AcmaDosyasi).Trim() : string.Empty;

    /// <summary>Program başladığından beri geçen süre (ms).</summary>
    public static double Simdi => MainOncesiMs + Saat.Elapsed.TotalMilliseconds;

    /// <summary>Main'in en başında çağrılır; saati başlatır ve "Main'e kadar" süresini kaydeder.</summary>
    public static void Baslat()
    {
        if (Etkin)
            Kaydet("main", MainOncesiMs);
    }

    public static void Kaydet(string ad, double ms)
    {
        if (!Etkin)
            return;
        lock (Kayitlar)
            Kayitlar.Add((ad, ms));
    }

    /// <summary>Şu anki zamanı (program başlangıcından beri) verilen adla kaydeder.</summary>
    public static void Isaretle(string ad) => Kaydet(ad, Simdi);

    // ---------------- Arayüz donma izleyicisi ----------------

    private static double _enUzunDonma;

    /// <summary>
    /// Arka planda çalışan bir iş parçacığı arayüze 10 ms'de bir "boş" bir iş gönderir ve arayüzün onu kaç ms'de
    /// yaptığını ölçer. Arayüz meşgulse (ekran donmuşsa) bu süre uzar; en uzunu tutulur.
    /// </summary>
    public static void DonmaIzleyicisiniBaslat(Control arayuz)
    {
        if (!Etkin)
            return;
        var thread = new Thread(() =>
        {
            var saat = new Stopwatch();
            while (!arayuz.IsDisposed)
            {
                try
                {
                    saat.Restart();
                    arayuz.Invoke(() => { });
                    var ms = saat.Elapsed.TotalMilliseconds;
                    if (ms > _enUzunDonma)
                        _enUzunDonma = ms;
                }
                catch (Exception)
                {
                    return; // Pencere kapandı
                }
                Thread.Sleep(10);
            }
        }) { IsBackground = true, Name = "Olcum.DonmaIzleyici" };
        thread.Start();
    }

    public static void DonmayiSifirla() => _enUzunDonma = 0;

    public static double EnUzunDonma => _enUzunDonma;

    // ---------------- Sonuç ----------------

    /// <summary>Kayıtları tek satır olarak sonuç dosyasına ekler (ör. "once-soguk-1  Debug  main=210; db=1840; ...").</summary>
    public static void Yaz(string ekBilgi)
    {
        if (!Etkin)
            return;
        try
        {
            var etiket = Etiket;
#if DEBUG
            const string derleme = "Debug";
#else
            const string derleme = "Release";
#endif
            string degerler;
            lock (Kayitlar)
                degerler = string.Join("; ", Kayitlar.Select(k => $"{k.Ad}={k.Ms.ToString("F0", CultureInfo.InvariantCulture)}"));
            File.AppendAllText(SonucDosyasi,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{(etiket.Length == 0 ? "-" : etiket)}\t{derleme}\t{degerler}\t{ekBilgi}{Environment.NewLine}");
        }
        catch (Exception hata)
        {
            HataGunlugu.Yaz(hata);
        }
    }
}
