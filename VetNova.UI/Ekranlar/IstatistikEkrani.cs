using System.Globalization;
using DevExpress.XtraEditors;
using VetNova.Business;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Sol menüdeki "İstatistikler" ekranı: dönem seçimi, önceki dönemle karşılaştırmalı 4 sayı kartı ve 4 grafik.
/// </summary>
/// <remarks>
/// Bütün hesaplar IstatistikServisi'ndedir; ekran yalnızca gösterir. Veri her gösterimde ve dönem değişiminde
/// Task.Run içinde okunur. Hızlı tıklamalarda geç gelen eski sonuç, yükleme numarasıyla ayırt edilip atılır.
/// </remarks>
public class IstatistikEkrani : EkranTemeli
{
    private const string OdenenAdi = "Bu faturalardan ödenen";
    private static readonly CultureInfo Turkce = new("tr-TR");

    private static readonly (string Ad, IstatistikDonemi Deger)[] Donemler =
    {
        ("Bu ay", IstatistikDonemi.BuAy),
        ("Son 3 ay", IstatistikDonemi.Son3Ay),
        ("Bu yıl", IstatistikDonemi.BuYil),
    };

    private readonly IstatistikServisi _servis = new();
    private readonly LabelControl _altBaslik = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly Dictionary<IstatistikDonemi, CheckButton> _donemDugmeleri = new();

    // Kart renkleri para grafiğindeki renklerle aynıdır: kesilen mor, ödenen nane.
    private readonly SayiKarti _kesilenKarti = new(Tema.Mor, koyuYazi: false, Simgeler.Faturalar);
    private readonly SayiKarti _odenenKarti = new(Tema.Nane, koyuYazi: true, Simgeler.Faturalar);
    private readonly SayiKarti _muayeneKarti = new(Tema.Lacivert, koyuYazi: false, Simgeler.Muayene);
    private readonly SayiKarti _yeniHastaKarti = new(Tema.Sari, koyuYazi: true, Simgeler.Hastalar);

