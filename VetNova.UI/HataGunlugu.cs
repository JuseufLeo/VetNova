namespace VetNova.UI;

/// <summary>
/// Kullanıcıya gösterilen her hatanın teknik ayrıntısını (iç hatalar dahil) bir metin dosyasına yazar.
/// Kullanıcı sade Türkçe mesajı görür; sorun çıkarsa sebebi bu dosyadan bulunur.
/// Dosya: %LOCALAPPDATA%\VetNova\hata-gunlugu.txt
/// </summary>
internal static class HataGunlugu
{
    public static string DosyaYolu { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VetNova", "hata-gunlugu.txt");

    public static void Yaz(Exception hata)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DosyaYolu)!);
            File.AppendAllText(DosyaYolu,
                $"===== {DateTime.Now:dd.MM.yyyy HH:mm:ss} =====\n" +
                $"Çalışma klasörü: {Environment.CurrentDirectory}\n" +
                $"Program klasörü: {AppContext.BaseDirectory}\n" +
                $"{hata}\n\n");
        }
        catch
        {
            // Günlük yazılamazsa (ör. disk dolu) uygulama yine de çalışmaya devam etmeli.
        }
    }
}
