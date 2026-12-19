using System.Globalization;
using DevExpress.XtraEditors;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Muayene ekranındaki renkli vital kutusu (Kilo, Ateş, Nabız, Solunum): başlık, büyük yazılı düzenlenebilir değer,
/// birim ve altta bilgi amaçlı durum ("Normal", "Hafif yüksek"). Değer boş bırakılabilir.
/// </summary>
public class VitalKutusu : YuvarlakPanel
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private readonly TextEdit _deger = new();
    private readonly LabelControl _durum;
    private readonly bool _tamSayi;

    public VitalKutusu(string baslik, string birim, Color zemin, Color vurgu, bool tamSayi = false) : base(zemin, 12)
    {
        _tamSayi = tamSayi;
        Padding = new Padding(14, 8, 10, 6);
        Margin = new Padding(0, 0, 10, 0);
        BackColor = Color.White; // Kutu beyaz kartın içinde durur; köşelerin dışı beyaz kalmalı

        var ust = Etiket(baslik, 9.5f, FontStyle.Bold, vurgu, tekSatir: true);
        ust.Dock = DockStyle.Top;
        ust.BackColor = zemin;

        var satir = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = zemin };
        _deger.Dock = DockStyle.Left;
        _deger.Width = 74;
        _deger.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _deger.Properties.Appearance.Font = new Font("Segoe UI", 20f, FontStyle.Bold);
        _deger.Properties.Appearance.ForeColor = Tema.KoyuMetin;
        _deger.Properties.Appearance.BackColor = zemin;
        _deger.Properties.NullValuePrompt = "—";
        _deger.Properties.MaxLength = 6;
        _deger.EditValueChanged += (_, _) => Degisti?.Invoke(this, EventArgs.Empty);
        var birimEtiketi = Etiket(birim, 9.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
        birimEtiketi.Dock = DockStyle.Left;
        birimEtiketi.Padding = new Padding(2, 16, 0, 0);
        birimEtiketi.BackColor = zemin;
        satir.Controls.Add(birimEtiketi);
        satir.Controls.Add(_deger);

        _durum = Etiket(" ", 9f, FontStyle.Bold, vurgu, tekSatir: true);
        _durum.Dock = DockStyle.Top;
        _durum.BackColor = zemin;

        Controls.Add(_durum);
        Controls.Add(satir);
        Controls.Add(ust);
    }

    public event EventHandler? Degisti;

    /// <summary>Girilen değer; boşsa null. Sayı değilse GecersizVeriException (alan adıyla) fırlatır.</summary>
    public decimal? Deger(string alanAdi)
    {
        var metin = (_deger.Text ?? string.Empty).Trim().Replace('.', ',');
        if (metin.Length == 0)
            return null;
        if (!decimal.TryParse(metin, NumberStyles.Number, Turkce, out var sayi))
            throw new GecersizVeriException(alanAdi, $"{alanAdi} için geçerli bir sayı girin (örn. {(_tamSayi ? "96" : "38,5")}).");
        if (_tamSayi && sayi != Math.Floor(sayi))
            throw new GecersizVeriException(alanAdi, $"{alanAdi} tam sayı olmalıdır (dakikadaki sayı).");
        return sayi;
    }

    /// <summary>Değeri olay tetiklemeden yazar (ekran açılırken).</summary>
    public void DegeriYaz(decimal? deger)
        => _deger.Text = deger?.ToString(_tamSayi ? "0" : "0.##", Turkce) ?? string.Empty;

    public void Odaklan() => _deger.Focus();

    public void DurumuYaz(string? durum) => _durum.Text = string.IsNullOrEmpty(durum) ? " " : durum;
}

/// <summary>
/// "Önceki ziyaretler" satırındaki küçük kart: tarih, tür etiketi, şikayet, tanı, tedavi, sonuç, hekim ve ücret.
/// Bugünkü şikayete benzeyen ziyaret mercan zeminle ve "Benzer şikayet" etiketiyle gösterilir.
/// </summary>
public class OncekiZiyaretKarti : Control
{
    private static readonly CultureInfo Turkce = new("tr-TR");
    private static readonly Font TarihYazi = new("Segoe UI", 10f, FontStyle.Bold);
    private static readonly Font EtiketYazi = new("Segoe UI", 8.5f);
    private static readonly Font DegerYazi = new("Segoe UI Semibold", 8.5f);
    private static readonly Font AltYazi = new("Segoe UI", 8f);
    private static readonly Font RozetYazi = new("Segoe UI Semibold", 8f);
    private const int Kenar = 10;

    private readonly Muayene _muayene;
    private readonly bool _benzer;

