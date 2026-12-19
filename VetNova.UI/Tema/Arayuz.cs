using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Ekranlarda tekrar kullanılan kontrol üreticileri: etiket, butonlar, tablo görünümü ve hayvan türü renkleri.
/// Böylece bütün ekranlar aynı yazı tipini, rengi ve buton biçimini kullanır.
/// </summary>
internal static class Arayuz
{
    /// <summary>Yapay zeka cevabının altındaki küçük yazıya eklenen kaynak (" · Yerel yapay zeka" / " · Gemini (yedek)").</summary>
    public static string KaynakYazisi(string? kaynak) => string.IsNullOrWhiteSpace(kaynak) ? string.Empty : $" · {kaynak}";

    /// <summary>Tutarı yazar: kuruş yoksa "1.200 ₺", varsa "45,50 ₺" (yuvarlayıp yanlış tutar göstermesin).</summary>
    public static string Para(decimal tutar)
        => $"{tutar.ToString(tutar == decimal.Truncate(tutar) ? "N0" : "N2", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))} ₺";

    public static readonly Color SeciliSatir = Color.FromArgb(244, 242, 255);
    public static readonly Color AcikMor = Color.FromArgb(236, 233, 255);
    public static readonly Color Cizgi = Color.FromArgb(230, 230, 236);

    /// <param name="tekSatir">true: başlık gibi kısa yazılar tek satırda, yazı genişliğinde durur (alt satıra kırılmaz).</param>
    public static LabelControl Etiket(string metin, float punto, FontStyle stil, Color renk, bool tekSatir = false)
    {
        var etiket = new LabelControl { Text = metin, AutoSizeMode = tekSatir ? LabelAutoSizeMode.Default : LabelAutoSizeMode.Vertical };
        etiket.Appearance.Font = new Font("Segoe UI", punto, stil);
        etiket.Appearance.ForeColor = renk;
        etiket.Appearance.Options.UseFont = true;
        etiket.Appearance.Options.UseForeColor = true;
        return etiket;
    }

    /// <summary>Mor zeminli birincil buton (ör. "Muayene başlat", "Kaydet").</summary>
    public static SimpleButton AnaDugme(string metin)
        => Dugme(metin, Tema.Mor, Color.White, 160);

    /// <summary>Beyaz zeminli ikincil buton (ör. "Düzenle").</summary>
    public static SimpleButton IkincilDugme(string metin, int genislik = 110)
        => Dugme(metin, Color.White, Tema.KoyuMetin, genislik);

    /// <summary>
    /// Beyaz zeminli, ince mor kenarlıklı, mor yazılı buton (ör. "PDF oluştur"). Ana düğmenin yanında ikincil işlem olduğu belli olur.
    /// WXI teması düğme kenarlık rengini kullanmadığı için kenarlık, tema çizdikten sonra üstüne çizilir.
    /// </summary>
    public static SimpleButton CerceveliDugme(string metin, int genislik = 140)
    {
        var dugme = Dugme(metin, Color.White, Tema.Mor, genislik);
        dugme.Paint += (_, e) =>
        {
            float olcek = dugme.DeviceDpi / 96f;
            var alan = new RectangleF(0.5f, 0.5f, dugme.Width - 1.5f, dugme.Height - 1.5f);
            using var kalem = new Pen(dugme.Enabled ? Tema.Mor : Color.FromArgb(205, 205, 215), MathF.Max(1f, olcek));
            using var yol = YuvarlakDikdortgen(alan, 4f * olcek);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(kalem, yol);
        };
        return dugme;
    }

