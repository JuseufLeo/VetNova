using System.Globalization;
using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using VetNova.Business;

namespace VetNova.UI;

/// <summary>
/// Faturanın PDF çıktısı (DevExpress XtraReports, kodla tasarlanmış A4 sayfa).
/// Üstte logo, klinik bilgisi ve fatura bilgileri; ortada kalemler tablosu; altta toplam, ödenen, kalan ve durum.
/// Tutarlar FaturaServisi'nden hazır gelir; rapor hesap yapmaz, yalnızca yazar.
/// </summary>
/// <remarks>
/// Uzun faturalarda tablo ikinci sayfaya geçer: tablo başlığı her sayfada tekrarlanır, sayfa altında
/// fatura no ve "Sayfa 1 / 2" yazar. Alt kenar boşluğu geniş tutulur; DevExpress deneme sürümünün
/// sayfanın en altına yazdığı not, bizim alt bilgi satırlarımızla çakışmaz.
/// </remarks>
public static class FaturaRaporu
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    // Ölçüler inçin yüzde biri cinsindendir (DevExpress varsayılanı). A4 genişliği 827.
    private const int SolSag = 60;
    private const float Genislik = 827 - 2 * SolSag;
    private const string Yazi = "Segoe UI";

    private static readonly Color Mor = Tema.Mor;
    private static readonly Color Koyu = Tema.KoyuMetin;
    private static readonly Color Gri = Tema.GriMetin;
    private static readonly Color AcikMor = Color.FromArgb(240, 238, 255);
    private static readonly Color Cizgi = Color.FromArgb(220, 220, 228);

    public const string KdvNotu = "Fiyatlara KDV dahildir.";
    public const string EgitimNotu = "Bu belge eğitim amaçlıdır, mali değeri yoktur.";

    /// <summary>Tablodaki bir satır: metinler önceden Türkçe biçimde hazırlanır (₺, binlik ayırıcı).</summary>
    public sealed class Satir
    {
        public string Sira { get; init; } = string.Empty;
        public string Hizmet { get; init; } = string.Empty;
        public string Tur { get; init; } = string.Empty;
        public string Doz { get; init; } = string.Empty;
        public string Adet { get; init; } = string.Empty;
        public string BirimFiyat { get; init; } = string.Empty;
        public string Tutar { get; init; } = string.Empty;
    }

    public static string Para(decimal tutar) => $"{tutar.ToString("N2", Turkce)} ₺";

    /// <summary>Faturanın PDF dosyasını bellekte üretir (dosyaya yazmak ve hataları göstermek çağıranın işidir).</summary>
    public static byte[] PdfOlustur(FaturaDetayi fatura, KlinikBilgisi klinik)
    {
        using var rapor = Olustur(fatura, klinik);
        using var akis = new MemoryStream();
        rapor.ExportToPdf(akis, new PdfExportOptions
        {
            DocumentOptions = { Title = $"Fatura {fatura.FaturaNo}", Author = klinik.Ad, Application = "VetNova" },
        });
        return akis.ToArray();
    }

    /// <summary>Raporu oluşturur (testler sayfa sayısını ve metinleri buradan kontrol eder).</summary>
    public static XtraReport Olustur(FaturaDetayi fatura, KlinikBilgisi klinik)
    {
        var rapor = new XtraReport
        {
            PaperKind = DXPaperKind.A4,
            Margins = new DXMargins(SolSag, SolSag, 45, 115),
            Font = new DXFont(Yazi, 9f),
            ForeColor = Koyu,
            DisplayName = $"Fatura {fatura.FaturaNo}",
            DataSource = fatura.Kalemler.Select((k, i) => new Satir
            {
                Sira = (i + 1).ToString(Turkce),
                Hizmet = k.Ad,
                Tur = k.TurAdi,
                Doz = string.IsNullOrWhiteSpace(k.Doz) ? "—" : k.Doz!,
                Adet = k.Adet.ToString(Turkce),
                BirimFiyat = Para(k.BirimFiyat),
                Tutar = Para(k.Tutar),
            }).ToList(),
        };

        var tekSatirStili = new XRControlStyle { Name = "TekSatir", BackColor = Color.FromArgb(250, 250, 253) };
        rapor.StyleSheet.Add(tekSatirStili);

        rapor.Bands.Add(new TopMarginBand { HeightF = 45 });
        rapor.Bands.Add(new BottomMarginBand { HeightF = 115 });
        rapor.Bands.Add(UstBilgi(fatura, klinik));
        rapor.Bands.Add(TabloBasligi());
        rapor.Bands.Add(TabloSatiri());
        rapor.Bands.Add(Toplamlar(fatura));
        rapor.Bands.Add(SayfaAltBilgisi(fatura));
        return rapor;
    }

    // ---------------- Bantlar ----------------

    /// <summary>İlk sayfanın üstü: logo, klinik, "FATURA" başlığı, sahip ve hasta kutuları.</summary>
    private static ReportHeaderBand UstBilgi(FaturaDetayi f, KlinikBilgisi klinik)
    {
        var bant = new ReportHeaderBand { HeightF = 262 };

        bant.Controls.Add(new XRPictureBox
        {
            ImageSource = new ImageSource(Simgeler.Logo),
            Sizing = ImageSizeMode.ZoomImage,
            BoundsF = new RectangleF(0, 0, 58, 58),
        });
        bant.Controls.Add(Etiket(klinik.Ad, 0, 64, 2, 380, 26, 14f, DXFontStyle.Bold, Mor));
        bant.Controls.Add(Etiket(klinik.Adres, 1, 64, 28, 380, 16, 8.5f, renk: Gri));
        bant.Controls.Add(Etiket($"Tel: {klinik.Telefon}", 2, 64, 44, 380, 16, 8.5f, renk: Gri));

        float sagX = Genislik - 260;
        bant.Controls.Add(Etiket("FATURA", 3, sagX, 0, 260, 32, 20f, DXFontStyle.Bold, Koyu, TextAlignment.TopRight));
        bant.Controls.Add(Etiket($"Fatura no: {f.FaturaNo}", 4, sagX, 34, 260, 17, 9f, renk: Koyu, hiza: TextAlignment.TopRight));
        bant.Controls.Add(Etiket($"Tarih: {f.Tarih.ToString("dd.MM.yyyy HH:mm", Turkce)}", 5, sagX, 51, 260, 17, 9f, renk: Koyu, hiza: TextAlignment.TopRight));
        bant.Controls.Add(Etiket($"Durum: {f.DurumAdi}", 6, sagX, 68, 260, 17, 9f, DXFontStyle.Bold, DurumRengi(f), TextAlignment.TopRight));

        bant.Controls.Add(new XRLine { BoundsF = new RectangleF(0, 96, Genislik, 4), ForeColor = Mor, LineWidth = 2 });

        float kutuGenisligi = (Genislik - 20) / 2;
        string?[] sahip =
        [
            f.SahipAdi,
            string.IsNullOrWhiteSpace(f.SahipTelefon) ? null : $"Tel: {f.SahipTelefon}",
            f.SahipAdres,
        ];
        var hastaAdi = string.IsNullOrWhiteSpace(f.Irk) ? $"{f.HastaAdi} ({f.HastaTuru})" : $"{f.HastaAdi} ({f.HastaTuru}, {f.Irk})";
        string?[] hasta =
        [
            hastaAdi,
            $"Muayene: {f.MuayeneTarihi.ToString("dd.MM.yyyy", Turkce)} · {f.HekimAdi}",
            string.IsNullOrWhiteSpace(f.Sikayet) ? null : $"Şikayet: {f.Sikayet}",
        ];

        // İki kutu her zaman aynı boyda: içeriği uzun olanın yüksekliği ikisine de verilir.
        float kutuYuksekligi = Math.Max(KutuEnAzYukseklik,
            Math.Max(KutuIcerikYuksekligi(kutuGenisligi, sahip), KutuIcerikYuksekligi(kutuGenisligi, hasta)));
        bant.Controls.Add(BilgiKutusu("SAHİP", 0, 112, kutuGenisligi, kutuYuksekligi, sahip));
        bant.Controls.Add(BilgiKutusu("HASTA", kutuGenisligi + 20, 112, kutuGenisligi, kutuYuksekligi, hasta));
        return bant;
    }

    /// <summary>Kalemler tablosunun başlığı; uzun faturada her sayfada tekrarlanır.</summary>
    private static GroupHeaderBand TabloBasligi()
    {
        var bant = new GroupHeaderBand { HeightF = 28, RepeatEveryPage = true };
        var tablo = Tablo(28, AcikMor, DXFontStyle.Bold, Mor,
            "#", "Hizmet", "Tür", "Doz", "Adet", "Birim fiyat", "Tutar");
        tablo.Borders = BorderSide.None;
        bant.Controls.Add(tablo);
        return bant;
    }

    private static DetailBand TabloSatiri()
    {
        var bant = new DetailBand { HeightF = 26, OddStyleName = "TekSatir" };
        var tablo = Tablo(26, Color.Transparent, DXFontStyle.Regular, Koyu,
            "[Sira]", "[Hizmet]", "[Tur]", "[Doz]", "[Adet]", "[BirimFiyat]", "[Tutar]");
        tablo.Borders = BorderSide.Bottom;
        tablo.BorderColor = Cizgi;
        bant.Controls.Add(tablo);
        return bant;
    }

    /// <summary>Tablonun altı: toplam, ödenen, kalan ve durum; altında KDV notu.</summary>
    private static ReportFooterBand Toplamlar(FaturaDetayi f)
    {
        var bant = new ReportFooterBand { HeightF = 142, KeepTogether = true };
        float x = Genislik - 280;
        float y = 14;
        (string Baslik, string Deger, bool Kalin, Color Renk)[] satirlar =
        {
            ("Toplam", Para(f.Toplam), true, Koyu),
            ("Ödenen", Para(f.Odenen), false, Koyu),
            ("Kalan", Para(f.Kalan), true, f.Kalan > 0 ? Tema.Mercan : Koyu),
            ("Durum", f.DurumAdi, true, DurumRengi(f)),
        };
        int sira = 100;
        foreach (var (baslik, deger, kalin, renk) in satirlar)
        {
            var stil = kalin ? DXFontStyle.Bold : DXFontStyle.Regular;
            bant.Controls.Add(Etiket(baslik, sira++, x, y, 120, 22, 10f, stil, Gri));
            bant.Controls.Add(Etiket(deger, sira++, x + 120, y, 160, 22, 10f, stil, renk, TextAlignment.TopRight));
            y += 24;
        }
        bant.Controls.Add(new XRLine { BoundsF = new RectangleF(x, 60, 280, 2), ForeColor = Cizgi });
        bant.Controls.Add(Etiket(KdvNotu, sira, 0, y + 8, Genislik, 18, 8.5f, DXFontStyle.Italic, Gri));
        return bant;
    }

    /// <summary>Her sayfanın altı: eğitim notu, fatura no ve sayfa numarası.</summary>
    private static PageFooterBand SayfaAltBilgisi(FaturaDetayi f)
    {
        var bant = new PageFooterBand { HeightF = 40 };
        bant.Controls.Add(new XRLine { BoundsF = new RectangleF(0, 2, Genislik, 2), ForeColor = Cizgi });
        bant.Controls.Add(Etiket(EgitimNotu, 200, 0, 10, 420, 18, 8.5f, DXFontStyle.Bold, Gri));
        bant.Controls.Add(new XRPageInfo
        {
            BoundsF = new RectangleF(Genislik - 260, 10, 260, 18),
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = $"{f.FaturaNo} · Sayfa {{0}} / {{1}}",
            TextAlignment = TextAlignment.TopRight,
            Font = new DXFont(Yazi, 8.5f),
            ForeColor = Gri,
        });
        return bant;
    }

    // ---------------- Yardımcılar ----------------

    private static Color DurumRengi(FaturaDetayi f) => f.Durum switch
    {
        Entities.FaturaDurumu.Odendi => Color.FromArgb(16, 135, 107),
        Entities.FaturaDurumu.KismenOdendi => Color.FromArgb(138, 90, 0),
        _ => Tema.Mercan,
    };

    private static XRLabel Etiket(string metin, int sira, float x, float y, float genislik, float yukseklik, float punto,
                                  DXFontStyle stil = DXFontStyle.Regular, Color? renk = null, TextAlignment hiza = TextAlignment.TopLeft)
        => new()
        {
            Name = $"etiket{sira}",
            Text = metin,
            BoundsF = new RectangleF(x, y, genislik, yukseklik),
            Font = new DXFont(Yazi, punto, stil),
            ForeColor = renk ?? Koyu,
            TextAlignment = hiza,
            Padding = new PaddingInfo(0, 0, 0, 0),
            WordWrap = false,
        };

    private const float KutuEnAzYukseklik = 136;
    private const float KutuUstBosluk = 30, KutuAltBosluk = 12, KutuSatirArasi = 3;

    /// <summary>Kutudaki bir satırın yazı tipi: ilk satır (ad) büyük ve kalın, diğerleri küçük ve gri.</summary>
    private static (float Punto, bool Kalin, float EnAzYukseklik) SatirBicimi(bool ilk)
        => ilk ? (11f, true, 22f) : (8.5f, false, 17f);

    /// <summary>
    /// Bir satırın kutu genişliğinde kaç birim (1/100 inç) yer tutacağını ölçer. Uzun ad, adres veya şikayet
    /// alt satıra geçtiğinde yükseklik artar; az tahmin edip yazıyı kesmemek için 2 birim pay bırakılır.
    /// </summary>
    private static float SatirYuksekligi(string metin, float genislik, bool ilk)
    {
        var (punto, kalin, enAz) = SatirBicimi(ilk);
        using var resim = new Bitmap(1, 1);
        using var g = Graphics.FromImage(resim);
        g.PageUnit = GraphicsUnit.Inch;
        using var yaziTipi = new Font(Yazi, punto, kalin ? FontStyle.Bold : FontStyle.Regular);
        float olculen = g.MeasureString(metin, yaziTipi, new SizeF((genislik - 24) / 100f, 100f)).Height * 100f;
        return Math.Max(enAz, MathF.Ceiling(olculen) + 2);
    }

    private static IEnumerable<string> DoluSatirlar(string?[] satirlar)
        => satirlar.Where(s => !string.IsNullOrWhiteSpace(s))!;

    /// <summary>Kutunun içeriğine göre gereken yükseklik (başlık, satırlar ve alt boşluk dahil).</summary>
    private static float KutuIcerikYuksekligi(float genislik, string?[] satirlar)
        => KutuUstBosluk + KutuAltBosluk
           + DoluSatirlar(satirlar).Select((s, i) => SatirYuksekligi(s, genislik, i == 0) + KutuSatirArasi).Sum();

    /// <summary>Açık mor zeminli, başlıklı bilgi kutusu (sahip / hasta). Boş satırlar atlanır.</summary>
    private static XRPanel BilgiKutusu(string baslik, float x, float y, float genislik, float yukseklik, string?[] satirlar)
    {
        var panel = new XRPanel
        {
            BoundsF = new RectangleF(x, y, genislik, yukseklik),
            BackColor = AcikMor,
            Borders = BorderSide.None,
        };
        panel.Controls.Add(new XRLabel
        {
            Text = baslik, BoundsF = new RectangleF(12, 10, genislik - 24, 16),
            Font = new DXFont(Yazi, 8f, DXFontStyle.Bold), ForeColor = Mor, Padding = new PaddingInfo(0, 0, 0, 0),
        });
        float satirY = KutuUstBosluk;
        bool ilk = true;
        foreach (var satir in DoluSatirlar(satirlar))
        {
            // Uzun ad (ör. "Kırmızı yanaklı su kaplumbağası"), adres veya şikayet alt satıra geçer:
            // satırın yüksekliği önceden ölçülür, böylece iki kutu aynı boyda tutulabilir.
            var (punto, kalin, _) = SatirBicimi(ilk);
            float h = SatirYuksekligi(satir, genislik, ilk);
            panel.Controls.Add(new XRLabel
            {
                Text = satir, BoundsF = new RectangleF(12, satirY, genislik - 24, h),
                Font = new DXFont(Yazi, punto, kalin ? DXFontStyle.Bold : DXFontStyle.Regular),
                ForeColor = ilk ? Koyu : Gri, WordWrap = true, CanGrow = false, Padding = new PaddingInfo(0, 0, 0, 0),
            });
            satirY += h + KutuSatirArasi;
            ilk = false;
        }
        return panel;
    }

    /// <summary>
    /// Kalemler tablosu (başlık ya da satır). Hücre metni "[Alan]" ise veriye bağlanır, değilse sabit yazıdır.
    /// Sütun genişlikleri: # | Hizmet | Tür | Doz | Adet | Birim fiyat | Tutar.
    /// </summary>
    private static XRTable Tablo(float yukseklik, Color zemin, DXFontStyle stil, Color yaziRengi, params string[] hucreler)
    {
        float[] oranlar = { 0.05f, 0.33f, 0.09f, 0.17f, 0.07f, 0.145f, 0.145f };
        var tablo = new XRTable { BoundsF = new RectangleF(0, 0, Genislik, yukseklik), BackColor = zemin };
        tablo.BeginInit();
        var satir = new XRTableRow();
        for (int i = 0; i < hucreler.Length; i++)
        {
            bool sayi = i is 0 or 4 or 5 or 6;
            var hucre = new XRTableCell
            {
                WidthF = Genislik * oranlar[i],
                Font = new DXFont(Yazi, 9f, stil),
                ForeColor = yaziRengi,
                Padding = new PaddingInfo(6, 6, 0, 0),
                TextAlignment = sayi ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft,
                CanGrow = true,
                WordWrap = true,
            };
            if (hucreler[i].StartsWith('['))
                hucre.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", hucreler[i]));
            else
                hucre.Text = hucreler[i];
            satir.Cells.Add(hucre);
        }
        tablo.Rows.Add(satir);
        tablo.EndInit();
        return tablo;
    }
}
