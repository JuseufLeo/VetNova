using System.Runtime.InteropServices;

namespace VetNova.UI;

/// <summary>
/// Pencerenin başlık çubuğunu tasarımdaki koyu laciverte boyar. DevExpress temasında başlık rengini
/// pencere bazında değiştiren bir ayar olmadığı için Windows 11'in kendi başlık rengi özelliği (DWM) kullanılır.
/// Windows 10'da bu özellik yoktur; o durumda başlık sistem renginde kalır, uygulama etkilenmez.
/// </summary>
internal static class PencereBasligi
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20; // Küçült/büyüt/kapat simgeleri açık renk olsun
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_TEXT_COLOR = 36;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr pencere, int ozellik, ref int deger, int boyut);

    public static void Boya(IntPtr pencere, Color zemin, Color yazi)
    {
        try
        {
            int evet = 1;
            DwmSetWindowAttribute(pencere, DWMWA_USE_IMMERSIVE_DARK_MODE, ref evet, sizeof(int));
            int zeminRengi = ColorTranslator.ToWin32(zemin);
            int yaziRengi = ColorTranslator.ToWin32(yazi);
            DwmSetWindowAttribute(pencere, DWMWA_CAPTION_COLOR, ref zeminRengi, sizeof(int));
            DwmSetWindowAttribute(pencere, DWMWA_BORDER_COLOR, ref zeminRengi, sizeof(int));
            DwmSetWindowAttribute(pencere, DWMWA_TEXT_COLOR, ref yaziRengi, sizeof(int));
        }
        catch (Exception)
        {
            // Eski Windows sürümlerinde dwmapi bu özellikleri desteklemeyebilir; görünüm sistemde kalır.
        }
    }
}