    private readonly GrafikKutusu _paraGrafigi = new("Kesilen faturalar ve ödenen kısmı", yatay: false, "{V:N0} ₺",
        ("Kesilen fatura", Tema.Mor), (OdenenAdi, Tema.Nane));
    private readonly GrafikKutusu _turGrafigi = new("Türlere göre hasta", yatay: true, "{V:N0}", ("Hasta", Tema.Mor));
    private readonly GrafikKutusu _islemGrafigi = new("En sık yapılan işlemler", yatay: true, "{V:N0}", ("Kez", Tema.Mor));
    private readonly GrafikKutusu _hekimGrafigi = new("Hekime göre muayene", yatay: true, "{V:N0}", ("Muayene", Tema.Mor));

    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Tema.Zemin };
    private int _yuklemeNo;

    public IstatistikEkrani()
    {
        Padding = new Padding(0);
        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(), 0, 0);
        _kok.Controls.Add(Izgara(sutun: 4, satir: 1, _kesilenKarti, _odenenKarti, _muayeneKarti, _yeniHastaKarti), 0, 1);
        _kok.Controls.Add(Izgara(sutun: 2, satir: 2, _paraGrafigi, _turGrafigi, _islemGrafigi, _hekimGrafigi), 0, 2);
        Controls.Add(_kok);

        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    public override string Baslik => "İstatistikler";

    public IstatistikDonemi SeciliDonem { get; private set; } = IstatistikDonemi.BuAy;

    /// <summary>Deneme senaryosu, kayıt olmayan bir tarihi "bugün" sayıp boş dönemi gösterebilsin diye. Normalde null.</summary>
    internal DateTime? DenemeBugunu;

    /// <summary>Şu an ekranda duran veri (deneme senaryosu seçili dönemle karşılaştırır).</summary>
    internal IstatistikOzeti? Gosterilen { get; private set; }

    internal bool GrafiklerBos => _paraGrafigi.BosMu && _turGrafigi.BosMu && _islemGrafigi.BosMu && _hekimGrafigi.BosMu;

    /// <summary>Deneme senaryosunun fareyle tıklayacağı dönem düğmesi.</summary>
    internal Control DonemDugmesi(IstatistikDonemi donem) => _donemDugmeleri[donem];

    public override async Task YenileAsync()
    {
        int no = ++_yuklemeNo;
        var (donem, bugun) = (SeciliDonem, DenemeBugunu);

        IstatistikOzeti ozet;
        try
        {
            ozet = await Task.Run(() => _servis.Getir(donem, bugun));
        }
        catch (Exception hata)
        {
            if (no == _yuklemeNo && !IsDisposed)
                Program.HataGoster(hata);
            return;
        }
        if (no != _yuklemeNo || IsDisposed)
            return; // Bu arada başka dönem seçildi; onun yüklemesi zaten geliyor.

        Goster(ozet);
    }

    private void Goster(IstatistikOzeti o)
    {
        Gosterilen = o;
        _altBaslik.Text = o.Aralik.Baslangic.Year == o.Aralik.SonGun.Year
            ? $"{o.Aralik.Baslangic.ToString("d MMMM", Turkce)} – {o.Aralik.SonGun.ToString("d MMMM yyyy", Turkce)} · oklar önceki dönemin aynı günlerine göre"
            : $"{o.Aralik.Baslangic.ToString("d MMMM yyyy", Turkce)} – {o.Aralik.SonGun.ToString("d MMMM yyyy", Turkce)} · oklar önceki dönemin aynı günlerine göre";

        static string Sayi(decimal s) => s.ToString("N0", Turkce);
        _kesilenKarti.Guncelle(Para(o.Kesilen.Simdiki), "Kesilen fatura", $"{o.FaturaSayisi} fatura · {o.Kesilen.Metin(Para)}");
        _odenenKarti.Guncelle(Para(o.Odenen.Simdiki), OdenenAdi, $"Kalan {Para(o.Kalan)} · {o.Odenen.Metin(Para)}");
        _muayeneKarti.Guncelle(Sayi(o.Muayene.Simdiki), "Muayene", BasHarfiBuyut(o.Muayene.Metin(Sayi)));
        _yeniHastaKarti.Guncelle(Sayi(o.YeniHasta.Simdiki), "Yeni hasta", BasHarfiBuyut(o.YeniHasta.Metin(Sayi)));

        _paraGrafigi.Goster(string.Empty, o.ParaDilimleri.Select(d => d.Ad).ToList(),
            [o.ParaDilimleri.Select(d => d.Kesilen).ToList(), o.ParaDilimleri.Select(d => d.Odenen).ToList()],
            "Bu dönemde kesilen fatura yok.");
        // Aynı hasta birden çok muayeneye gelebilir; bu yüzden toplam, muayene sayısından azdır.
        Doldur(_turGrafigi, o.TureGoreHasta, $"muayeneye gelen {o.TureGoreHasta.Sum(t => t.Sayi)} farklı hasta", "Bu dönemde muayeneye gelen hasta yok.");
        Doldur(_islemGrafigi, o.EnSikIslemler, $"ilk {o.EnSikIslemler.Count}, kaç kez yapıldığı", "Bu dönemde yapılan işlem yok.");
        Doldur(_hekimGrafigi, o.HekimeGoreMuayene, $"toplam {Sayi(o.Muayene.Simdiki)} muayene", "Bu dönemde muayene yok.");
    }

    private static void Doldur(GrafikKutusu kutu, List<GrafikSatiri> satirlar, string aciklama, string bosMesaj)
        => kutu.Goster(aciklama, satirlar.Select(s => s.Ad).ToList(), [satirlar.Select(s => (decimal)s.Sayi).ToList()], bosMesaj);

    private static string BasHarfiBuyut(string metin) => metin.Length == 0 ? metin : char.ToUpper(metin[0], Turkce) + metin[1..];

    // ================= Kurulum =================

    private Control UstSatirOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket("İstatistikler", 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _altBaslik.Dock = DockStyle.Top;
        yazilar.Controls.Add(_altBaslik);
        yazilar.Controls.Add(baslik);

        var dugmeler = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Tema.Zemin, Margin = new Padding(0, 6, 0, 0), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        foreach (var (ad, donem) in Donemler)
        {
            var dugme = new CheckButton { Text = ad, GroupIndex = 1, Checked = donem == SeciliDonem, Width = 96, Height = 34, Margin = new Padding(6, 0, 0, 0) };
            dugme.Appearance.Font = new Font("Segoe UI", 10f);
            dugme.CheckedChanged += async (_, _) =>
            {
                if (!dugme.Checked)
                    return;
                SeciliDonem = donem;
                await YenileAsync();
            };
            _donemDugmeleri[donem] = dugme;
            dugmeler.Controls.Add(dugme);
        }

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(dugmeler, 1, 0);
        return satir;
    }

    /// <summary>Kontrolleri eşit hücrelere dizer; aralarında 14 px boşluk kalır, dış kenarlar sayfa kenarıyla hizalıdır.</summary>
    private static TableLayoutPanel Izgara(int sutun, int satir, params Control[] kontroller)
    {
        var izgara = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = sutun, RowCount = satir, BackColor = Tema.Zemin, Margin = new Padding(0) };
        for (int i = 0; i < sutun; i++)
            izgara.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / sutun));
        for (int i = 0; i < satir; i++)
            izgara.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / satir));
        for (int i = 0; i < kontroller.Length; i++)
        {
            var (x, y) = (i % sutun, i / sutun);
            kontroller[i].Dock = DockStyle.Fill;
            kontroller[i].Margin = new Padding(x == 0 ? 0 : 7, y == 0 ? 4 : 7, x == sutun - 1 ? 0 : 7, satir == 1 ? 10 : y == satir - 1 ? 0 : 7);
            izgara.Controls.Add(kontroller[i], x, y);
        }
        return izgara;
    }

    /// <summary>Küçük pencerede (1280x720) kartlar ve boşluklar küçülür; grafiklere yer kalır.</summary>
    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool kucuk = Height < 720;
        int kenar = kucuk ? 16 : 24;
        _kok.Padding = new Padding(kenar, kucuk ? 8 : 14, kenar, kenar);
        _kok.RowStyles[1].Height = Math.Clamp((int)(Height * 0.2), 120, 170) + 14;
    }
}
