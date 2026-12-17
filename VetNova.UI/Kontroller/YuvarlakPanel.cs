namespace VetNova.UI;

/// <summary>
/// Tasarımdaki beyaz (veya koyu) yuvarlak köşeli kutu. Tablo, grafik ve yapay zeka paneli bunun içinde durur.
/// İçindeki kontrollerin zemin rengi <see cref="Renk"/> ile aynı olmalıdır.
/// </summary>
public class YuvarlakPanel : Panel
{
    public YuvarlakPanel(Color renk, int yaricap = 14)
    {
        Renk = renk;
        Yaricap = yaricap;
        BackColor = Tema.Zemin; // Köşelerin dışı sayfa zemini rengindedir
        Padding = new Padding(18, 14, 18, 14);
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    public Color Renk { get; }
    public int Yaricap { get; }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Cizim.YuvarlakDoldur(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), Yaricap, Renk);
    }
}
