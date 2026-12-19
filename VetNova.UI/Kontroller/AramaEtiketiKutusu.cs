using System.ComponentModel;

namespace VetNova.UI;

/// <summary>Akıllı aramada bir ölçütü gösteren açık mor kutu ("Tür: Kedi ×"). × işaretine basılınca ölçüt kaldırılır.</summary>
internal sealed class AramaEtiketiKutusu : Control
{
    private const TextFormatFlags Bicim = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
    private bool _uzerinde;

    public AramaEtiketiKutusu(string metin, int dpi)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        SetStyle(ControlStyles.Selectable, false);
        Font = new Font("Segoe UI Semibold", 9.5f);
        BackColor = Tema.Zemin;
        Text = metin;
        AccessibleName = $"{metin} ölçütünü kaldır";
        AccessibleRole = AccessibleRole.PushButton;
        Olcek = dpi / 96f;
        var yazi = TextRenderer.MeasureText(metin, Font, Size.Empty, Bicim);
        Size = new Size(Math.Min(Px(420), yazi.Width + Px(12) + CarpiGenisligi), Yukseklik(dpi));
        Margin = new Padding(0, 0, Px(8), Px(6));
    }

    /// <summary>Şeritteki bütün kutu ve düğmelerin ortak yüksekliği.</summary>
    public static int Yukseklik(int dpi) => 28 * dpi / 96;

    /// <summary>× işaretine basıldı.</summary>
    public event EventHandler? Kaldirildi;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    private float Olcek { get; }
    private int CarpiGenisligi => Px(28);
    private int Px(int deger) => (int)MathF.Round(deger * Olcek);

    /// <summary>× işaretinin alanı (deneme senaryosu da buraya tıklar).</summary>
    internal Rectangle CarpiAlani => new(Width - CarpiGenisligi, 0, CarpiGenisligi, Height);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UzerindeAyarla(CarpiAlani.Contains(e.Location));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        UzerindeAyarla(false);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && CarpiAlani.Contains(e.Location))
            Kaldirildi?.Invoke(this, EventArgs.Empty);
    }

    private void UzerindeAyarla(bool uzerinde)
    {
        if (_uzerinde == uzerinde)
            return;
        _uzerinde = uzerinde;
        Cursor = uzerinde ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tema.Zemin);
        Cizim.YuvarlakDoldur(g, new Rectangle(0, 0, Width - 1, Height - 1), Px(8), Arayuz.AcikMor);
        var yazi = new Rectangle(Px(12), 0, Width - Px(12) - CarpiGenisligi, Height);
        TextRenderer.DrawText(g, Text, Font, yazi, Tema.Mor, Bicim | TextFormatFlags.EndEllipsis);
        if (_uzerinde)
        {
            int kutu = Px(18);
            Cizim.YuvarlakDoldur(g, new Rectangle(CarpiAlani.X + (CarpiAlani.Width - kutu) / 2, (Height - kutu) / 2, kutu, kutu), Px(5), Tema.Mor);
        }
        TextRenderer.DrawText(g, "×", Font, CarpiAlani, _uzerinde ? Color.White : Tema.Mor, Bicim | TextFormatFlags.HorizontalCenter);
    }
}