    public OncekiZiyaretKarti(Muayene muayene, bool benzer)
    {
        _muayene = muayene;
        _benzer = benzer;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Color.White;
        Cursor = Cursors.Default;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var kutu = new Rectangle(0, 0, Width - 1, Height - 1);
        Cizim.YuvarlakDoldur(g, kutu, 10, _benzer ? Color.FromArgb(254, 240, 237) : Color.White);
        using (var kalem = new Pen(_benzer ? Color.FromArgb(246, 190, 180) : Cizgi))
        using (var yol = Cizim.YuvarlakDikdortgen(kutu, 10))
            g.DrawPath(kalem, yol);

        int x = Kenar, y = Kenar - 2, sag = Width - Kenar;
        TextRenderer.DrawText(g, _muayene.Tarih.ToString("dd.MM.yyyy", Turkce), TarihYazi, new Point(x, y), Tema.KoyuMetin, TextFormatFlags.NoPadding);

        var (rozet, zemin, yazi) = _benzer ? ("Benzer şikayet", Color.FromArgb(253, 220, 214), Tema.Mercan) : Tur(_muayene);
        int rozetW = TextRenderer.MeasureText(rozet, RozetYazi, Size.Empty, TextFormatFlags.NoPadding).Width + 14;
        RozetCiz(g, rozet, RozetYazi, new Point(sag - rozetW, y), zemin, yazi, 18);
        y += 24;

        // Etiket solda, değer sağda; değerler tek satıra sığmazsa "…" ile kısalır (kartlar sabit yükseklikte).
        const int etiketW = 52;
        int satirH = DegerYazi.Height + 2;
        foreach (var (baslik, deger) in new[] { ("Şikayet", _muayene.Sikayet), ("Tanı", _muayene.Tani), ("Tedavi", _muayene.Tedavi), ("Sonuç", _muayene.Sonuc) })
        {
            if (y + satirH > Height - Kenar - AltYazi.Height - 4)
                break;
            TextRenderer.DrawText(g, baslik, EtiketYazi, new Rectangle(x, y, etiketW, satirH), Tema.GriMetin, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, string.IsNullOrWhiteSpace(deger) ? "—" : deger, DegerYazi,
                new Rectangle(x + etiketW, y, Math.Max(10, sag - x - etiketW), satirH), Tema.KoyuMetin,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            y += satirH + 2;
        }

        var hekim = _muayene.Veteriner?.GosterimAdi() ?? "Hekim yok";
        var alt = $"{hekim} · {Para(_muayene.ToplamTutar())}";
        TextRenderer.DrawText(g, alt, AltYazi, new Rectangle(x, Height - Kenar - AltYazi.Height, sag - x, AltYazi.Height + 2), Tema.GriMetin,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    private static (string, Color, Color) Tur(Muayene m) => m.Randevu?.Tur switch
    {
        RandevuTuru.Asi => ("Aşı", Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
        RandevuTuru.Operasyon => ("Operasyon", Color.FromArgb(253, 228, 224), Tema.Mercan),
        RandevuTuru.Muayene => ("Muayene", AcikMor, Tema.Mor),
        _ => ("Acil", Color.FromArgb(253, 228, 224), Tema.Mercan),
    };
}

public enum UyariSeviyesi
{
    Tehlike,
    Basari,
    Oneri,
}

/// <summary>Yapay zeka panelindeki renkli uyarı kutusu (mercan: tehlike, yeşil: sorun yok, sarı: öneri). Metin satıra kırılır.</summary>
public class UyariKutusu : Control
{
    private static readonly Font Yazi = new("Segoe UI", 9.5f);
    private const int Kenar = 10, SimgeW = 22;
    private const TextFormatFlags Kaydir = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;

    private readonly UyariSeviyesi _seviye;

    public UyariKutusu(string metin, UyariSeviyesi seviye)
    {
        Text = metin;
        _seviye = seviye;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Tema.Lacivert;
    }

    private (Color Zemin, Color Yazi, string Simge) Renkler => _seviye switch
    {
        UyariSeviyesi.Tehlike => (Color.FromArgb(92, 33, 45), Color.FromArgb(255, 214, 208), "⚠"),
        UyariSeviyesi.Basari => (Color.FromArgb(18, 72, 66), Color.FromArgb(160, 240, 214), "✓"),
        _ => (Color.FromArgb(78, 64, 30), Color.FromArgb(255, 222, 140), "!"),
    };

    public int YukseklikHesapla(int genislik)
        => TextRenderer.MeasureText(Text, Yazi, new Size(Math.Max(40, genislik - 2 * Kenar - SimgeW), int.MaxValue), Kaydir).Height + 2 * Kenar - 2;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var (zemin, yazi, simge) = Renkler;
        Cizim.YuvarlakDoldur(g, new Rectangle(0, 0, Width - 1, Height - 1), 8, zemin);
        TextRenderer.DrawText(g, simge, Yazi, new Point(Kenar, Kenar - 1), yazi, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Yazi, new Rectangle(Kenar + SimgeW, Kenar - 1, Width - 2 * Kenar - SimgeW, Height - Kenar), yazi, Kaydir);
    }
}
