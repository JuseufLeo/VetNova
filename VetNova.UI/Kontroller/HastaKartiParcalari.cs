using System.Globalization;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Hasta kartının büyük mor kartı: pati avatarı, hayvanın adı ve kayıt numarası, kimlik satırı
/// (tür · ırk · cinsiyet · yaş) ve altında alerji / aşı uyarı etiketleri. KartPaneli'nden türer.
/// </summary>
public class ProfilKarti : KartPaneli
{
    private HastaKartiBilgileri? _bilgi;

    public ProfilKarti() : base(Tema.Mor, koyuYazi: false) { }

    public void Guncelle(HastaKartiBilgileri bilgi)
    {
        _bilgi = bilgi;
        Invalidate();
    }

    protected override void IcerikCiz(Graphics g, Rectangle alan)
    {
        if (_bilgi is null)
            return;
        var hayvan = _bilgi.Hayvan;

        // Avatar: sarı yuvarlak kare içinde pati simgesi
        int avatar = Math.Min((int)(92 * Olcek), alan.Height);
        var avatarAlani = new Rectangle(alan.X, alan.Y + (alan.Height - avatar) / 2, avatar, avatar);
        Cizim.YuvarlakDoldur(g, avatarAlani, (int)(14 * Olcek), Tema.Sari);
        int simge = avatar / 2;
        using (var pati = Cizim.SimgeResmi(Simgeler.Hastalar, simge, Tema.KoyuMetin))
            g.DrawImage(pati, avatarAlani.X + (avatar - simge) / 2, avatarAlani.Y + (avatar - simge) / 2);

        int x = avatarAlani.Right + (int)(18 * Olcek);
        int genislik = alan.Right - x;
        using var adYazi = Yazi(22f, FontStyle.Bold);
        using var noYazi = Yazi(10f);
        using var satirYazi = Yazi(10.5f);
        using var etiketYazi = Yazi(9f, yariKalin: true);

        int adH = adYazi.Height;
        int satirH = satirYazi.Height;
        int etiketH = etiketYazi.Height + (int)(8 * Olcek);
        int toplam = adH + 4 + satirH + 8 + etiketH;
        int y = alan.Y + Math.Max(0, (alan.Height - toplam) / 2);

        // Ad ve kayıt numarası (#0042)
        var adGenislik = Math.Min(TextRenderer.MeasureText(g, hayvan.Ad, adYazi, Size.Empty, TextFormatFlags.NoPadding).Width, genislik);
        Metin(g, hayvan.Ad, adYazi, Color.White, new Rectangle(x, y, adGenislik, adH));
        if (adGenislik + 60 < genislik)
            Metin(g, $"#{hayvan.Id:D4}", noYazi, Soluk(Color.White, 190),
                new Rectangle(x + adGenislik + 8, y + adH - noYazi.Height - 3, 80, noYazi.Height + 2));
        y += adH + 4;

        Metin(g, _bilgi.KimlikSatiri, satirYazi, Soluk(Color.White, 225), new Rectangle(x, y, genislik, satirH));
        y += satirH + 8;

        // Uyarı etiketleri: alerji (beyaz zemin, kırmızı yazı), gecikmiş aşı (kırmızı), yaklaşan aşı (sarı)
        var etiketler = new List<(string Metin, Color Zemin, Color Yazi)>();
        if (!string.IsNullOrWhiteSpace(hayvan.Alerjiler))
            etiketler.Add(($"⚠ Alerji: {hayvan.Alerjiler}", Color.White, Tema.Mercan));
        foreach (var uyari in _bilgi.AsiUyarilari)
            etiketler.Add((uyari.Metin, uyari.Gecikmis ? Tema.Mercan : Tema.Sari, uyari.Gecikmis ? Color.White : Tema.KoyuMetin));
        // Uyarı yoksa durum yazılır. Hiç aşı kaydı olmayan hayvana "aşıları güncel" denmez (yanıltıcı olur).
        if (_bilgi.AsiUyarilari.Count == 0)
        {
            var asiDurumu = hayvan.AsiKayitlari.Count == 0 ? "Aşı kaydı yok" : "Aşıları güncel";
            var metin = etiketler.Count == 0 ? $"Alerji kaydı yok · {asiDurumu}" : asiDurumu;
            etiketler.Add((metin, Color.FromArgb(70, 255, 255, 255), Color.White));
        }

        int ex = x;
        for (int i = 0; i < etiketler.Count; i++)
        {
            var (metin, zemin, renk) = etiketler[i];
            int w = TextRenderer.MeasureText(g, metin, etiketYazi, Size.Empty, TextFormatFlags.NoPadding).Width + 14;
            bool sonuncu = i == etiketler.Count - 1;
            // Sığmayan etiketler "+2" gibi tek bir etikette toplanır (taşma olmaz).
            if (ex + w > alan.Right || (!sonuncu && ex + w + 40 > alan.Right))
            {
                int kalan = etiketler.Count - i;
                if (ex + 36 <= alan.Right)
                    RozetCiz(g, $"+{kalan}", etiketYazi, new Point(ex, y), Color.FromArgb(70, 255, 255, 255), Color.White, etiketH);
                break;
            }
            ex += RozetCiz(g, metin, etiketYazi, new Point(ex, y), zemin, renk, etiketH) + 6;
        }
    }
}

