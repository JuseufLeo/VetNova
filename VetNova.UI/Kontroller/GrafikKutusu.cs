using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Başlıklı beyaz kutu içinde tek bir DevExpress çubuk grafiği. Gösterilecek veri yoksa grafik yerine kısa bir yazı çıkar.
/// İstatistikler ekranındaki dört grafik ve ana ekrandaki haftalık grafik aynı sade eksen görünümünü kullanır.
/// </summary>
public class GrafikKutusu : YuvarlakPanel
{
    /// <summary>Bundan çok dilimde çubukların üstüne sayı yazılmaz (üst üste biner); değerler fareyle üzerine gelince görünür.</summary>
    private const int EnFazlaEtiketliDilim = 5;

    private readonly ChartControl _grafik = new() { Dock = DockStyle.Fill, BackColor = Color.White, AutoLayout = false };
    private readonly LabelControl _aciklama = Etiket(string.Empty, 9.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly LabelControl _bos = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.GriMetin);
    private readonly bool _yatay;
    private readonly string _deseni;

    /// <param name="yatay">Uzun adlı sıralamalar (işlem, hekim) için yatay çubuk.</param>
    /// <param name="sayiDeseni">Değerin yazılışı, ör. "{V:N0} ₺".</param>
    /// <param name="seriler">Her serinin adı ve rengi; birden fazlaysa altta renk açıklaması görünür.</param>
    public GrafikKutusu(string baslik, bool yatay, string sayiDeseni, params (string Ad, Color Renk)[] seriler) : base(Color.White)
    {
        _yatay = yatay;
        _deseni = sayiDeseni;

        var ust = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.White };
        var yazi = Etiket(baslik, 11.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        yazi.Dock = DockStyle.Left;
        yazi.BackColor = Color.White;
        _aciklama.Dock = DockStyle.Right;
        _aciklama.BackColor = Color.White;
        ust.Controls.Add(yazi);
        ust.Controls.Add(_aciklama);

        _bos.Dock = DockStyle.Fill;
        _bos.BackColor = Color.White;
        _bos.AutoSizeMode = LabelAutoSizeMode.None;
        _bos.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _bos.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _bos.Visible = false;

        _grafik.BorderOptions.Visibility = DefaultBoolean.False;
        _grafik.Legend.Visibility = seriler.Length > 1 ? DefaultBoolean.True : DefaultBoolean.False;
        _grafik.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;
        _grafik.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;
        _grafik.Legend.Direction = LegendDirection.LeftToRight;
        _grafik.Legend.Border.Visibility = DefaultBoolean.False;
        _grafik.Legend.TextColor = Tema.GriMetin;
        _grafik.Legend.Font = new Font("Segoe UI", 9f);
        foreach (var (ad, renk) in seriler)
        {
            var seri = new Series(ad, ViewType.Bar) { ArgumentScaleType = ScaleType.Qualitative };
            var gorunum = (SideBySideBarSeriesView)seri.View;
            gorunum.Color = renk;
            gorunum.BarWidth = seriler.Length > 1 ? 0.7 : 0.55;
            gorunum.FillStyle.FillMode = FillMode.Solid;
            gorunum.Border.Visibility = DefaultBoolean.False;
            seri.CrosshairLabelPattern = seriler.Length > 1 ? "{S}: " + sayiDeseni : "{A}: " + sayiDeseni;
            var etiket = (SideBySideBarSeriesLabel)seri.Label;
            etiket.Position = BarSeriesLabelPosition.Top;
            etiket.TextPattern = sayiDeseni;
            etiket.BackColor = Color.White; // Kılavuz çizgisi yazının içinden geçmesin
            etiket.Border.Visibility = DefaultBoolean.False;
            etiket.LineVisibility = DefaultBoolean.False;
            etiket.TextColor = Tema.KoyuMetin;
            etiket.Font = new Font("Segoe UI", 8.5f);
            etiket.ResolveOverlappingMode = ResolveOverlappingMode.Default;
            _grafik.Series.Add(seri);
        }
        if (_grafik.Diagram is XYDiagram diyagram)
        {
            EksenleriAyarla(diyagram);
            diyagram.Rotated = yatay;
            diyagram.AxisX.Reverse = yatay; // Yatay çubukta ilk satır (en büyük) en üstte olsun
            diyagram.AxisY.GridLines.Visible = !yatay; // Yatay çubukta değer çubuğun ucunda yazar
            diyagram.AxisY.WholeRange.AlwaysShowZeroLevel = true;
            diyagram.AxisY.Label.TextPattern = "{V:N0}";
        }

        Controls.Add(_grafik);
        Controls.Add(_bos);
        Controls.Add(ust);
    }

