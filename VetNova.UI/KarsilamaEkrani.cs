using DevExpress.Utils.Svg;

namespace VetNova.UI;

/// <summary>
/// Program açılırken ilk görünen küçük karşılama ekranı (splash): VetNova logosu, adı ve o an yapılan iş
/// ("Veritabanı hazırlanıyor…"). Ana pencere hazır olunca kapanır.
/// </summary>
/// <remarks>
/// Neden: veritabanı hazırlığı ve ana pencerenin kurulması birkaç saniye sürüyor. Bu sürede ekranda hiçbir şey
/// görünmezse kullanıcı programın açılmadığını sanıp tekrar tıklıyor. Karşılama ekranı hafif tutuldu
/// (standart WinForms Form, tek bir çizim); böylece program başlar başlamaz görünür.
/// </remarks>
internal sealed class KarsilamaEkrani : Form
{
    private const int LogoBoyutu = 72;
    private readonly Bitmap _logo;
    private string _durum = "Açılıyor…";

    public KarsilamaEkrani()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true; // Görev çubuğunda "VetNova" görünsün; kullanıcı programın açıldığını anlasın
        Text = "VetNova";
        Size = new Size(440, 250);
        BackColor = Tema.Lacivert;
        DoubleBuffered = true;
        SimgeyiAyarla();

        // Logo, uygulamanın her yerinde kullanılan aynı SVG'den (mor kalp + stetoskop) çizilir.
        _logo = (Bitmap)SvgBitmap.Create(Simgeler.Logo).Render(null, LogoBoyutu / 24.0);
    }

    private void SimgeyiAyarla()
    {
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch (Exception)
        {
            // Simge süs amaçlı; alınamazsa varsayılan simge kalır.
        }
    }

    /// <summary>Alttaki durum yazısını değiştirir ("Veritabanı hazırlanıyor…" gibi).</summary>
    public void DurumYaz(string metin)
    {
        _durum = metin;
        Invalidate();
        Update(); // Arayüz kısa bir süre meşgul olacaksa bile yazı hemen görünsün
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // Üstte ince mor şerit (tasarımın vurgu rengi)
        using (var mor = new SolidBrush(Tema.Mor))
            g.FillRectangle(mor, 0, 0, Width, 4);

        int logoX = 40, logoY = (Height - LogoBoyutu) / 2 - 12;
        g.DrawImage(_logo, logoX, logoY, LogoBoyutu, LogoBoyutu);

        int yaziX = logoX + LogoBoyutu + 20;
        using (var baslik = new Font("Segoe UI Semibold", 26f))
            TextRenderer.DrawText(g, "VetNova", baslik, new Point(yaziX, logoY - 2), Color.White, TextFormatFlags.NoPadding);
        using (var alt = new Font("Segoe UI", 10.5f))
            TextRenderer.DrawText(g, "Veteriner klinik yönetimi", alt, new Point(yaziX + 2, logoY + 48), Tema.SolukBeyaz, TextFormatFlags.NoPadding);

        using (var durum = new Font("Segoe UI", 9.5f))
            TextRenderer.DrawText(g, _durum, durum, new Rectangle(0, Height - 44, Width, 24), Tema.SolukBeyaz,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _logo.Dispose();
        base.Dispose(disposing);
    }
}