    private static System.Drawing.Drawing2D.GraphicsPath YuvarlakDikdortgen(RectangleF r, float yaricap)
    {
        float d = yaricap * 2;
        var yol = new System.Drawing.Drawing2D.GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    /// <summary>Açık mor zeminli buton (ör. "Randevu ver").</summary>
    public static SimpleButton AcikDugme(string metin, int genislik = 130)
        => Dugme(metin, AcikMor, Tema.Mor, genislik);

    /// <summary>Silme gibi geri alınamayan işlemler için mercan yazılı buton.</summary>
    public static SimpleButton TehlikeDugmesi(string metin, int genislik = 80)
        => Dugme(metin, Color.White, Tema.Mercan, genislik);

    private static SimpleButton Dugme(string metin, Color zemin, Color yazi, int genislik)
    {
        var dugme = new SimpleButton { Text = metin, Height = 36, Width = genislik, Cursor = Cursors.Hand };
        dugme.Appearance.BackColor = zemin;
        dugme.Appearance.ForeColor = yazi;
        dugme.Appearance.Font = new Font("Segoe UI Semibold", 10f);
        dugme.Appearance.Options.UseBackColor = true;
        dugme.Appearance.Options.UseForeColor = true;
        dugme.Appearance.Options.UseFont = true;
        return dugme;
    }

    /// <summary>Tasarımdaki sade tablo görünümü: dikey çizgi yok, düzenleme yok, seçili satır açık mor.</summary>
    public static void TabloyuBicimle(GridView gorunum)
    {
        gorunum.OptionsBehavior.Editable = false;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        gorunum.OptionsView.ColumnAutoWidth = true;
        gorunum.OptionsCustomization.AllowGroup = false;
        gorunum.OptionsCustomization.AllowColumnMoving = false;
        gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        gorunum.FocusRectStyle = DrawFocusRectStyle.None;
        gorunum.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        gorunum.Appearance.HeaderPanel.Font = new Font("Segoe UI Semibold", 9.5f);
        gorunum.Appearance.HeaderPanel.ForeColor = Tema.GriMetin;
        gorunum.Appearance.Row.Font = new Font("Segoe UI", 10f);
        gorunum.Appearance.Row.ForeColor = Tema.KoyuMetin;
        gorunum.Appearance.FocusedRow.BackColor = SeciliSatir;
        gorunum.Appearance.FocusedRow.ForeColor = Tema.KoyuMetin;
        gorunum.Appearance.HideSelectionRow.BackColor = SeciliSatir;
        gorunum.Appearance.HideSelectionRow.ForeColor = Tema.KoyuMetin;
    }

    /// <summary>
    /// Pencere daralınca sütunlar küçülür; bu sütun ise örnek metnin ve başlığının sığacağı genişlikten daha dar olmaz
    /// (tarih ve tutar "…" ile kesilmesin). Genişlik yazı tipiyle ölçülür, sabit sayı yazılmaz.
    /// </summary>
    public static void EnAzGenislik(GridView gorunum, string alan, string ornek)
    {
        var sutun = gorunum.Columns[alan];
        int yazi = TextRenderer.MeasureText(ornek, gorunum.Appearance.Row.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        int baslik = TextRenderer.MeasureText(sutun.Caption, gorunum.Appearance.HeaderPanel.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        sutun.MinWidth = Math.Max(yazi, baslik) + 16;
    }

    /// <summary>Aşı durumunun etiket renkleri: Gecikti mercan, Yaklaşıyor sarı, Güncel nane (aşı listesi ve hasta kartı).</summary>
    public static (Color Zemin, Color Yazi) AsiDurumRenkleri(AsiDurumu durum) => durum switch
    {
        AsiDurumu.Gecikti => (Color.FromArgb(253, 228, 224), Tema.Mercan),
        AsiDurumu.Yaklasiyor => (Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
        _ => (Color.FromArgb(221, 247, 240), Color.FromArgb(16, 135, 107)),
    };

    /// <summary>Hayvan türüne göre simge kutusunun açık zemini ve simge rengi.</summary>
    public static (Color Zemin, Color Simge) TurRenkleri(HayvanTuru tur) => tur switch
    {
        HayvanTuru.Kedi => (Color.FromArgb(253, 228, 224), Tema.Mercan),
        HayvanTuru.Kopek => (AcikMor, Tema.Mor),
        HayvanTuru.Kus => (Color.FromArgb(221, 240, 251), Color.FromArgb(30, 130, 200)),
        HayvanTuru.Tavsan => (Color.FromArgb(253, 232, 243), Color.FromArgb(200, 70, 140)),
        _ => (Color.FromArgb(226, 247, 241), Color.FromArgb(16, 135, 107)),
    };

    /// <summary>Türün renginde yuvarlak kutu içinde pati simgesi çizer (tablolardaki hasta hücresi).</summary>
    public static void HayvanSimgesiCiz(Graphics g, Rectangle kutu, HayvanTuru tur)
    {
        var (zemin, simgeRengi) = TurRenkleri(tur);
        Cizim.YuvarlakDoldur(g, kutu, 8, zemin);
        int ic = Math.Max(8, kutu.Width - 14);
        using var simge = Cizim.SimgeResmi(Simgeler.Hastalar, ic, simgeRengi);
        g.DrawImage(simge, kutu.X + (kutu.Width - ic) / 2, kutu.Y + (kutu.Height - ic) / 2);
    }

    /// <summary>Renkli, yuvarlak köşeli küçük etiket çizer (ör. "Muayene", "Ödendi"). Çizilen genişliği döndürür.</summary>
    public static int RozetCiz(Graphics g, string metin, Font yazi, Point konum, Color zemin, Color renk, int yukseklik = 0)
    {
        var boyut = TextRenderer.MeasureText(g, metin, yazi, Size.Empty, TextFormatFlags.NoPadding);
        int h = yukseklik > 0 ? yukseklik : boyut.Height + 6;
        var alan = new Rectangle(konum.X, konum.Y, boyut.Width + 14, h);
        Cizim.YuvarlakDoldur(g, alan, 6, zemin);
        TextRenderer.DrawText(g, metin, yazi, alan, renk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        return alan.Width;
    }

    /// <summary>
    /// Kullanıcıdan evet/hayır onayı alır (silme gibi işlemlerden önce). Varsayılan seçili düğme "Hayır"dır.
    /// Windows'un mesaj kutusu kullanılır: butonlar sistem dilinde ("Evet / Hayır") ve diğer uyarılarla aynı görünümde.
    /// </summary>
    public static bool Onayla(IWin32Window? sahip, string soru, string baslik = "VetNova - Onay")
        => MessageBox.Show(sahip, soru, baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
           == DialogResult.Yes;
}
