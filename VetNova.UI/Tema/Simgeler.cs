using System.Text;
using DevExpress.Utils.Svg;

namespace VetNova.UI;

/// <summary>
/// Uygulamanın SVG simgeleri. Tasarımdaki ince çizgili simgelere benzemesi için elle çizildi;
/// SVG vektörel olduğu için her ekran çözünürlüğünde net görünür.
/// </summary>
public static class Simgeler
{
    /// <summary>Uygulama logosu: mor kalp içinde beyaz stetoskop (pati değil; uygulama her hayvan türü için).</summary>
    public static SvgImage Logo => Olustur("""
        <path d="M12 21.5s-7.8-4.9-10.2-9.6C0.2 8.6 2 4.5 6 4.5c2.4 0 4.2 1.4 6 3.4 1.8-2 3.6-3.4 6-3.4 4 0 5.8 4.1 4.2 7.4-2.4 4.7-10.2 9.6-10.2 9.6z" fill="#5B4CF5"/>
        <path d="M8.5 8.5v3a3 3 0 0 0 6 0v-3" fill="none" stroke="#FFFFFF" stroke-width="1.6" stroke-linecap="round"/>
        <path d="M11.5 14.5v1.2a2.6 2.6 0 0 0 5.2 0v-1.4" fill="none" stroke="#FFFFFF" stroke-width="1.6" stroke-linecap="round"/>
        <circle cx="16.7" cy="13.2" r="1.3" fill="#FFFFFF"/>
        """);

    public static SvgImage AnaEkran => Cizgi("""<path d="M3.5 11 12 4l8.5 7"/><path d="M6 9.5V20h4.5v-5.5h3V20H18V9.5"/>""");

    public static SvgImage Hastalar => Olustur($"""
        <ellipse cx="12" cy="16" rx="4.6" ry="3.8" fill="{Beyaz}"/>
        <ellipse cx="6" cy="10.5" rx="1.9" ry="2.4" fill="{Beyaz}"/>
        <ellipse cx="18" cy="10.5" rx="1.9" ry="2.4" fill="{Beyaz}"/>
        <ellipse cx="9.3" cy="6.3" rx="1.8" ry="2.3" fill="{Beyaz}"/>
        <ellipse cx="14.7" cy="6.3" rx="1.8" ry="2.3" fill="{Beyaz}"/>
        """);

    public static SvgImage Takvim => Cizgi("""<rect x="4" y="5.5" width="16" height="14.5" rx="2"/><path d="M4 10h16"/><path d="M8.5 3.5v4"/><path d="M15.5 3.5v4"/>""");

    public static SvgImage Muayene => Cizgi("""<path d="M6 3.5v5.5a4 4 0 0 0 8 0V3.5"/><path d="M10 13v2.5a4.5 4.5 0 0 0 9 0V13"/><circle cx="19" cy="11" r="2"/>""");

    public static SvgImage Asilar => Cizgi("""<path d="M14 4l6 6"/><path d="M17 7 8.5 15.5H5.5v-3L14 4"/><path d="M5.5 15.5 3 18"/><path d="M10 9.5l1.5 1.5"/><path d="M12 7.5l1.5 1.5"/>""");

    public static SvgImage Faturalar => Cizgi("""<path d="M6 3.5h12V20.5l-3-2-3 2-3-2-3 2z"/><path d="M9 8.5h6"/><path d="M9 12.5h6"/>""");

    public static SvgImage Istatistikler => Cizgi("""<path d="M4 20h16"/><path d="M7.5 16.5v-5"/><path d="M12 16.5V7"/><path d="M16.5 16.5v-7.5"/>""");

    /// <summary>Dişli: "Klinik tanımları" ekranı.</summary>
    public static SvgImage Ayarlar => Cizgi("""<circle cx="12" cy="12" r="2.6"/><circle cx="12" cy="12" r="6.2"/><path d="M12 5.8V3.2"/><path d="M12 18.2v2.6"/><path d="M5.8 12H3.2"/><path d="M18.2 12h2.6"/><path d="M7.6 7.6 5.8 5.8"/><path d="M16.4 16.4l1.8 1.8"/><path d="M16.4 7.6l1.8-1.8"/><path d="M7.6 16.4 5.8 18.2"/>""");

    /// <summary>Sarı daire içinde baş harfler (ör. "DR"); hekim avatarı ve hasta kartlarındaki "DU", "ZA" kutuları için.</summary>
    public static Bitmap Avatar(string harfler, int boyut, Color? zemin = null)
    {
        var resim = new Bitmap(boyut, boyut);
        using var g = Graphics.FromImage(resim);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var firca = new SolidBrush(zemin ?? Tema.Sari);
        g.FillEllipse(firca, 0, 0, boyut - 1, boyut - 1);
        using var yazi = new Font("Segoe UI Semibold", boyut * 0.32f, GraphicsUnit.Pixel);
        using var yaziRengi = new SolidBrush(Tema.KoyuMetin);
        var ortala = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(harfler, yazi, yaziRengi, new RectangleF(0, 0, boyut, boyut), ortala);
        return resim;
    }

    private const string Beyaz = "#FFFFFF";

    /// <summary>İnce beyaz çizgili simge (tasarımdaki menü simgeleri gibi).</summary>
    private static SvgImage Cizgi(string icerik)
        => Olustur($"""<g fill="none" stroke="{Beyaz}" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">{icerik}</g>""");

    private static SvgImage Olustur(string icerik)
    {
        var svg = $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="24" height="24">{icerik}</svg>""";
        using var akis = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        return SvgImage.FromStream(akis);
    }
}
