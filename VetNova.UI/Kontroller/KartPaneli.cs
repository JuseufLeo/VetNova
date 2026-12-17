using System.Drawing.Text;
using DevExpress.Utils.Svg;

namespace VetNova.UI;

/// <summary>
/// Ana ekrandaki renkli kartların ortak atası (soyut). Zemin, yuvarlak köşe ve ölçekleme burada;
/// kartın içinde ne yazacağını her alt sınıf kendisi çizer (IcerikCiz: şablon metot + çok biçimlilik).
/// Kartlar pencere boyutuyla birlikte büyüyüp küçülür; yazılar kart yüksekliğine göre ölçeklenir.
/// </summary>
public abstract class KartPaneli : Control
{
    protected KartPaneli(Color renk, bool koyuYazi)
    {
        Renk = renk;
        YaziRengi = koyuYazi ? Tema.KoyuMetin : Color.White;
        BackColor = Tema.Zemin;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
    }

    public Color Renk { get; }
    protected Color YaziRengi { get; }

    /// <summary>Tasarımdaki kart yüksekliği (170 px) 1 kabul edilir; küçük ekranlarda yazılar orantılı küçülür.</summary>
    protected float Olcek => Math.Clamp(Height / 170f, 0.68f, 1.15f);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        Cizim.YuvarlakDoldur(g, new Rectangle(0, 0, Width - 1, Height - 1), 16, Renk);
        int bosluk = (int)(20 * Olcek);
        IcerikCiz(g, new Rectangle(bosluk, (int)(16 * Olcek), Width - 2 * bosluk, Height - (int)(32 * Olcek)));
    }

    /// <summary>Kartın içeriğini çizer. <paramref name="alan"/> kenar boşlukları çıkarılmış iç alandır.</summary>
    protected abstract void IcerikCiz(Graphics g, Rectangle alan);

    protected Font Yazi(float punto, FontStyle stil = FontStyle.Regular, bool yariKalin = false)
        => new(yariKalin ? "Segoe UI Semibold" : "Segoe UI", Math.Max(7f, punto * Olcek), stil);

    /// <summary>Tek satır metin; sığmazsa "…" ile kısaltılır. Çizilen yüksekliği döndürür.</summary>
    protected static int Metin(Graphics g, string metin, Font yazi, Color renk, Rectangle alan,
                               TextFormatFlags hizalama = TextFormatFlags.Left)
    {
        TextRenderer.DrawText(g, metin, yazi, alan, renk,
            hizalama | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        return TextRenderer.MeasureText(g, metin, yazi, alan.Size, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
    }

    protected static Color Soluk(Color renk, int alfa = 210) => Color.FromArgb(alfa, renk);
}

/// <summary>Sayı gösteren küçük kart: üstte simge, altta büyük sayı, başlık ve kısa açıklama.</summary>
public class SayiKarti : KartPaneli
{
    private readonly SvgImage _simge;
    private Image? _simgeResmi;
    private int _simgeBoyutu;
    private string _deger = "–", _baslik = string.Empty, _aciklama = string.Empty;

    public SayiKarti(Color renk, bool koyuYazi, SvgImage simge) : base(renk, koyuYazi) => _simge = simge;

    public void Guncelle(string deger, string baslik, string aciklama)
    {
        (_deger, _baslik, _aciklama) = (deger, baslik, aciklama);
        Invalidate();
    }

    protected override void IcerikCiz(Graphics g, Rectangle alan)
    {
        int boyut = (int)(26 * Olcek);
        if (_simgeResmi is null || _simgeBoyutu != boyut)
        {
            _simgeResmi?.Dispose();
            _simgeResmi = Cizim.SimgeResmi(_simge, boyut, YaziRengi);
            _simgeBoyutu = boyut;
        }
        g.DrawImage(_simgeResmi, alan.X, alan.Y);

        // Alttan yukarı: açıklama, başlık, büyük sayı.
        using var kucuk = Yazi(9f);
        using var orta = Yazi(10.5f, yariKalin: true);
        using var buyuk = Yazi(26f, FontStyle.Bold);
        int y = alan.Bottom;
        int h = TextRenderer.MeasureText(_aciklama, kucuk).Height;
        Metin(g, _aciklama, kucuk, Soluk(YaziRengi), new Rectangle(alan.X, y - h, alan.Width, h));
        y -= h;
        h = TextRenderer.MeasureText(_baslik, orta).Height;
        Metin(g, _baslik, orta, YaziRengi, new Rectangle(alan.X, y - h, alan.Width, h));
        y -= h;
        h = TextRenderer.MeasureText(_deger, buyuk).Height;
        Metin(g, _deger, buyuk, YaziRengi, new Rectangle(alan.X - 2, y - h, alan.Width, h));
    }
}

/// <summary>Büyük mor "Sıradaki hasta" kartı: hasta adı, ayrıntı, bugünün ilerlemesi ve "Muayeneyi başlat" bağlantısı.</summary>
public class SiradakiHastaKarti : KartPaneli
{
    private string _ust = "SIRADAKİ HASTA", _harfler = string.Empty, _ad = string.Empty, _ayrinti = string.Empty;
    private string _ilerleme = string.Empty, _bosMesaj = "Bugün bekleyen hasta yok";
    private Rectangle _baglantiAlani;

    public SiradakiHastaKarti() : base(Tema.Mor, koyuYazi: false) { }

    /// <summary>"Muayeneyi başlat →" bağlantısına tıklanınca.</summary>
    public event EventHandler? MuayeneBaslatTiklandi;

    public bool HastaVar => _ad.Length > 0;

    public void Guncelle(string ust, string harfler, string ad, string ayrinti, string ilerleme)
    {
        (_ust, _harfler, _ad, _ayrinti, _ilerleme) = (ust, harfler, ad, ayrinti, ilerleme);
        Invalidate();
    }

    public void HastaYok(string ilerleme)
    {
        (_ust, _harfler, _ad, _ayrinti, _ilerleme) = ("SIRADAKİ HASTA", string.Empty, string.Empty, string.Empty, ilerleme);
        Invalidate();
    }

    protected override void IcerikCiz(Graphics g, Rectangle alan)
    {
        using var ustYazi = Yazi(9f, yariKalin: true);
        Metin(g, _ust, ustYazi, Soluk(Color.White), new Rectangle(alan.X, alan.Y, alan.Width, (int)(20 * Olcek)));

        // Sağda bugünün ilerlemesi: "2/5" ve altında "tamamlandı"
        using var ilerlemeYazi = Yazi(26f, FontStyle.Bold);
        using var kucuk = Yazi(9f);
        int sagGenislik = (int)(110 * Olcek);
        var sag = new Rectangle(alan.Right - sagGenislik, alan.Y + (int)(34 * Olcek), sagGenislik, (int)(44 * Olcek));
        Metin(g, _ilerleme, ilerlemeYazi, Color.White, sag, TextFormatFlags.Right);
        Metin(g, "tamamlandı", kucuk, Soluk(Color.White), new Rectangle(sag.X, sag.Bottom, sag.Width, (int)(18 * Olcek)), TextFormatFlags.Right);

        int ortaY = alan.Y + (int)(40 * Olcek);
        int solGenislik = alan.Width - sagGenislik - 8;
        if (!HastaVar)
        {
            using var bos = Yazi(16f, yariKalin: true);
            Metin(g, _bosMesaj, bos, Color.White, new Rectangle(alan.X, ortaY + (int)(8 * Olcek), solGenislik, (int)(36 * Olcek)));
            _baglantiAlani = Rectangle.Empty;
            return;
        }

        // Avatar: sarı yuvarlak kare içinde baş harfler
        int avatar = (int)(54 * Olcek);
        var avatarAlani = new Rectangle(alan.X, ortaY, avatar, avatar);
        Cizim.YuvarlakDoldur(g, avatarAlani, (int)(10 * Olcek), Tema.Sari);
        using var harfYazi = Yazi(15f, FontStyle.Bold);
        Metin(g, _harfler, harfYazi, Tema.KoyuMetin, avatarAlani, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        int metinX = avatarAlani.Right + (int)(14 * Olcek);
        using var adYazi = Yazi(21f, FontStyle.Bold);
        using var ayrintiYazi = Yazi(10.5f);
        int adH = Metin(g, _ad, adYazi, Color.White, new Rectangle(metinX, ortaY - (int)(2 * Olcek), solGenislik - (metinX - alan.X), (int)(36 * Olcek)));
        // Ayrıntı (ırk · neden) gerekirse iki satıra yayılır; daha uzunsa "…" ile kısalır.
        var ayrintiAlani = new Rectangle(metinX, ortaY + adH, solGenislik - (metinX - alan.X), ayrintiYazi.Height * 2 + 2);
        TextRenderer.DrawText(g, _ayrinti, ayrintiYazi, ayrintiAlani, Soluk(Color.White, 225),
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        using var baglantiYazi = Yazi(10.5f, FontStyle.Bold);
        const string baglanti = "Muayeneyi başlat  →";
        var boyut = TextRenderer.MeasureText(baglanti, baglantiYazi);
        _baglantiAlani = new Rectangle(alan.X, alan.Bottom - boyut.Height, boyut.Width, boyut.Height);
        Metin(g, baglanti, baglantiYazi, Color.White, _baglantiAlani);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _baglantiAlani.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_baglantiAlani.Contains(e.Location))
            MuayeneBaslatTiklandi?.Invoke(this, EventArgs.Empty);
    }
}
