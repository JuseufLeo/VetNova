using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Aşılar ekranının üstündeki tıklanabilir sayı kartı: durum renginde nokta, büyük sayı, başlık ve açıklama.
/// Seçiliyken (liste bu duruma göre süzülüyken) durum renginde çerçeve çizilir.
/// </summary>
public class AsiSayiKarti : Control
{
    private readonly Color _renk;
    private readonly string _aciklama;
    private string _sayi = "–";
    private bool _secili;

    public AsiSayiKarti(AsiDurumu durum, Color renk, string aciklama)
    {
        Durum = durum;
        _renk = renk;
        _aciklama = aciklama;
        Cursor = Cursors.Hand;
        BackColor = Tema.Zemin;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = durum.GorunenAd();
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    public AsiDurumu Durum { get; }

    public void Guncelle(int sayi)
    {
        _sayi = sayi.ToString();
        AccessibleName = $"{Durum.GorunenAd()}: {sayi}";
        Invalidate();
    }

    public void SeciliYap(bool secili)
    {
        if (_secili == secili)
            return;
        _secili = secili;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var alan = new Rectangle(0, 0, Width - 1, Height - 1);
        Cizim.YuvarlakDoldur(g, alan, 14, _secili ? _renk : Color.White);
        if (_secili)
            Cizim.YuvarlakDoldur(g, Rectangle.Inflate(alan, -2, -2), 12, Color.White);

        float olcek = DeviceDpi / 96f;
        int sol = (int)(18 * olcek), nokta = (int)(12 * olcek);
        Cizim.YuvarlakDoldur(g, new Rectangle(sol, (Height - nokta) / 2, nokta, nokta), nokta / 2, _renk);

        const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        using var sayiYazisi = new Font("Segoe UI", 20f, FontStyle.Bold);
        using var baslikYazisi = new Font("Segoe UI Semibold", 10.5f);
        using var aciklamaYazisi = new Font("Segoe UI", 9f);

        int x = sol + nokta + (int)(12 * olcek);
        int sayiGenisligi = TextRenderer.MeasureText(g, _sayi, sayiYazisi, Size.Empty, bicim).Width;
        TextRenderer.DrawText(g, _sayi, sayiYazisi, new Rectangle(x, 0, sayiGenisligi + 4, Height), Tema.KoyuMetin, bicim | TextFormatFlags.VerticalCenter);

        x += sayiGenisligi + (int)(14 * olcek);
        int toplam = baslikYazisi.Height + aciklamaYazisi.Height;
        int y = (Height - toplam) / 2;
        TextRenderer.DrawText(g, Durum.GorunenAd(), baslikYazisi, new Rectangle(x, y, Width - x - 8, baslikYazisi.Height), Tema.KoyuMetin, bicim);
        TextRenderer.DrawText(g, _aciklama, aciklamaYazisi, new Rectangle(x, y + baslikYazisi.Height, Width - x - 8, aciklamaYazisi.Height), Tema.GriMetin, bicim);
    }
}
