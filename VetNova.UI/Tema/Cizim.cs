using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using DevExpress.Utils;
using DevExpress.Utils.Svg;

namespace VetNova.UI;

/// <summary>Ekranlarda tekrar kullanılan çizim yardımcıları (yuvarlak köşe, simge boyama).</summary>
internal static class Cizim
{
    /// <summary>Yuvarlak köşeli dikdörtgen yolu.</summary>
    public static GraphicsPath YuvarlakDikdortgen(Rectangle r, int yaricap)
    {
        int d = Math.Max(1, Math.Min(yaricap * 2, Math.Min(r.Width, r.Height)));
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    public static void YuvarlakDoldur(Graphics g, Rectangle r, int yaricap, Color renk)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = YuvarlakDikdortgen(r, yaricap);
        using var firca = new SolidBrush(renk);
        g.FillPath(firca, yol);
    }

    /// <summary>SVG simgeyi verilen boyutta ve tek renkte resme çevirir (şeffaflık korunur).</summary>
    public static Image SimgeResmi(SvgImage simge, int boyut, Color renk)
    {
        var resim = (Bitmap)simge.Render(new Size(boyut, boyut), null, DefaultBoolean.Default, DefaultBoolean.Default);
        var sonuc = new Bitmap(resim.Width, resim.Height);
        using var g = Graphics.FromImage(sonuc);
        // Renk matrisi: her pikselin rengini hedef renge çevirir, saydamlığı (alfa) olduğu gibi bırakır.
        var matris = new ColorMatrix(new[]
        {
            new float[] { 0, 0, 0, 0, 0 },
            new float[] { 0, 0, 0, 0, 0 },
            new float[] { 0, 0, 0, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 },
            new float[] { renk.R / 255f, renk.G / 255f, renk.B / 255f, 0, 1 },
        });
        using var ozellik = new ImageAttributes();
        ozellik.SetColorMatrix(matris);
        g.DrawImage(resim, new Rectangle(0, 0, resim.Width, resim.Height), 0, 0, resim.Width, resim.Height, GraphicsUnit.Pixel, ozellik);
        resim.Dispose();
        return sonuc;
    }
}