/// <summary>Hasta kartındaki küçük renkli kart: üstte başlık, ortada büyük değer, altta açıklama (ör. Kilo / 4,2 kg / Normal aralıkta).</summary>
public class BilgiKarti : KartPaneli
{
    private string _baslik, _deger = "—", _aciklama = string.Empty;

    public BilgiKarti(string baslik, Color renk, bool koyuYazi) : base(renk, koyuYazi) => _baslik = baslik;

    public void Guncelle(string deger, string aciklama)
    {
        (_deger, _aciklama) = (deger, aciklama);
        Invalidate();
    }

    protected override void IcerikCiz(Graphics g, Rectangle alan)
    {
        using var baslik = Yazi(10f, yariKalin: true);
        using var deger = Yazi(26f, FontStyle.Bold);
        using var aciklama = Yazi(9.5f);
        Metin(g, _baslik, baslik, Soluk(YaziRengi, 220), new Rectangle(alan.X, alan.Y, alan.Width, baslik.Height));
        int h = TextRenderer.MeasureText(_aciklama, aciklama).Height;
        Metin(g, _aciklama, aciklama, Soluk(YaziRengi), new Rectangle(alan.X, alan.Bottom - h, alan.Width, h));
        int dh = deger.Height;
        int ortaY = alan.Y + baslik.Height + (alan.Height - baslik.Height - h - dh) / 2;
        Metin(g, _deger, deger, YaziRengi, new Rectangle(alan.X - 2, ortaY, alan.Width, dh));
    }
}

/// <summary>
/// "Önceki ziyaretler" listesindeki bir ziyaret kartı: tarih, ziyaret türü, şikayet, ücret ve ödeme durumu;
/// altında tanı, tedavi, sonuç ve hekim. Yüksekliği metin uzunluğuna göre hesaplanır (uzun tedavi metni kesilmez).
/// </summary>
public class ZiyaretKarti : Control
{
    private static readonly CultureInfo Turkce = new("tr-TR");
    private static readonly Font TarihYazi = new("Segoe UI Semibold", 10f);
    private static readonly Font SikayetYazi = new("Segoe UI Semibold", 10.5f);
    private static readonly Font EtiketYazi = new("Segoe UI", 9f);
    private static readonly Font DegerYazi = new("Segoe UI", 9.5f);
    private static readonly Font UcretYazi = new("Segoe UI", 11f, FontStyle.Bold);
    private static readonly Font RozetYazi = new("Segoe UI Semibold", 8.5f);
    private const int Kenar = 14, EtiketGenisligi = 64, UstSatir = 26, SatirArasi = 3;
    private const TextFormatFlags Kaydir = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;

    private readonly Muayene _muayene;
    private readonly (string Baslik, string Deger)[] _satirlar;

    public ZiyaretKarti(Muayene muayene)
    {
        _muayene = muayene;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Color.White;

        _satirlar = new[]
        {
            ("Tanı", muayene.Tani),
            ("Tedavi", muayene.Tedavi ?? KalemOzeti(muayene)),
            ("Sonuç", muayene.Sonuc),
        }
        .Where(s => !string.IsNullOrWhiteSpace(s.Item2))
        .Select(s => (s.Item1, s.Item2!))
        .ToArray();
    }

