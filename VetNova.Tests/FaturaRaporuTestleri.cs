using System.Text;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using VetNova.Business;
using VetNova.Entities;
using VetNova.UI;

namespace VetNova.Tests;

/// <summary>
/// PDF fatura: veritabanı olmadan, elle hazırlanmış bir faturayla rapor üretilir;
/// sayfa sayısı ve her sayfadaki yazılar (Türkçe harfler, ₺, notlar) kontrol edilir.
/// </summary>
public class FaturaRaporuTestleri
{
    private static FaturaDetayi Fatura(int kalemSayisi, string irk = "Golden Retriever",
        string sahipAdres = "Şehit Mah. Iğdır Sok. No: 3, Elazığ") => new()
    {
        FaturaId = 42, FaturaNo = "VN-2026-000042", Tarih = new DateTime(2026, 12, 18, 14, 5, 0),
        Durum = FaturaDurumu.KismenOdendi, Toplam = 1380, Odenen = 500, Kalan = 880,
        MuayeneId = 7, MuayeneTarihi = new DateTime(2026, 12, 18), Sikayet = "Sol arka bacakta topallama",
        HekimAdi = "Dr. Ahmet Kaya", HastaAdi = "Duman", HastaTuru = "Köpek", Irk = irk,
        SahipAdi = "Can Yıldız", SahipTelefon = "0555 000 00 00", SahipAdres = sahipAdres,
        Kalemler = Enumerable.Range(1, kalemSayisi).Select(i => new FaturaKalemi
        {
            Ad = i == 1 ? "Karprofen 50 mg tablet" : $"İşlem {i}", TurAdi = i == 1 ? "İlaç" : "İşlem",
            Doz = i == 1 ? "2x1, 5 gün" : null, Adet = i == 1 ? 4 : 1, BirimFiyat = i == 1 ? 45 : 100, Tutar = i == 1 ? 180 : 100,
        }).ToList(),
    };

    /// <summary>Raporu oluşturur ve her sayfadaki yazıları ayrı ayrı döndürür.</summary>
    private static List<string> Sayfalar(FaturaDetayi fatura)
    {
        using var rapor = FaturaRaporu.Olustur(fatura, KlinikBilgisi.Varsayilan);
        rapor.CreateDocument();
        return rapor.Pages.Cast<Page>()
            .Select(sayfa => string.Join("\n", BrickSelector.GetBricks(sayfa).Select(b => b.Text)))
            .ToList();
    }

    [Fact]
    public void Normal_fatura_tek_sayfadir_ve_gerekli_bilgileri_icerir()
    {
        var metin = Assert.Single(Sayfalar(Fatura(5)));

        foreach (var beklenen in new[]
                 {
                     "VetNova Veteriner Kliniği (Demo)", "Örnek Mah. Demo Cad. No: 1, Elazığ", "0424 000 00 00",
                     "VN-2026-000042", "18.12.2026", "Can Yıldız", "Duman", "Karprofen 50 mg tablet",
                     "1.380,00 ₺", "500,00 ₺", "880,00 ₺", "Kısmen ödendi",
                     FaturaRaporu.KdvNotu, FaturaRaporu.EgitimNotu,
                 })
            Assert.Contains(beklenen, metin);
    }

    [Fact]
    public void Uzun_fatura_ikinci_sayfaya_gecer_ve_tablo_basligi_tekrarlanir()
    {
        var sayfalar = Sayfalar(Fatura(45));

        Assert.True(sayfalar.Count >= 2, $"Sayfa sayısı: {sayfalar.Count}");
        // Her sayfada tablo başlığı ve eğitim notu var; toplamlar ve KDV notu yalnızca son sayfada.
        Assert.All(sayfalar, s => Assert.Contains("Birim fiyat", s));
        Assert.All(sayfalar, s => Assert.Contains(FaturaRaporu.EgitimNotu, s));
        Assert.DoesNotContain(FaturaRaporu.KdvNotu, sayfalar[0]);
        Assert.Contains(FaturaRaporu.KdvNotu, sayfalar[^1]);
        Assert.Contains("İşlem 45", sayfalar[^1]);
        Assert.DoesNotContain("Can Yıldız", sayfalar[^1]); // Sahip/hasta kutuları yalnızca ilk sayfada
    }

    [Theory]
    [InlineData("Golden Retriever", "Şehit Mah. Iğdır Sok. No: 3, Elazığ")]
    [InlineData("Kırmızı yanaklı su kaplumbağası, uzun ırk adı denemesi", "Kısa Sok. No: 1")]
    [InlineData("Tekir", "Şehit Mah. Iğdır Sok. No: 3, Uzun Apartman Adı Sitesi B Blok Daire 12, Kat 4, Merkez, Elazığ")]
    public void Sahip_ve_hasta_kutulari_her_zaman_ayni_yuksekliktedir(string irk, string adres)
    {
        using var rapor = FaturaRaporu.Olustur(Fatura(3, irk, adres), KlinikBilgisi.Varsayilan);
        rapor.CreateDocument();

        var kutular = BrickSelector.GetBricks(rapor.Pages[0]).OfType<PanelBrick>()
            .Where(b => b.GetType() == typeof(PanelBrick)).ToList(); // Yazı kutuları da PanelBrick türevi; yalnız düz paneller alınır.

        Assert.Equal(2, kutular.Count);
        Assert.Equal(kutular[0].Rect.Height, kutular[1].Rect.Height, 0.5f);
    }

    [Fact]
    public void Pdf_dosyasi_uretilir()
    {
        var pdf = FaturaRaporu.PdfOlustur(Fatura(3), KlinikBilgisi.Varsayilan);

        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