    /// <summary>Grafik yerine "veri yok" yazısı mı görünüyor (deneme senaryosu kontrol eder).</summary>
    internal bool BosMu => _bos.Visible;

    /// <param name="adlar">Çubukların adları.</param>
    /// <param name="degerler">Her seri için, adlarla aynı sırada değerler.</param>
    /// <param name="bosMesaj">Bütün değerler 0 ise (ya da hiç yoksa) gösterilecek yazı.</param>
    public void Goster(string aciklama, IReadOnlyList<string> adlar, IReadOnlyList<IReadOnlyList<decimal>> degerler, string bosMesaj)
    {
        bool bos = degerler.All(d => d.All(v => v == 0));
        _aciklama.Text = bos ? string.Empty : aciklama;
        _bos.Text = bosMesaj;
        _bos.Visible = bos;
        _grafik.Visible = !bos;

        _grafik.BeginInit(); // Tek seferde çizilsin, dönem değişirken titremesin
        try
        {
            for (int s = 0; s < _grafik.Series.Count; s++)
            {
                var seri = _grafik.Series[s];
                seri.LabelsVisibility = adlar.Count <= EnFazlaEtiketliDilim || _yatay ? DefaultBoolean.True : DefaultBoolean.False;
                seri.Points.Clear();
                for (int i = 0; i < adlar.Count; i++)
                    seri.Points.Add(new SeriesPoint(adlar[i], (double)degerler[s][i]));
            }
            if (_grafik.Diagram is XYDiagram diyagram)
                // Yatay çubukta değer zaten çubuğun ucunda yazar; alttaki sayı ekseni gereksiz kalabalık olur.
                diyagram.AxisY.Visibility = _yatay ? DefaultBoolean.False : DefaultBoolean.True;
        }
        finally
        {
            _grafik.EndInit();
        }
    }

    /// <summary>VetNova'nın sade eksen görünümü: çerçevesiz, soluk kılavuz çizgileri, küçük gri yazılar, her dilime bir ad.</summary>
    internal static void EksenleriAyarla(XYDiagram diyagram)
    {
        diyagram.DefaultPane.BackColor = Color.White;
        diyagram.DefaultPane.BorderVisible = false;
        diyagram.AxisX.GridLines.Visible = false;
        diyagram.AxisX.Tickmarks.Visible = false;
        diyagram.AxisX.Tickmarks.MinorVisible = false;
        diyagram.AxisX.Color = Color.FromArgb(230, 230, 236);
        diyagram.AxisX.Label.TextColor = Tema.GriMetin;
        diyagram.AxisX.Label.Font = new Font("Segoe UI", 8f);
        diyagram.AxisY.Label.Font = new Font("Segoe UI", 8f);
        diyagram.AxisX.Label.ResolveOverlappingOptions.AllowHide = false;
        diyagram.AxisX.QualitativeScaleOptions.AutoGrid = false; // Her çubuk için bir etiket
        diyagram.AxisX.QualitativeScaleOptions.GridSpacing = 1; // Küçük ekranda adlar gizlenmesin
        diyagram.AxisY.GridLines.Color = Color.FromArgb(238, 238, 242);
        diyagram.AxisY.Visibility = DefaultBoolean.True;
        diyagram.AxisY.Color = Color.White;
        diyagram.AxisY.Tickmarks.Visible = false;
        diyagram.AxisY.Tickmarks.MinorVisible = false;
        diyagram.AxisY.Label.TextColor = Tema.GriMetin;
    }
}