    /// <summary>Verilen genişlikte kartın tüm metni sığacak yükseklik.</summary>
    public int YukseklikHesapla(int genislik)
    {
        int degerGenisligi = Math.Max(80, genislik - 2 * Kenar - EtiketGenisligi);
        int h = Kenar + UstSatir + 6;
        foreach (var (_, deger) in _satirlar)
            h += TextRenderer.MeasureText(deger, DegerYazi, new Size(degerGenisligi, int.MaxValue), Kaydir).Height + SatirArasi;
        h += 6 + EtiketYazi.Height + Kenar;
        return h;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var kutu = new Rectangle(0, 0, Width - 1, Height - 1);
        Cizim.YuvarlakDoldur(g, kutu, 10, Color.FromArgb(248, 248, 252));
        using (var kalem = new Pen(Cizgi))
        using (var yol = Cizim.YuvarlakDikdortgen(kutu, 10))
            g.DrawPath(kalem, yol);

        int x = Kenar, y = Kenar, sag = Width - Kenar;

        // Sağ üst: ücret ve ödeme durumu
        var ucret = $"{_muayene.ToplamTutar().ToString("N0", Turkce)} ₺";
        int ucretW = TextRenderer.MeasureText(ucret, UcretYazi).Width;
        TextRenderer.DrawText(g, ucret, UcretYazi, new Rectangle(sag - ucretW, y, ucretW, UstSatir), Tema.KoyuMetin,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        var (odemeMetni, odemeRengi) = OdemeDurumu(_muayene.Fatura);
        int odemeW = TextRenderer.MeasureText(odemeMetni, EtiketYazi).Width;
        int odemeX = sag - ucretW - 10 - odemeW;
        TextRenderer.DrawText(g, odemeMetni, EtiketYazi, new Rectangle(odemeX, y, odemeW, UstSatir), odemeRengi,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Sol üst: tarih · tür etiketi · şikayet
        var tarih = _muayene.Tarih.ToString("dd.MM.yyyy", Turkce);
        int tarihW = TextRenderer.MeasureText(tarih, TarihYazi).Width;
        TextRenderer.DrawText(g, tarih, TarihYazi, new Rectangle(x, y, tarihW, UstSatir), Tema.GriMetin, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        int rx = x + tarihW + 10;
        var (turAdi, turZemin, turYazi) = ZiyaretTuru(_muayene);
        rx += RozetCiz(g, turAdi, RozetYazi, new Point(rx, y + 2), turZemin, turYazi, UstSatir - 4) + 10;
        TextRenderer.DrawText(g, _muayene.Sikayet ?? "Şikayet belirtilmedi", SikayetYazi,
            new Rectangle(rx, y, Math.Max(0, odemeX - 12 - rx), UstSatir), Tema.KoyuMetin,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        y += UstSatir + 6;

        // Tanı / Tedavi / Sonuç: etiket solda, metin sağda (gerekirse birkaç satıra kırılır)
        int degerX = x + EtiketGenisligi;
        int degerGenisligi = Math.Max(80, sag - degerX);
        foreach (var (baslik, deger) in _satirlar)
        {
            int h = TextRenderer.MeasureText(deger, DegerYazi, new Size(degerGenisligi, int.MaxValue), Kaydir).Height;
            TextRenderer.DrawText(g, baslik, EtiketYazi, new Rectangle(x, y + 1, EtiketGenisligi, h), Tema.GriMetin, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, deger, DegerYazi, new Rectangle(degerX, y, degerGenisligi, h), Tema.KoyuMetin, Kaydir);
            y += h + SatirArasi;
        }

        y += 6;
        var hekim = _muayene.Veteriner is null ? "Hekim belirtilmedi" : _muayene.Veteriner.GosterimAdi();
        TextRenderer.DrawText(g, $"Hekim: {hekim}", EtiketYazi, new Rectangle(x, y, sag - x, EtiketYazi.Height), Tema.GriMetin,
            TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    /// <summary>Randevunun türü; randevusuz gelenler "Acil" olarak gösterilir.</summary>
    private static (string Ad, Color Zemin, Color Yazi) ZiyaretTuru(Muayene m) => m.Randevu?.Tur switch
    {
        RandevuTuru.Asi => ("Aşı", Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
        RandevuTuru.Operasyon => ("Operasyon", Color.FromArgb(253, 228, 224), Tema.Mercan),
        RandevuTuru.Muayene => ("Muayene", AcikMor, Tema.Mor),
        _ => ("Acil", Color.FromArgb(253, 228, 224), Tema.Mercan),
    };

    private static (string Metin, Color Renk) OdemeDurumu(Fatura? fatura) => fatura?.Durum switch
    {
        FaturaDurumu.Odendi => ("Ödendi", Color.FromArgb(16, 135, 107)),
        FaturaDurumu.KismenOdendi => ($"Kalan {fatura.Kalan.ToString("N0", Turkce)} ₺", Color.FromArgb(138, 90, 0)),
        FaturaDurumu.Odenmedi => ("Ödenmedi", Tema.Mercan),
        _ => ("Fatura yok", Tema.GriMetin),
    };

    /// <summary>Tedavi yazılmamışsa yapılan işlem ve ilaçlar gösterilir.</summary>
    private static string? KalemOzeti(Muayene m)
        => m.Kalemler.Count == 0 ? null : string.Join(", ", m.Kalemler.Select(k => k.Hizmet?.Ad).Where(a => a is not null));
}
