using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Sol menüdeki "Aşılar ve hatırlatmalar" ekranı: üstte geciken / yaklaşan / güncel sayıları, altta süzülebilen aşı listesi,
/// sağda seçilen aşı için hatırlatma paneli (AsilarEkrani.Hatirlatma.cs).
/// Her hayvan ve aşı için yalnızca en son kayıt görünür; durumlar AsiServisi'nden hazır gelir, ekran hesap yapmaz.
/// </summary>
/// <remarks>
/// Veri her gösterimde Task.Run içinde okunur (arayüz donmaz). Hızlı filtre değişikliklerinde geç gelen eski
/// sonuç, yükleme numarasıyla ayırt edilip atılır.
/// </remarks>
public partial class AsilarEkrani : EkranTemeli
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private static readonly (string Ad, AsiDurumu[] Deger)[] DurumSecenekleri =
    {
        ("Tüm durumlar", []),
        ("Gecikti ve yaklaşıyor", [AsiDurumu.Gecikti, AsiDurumu.Yaklasiyor]),
        ("Gecikti", [AsiDurumu.Gecikti]),
        ("Yaklaşıyor", [AsiDurumu.Yaklasiyor]),
        ("Güncel", [AsiDurumu.Guncel]),
    };

    private const int HatirlatilacaklarSirasi = 1; // "Gecikti ve yaklaşıyor"

    private readonly AsiServisi _servis = new();

    private readonly LabelControl _altBaslik = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly TextEdit _arama = new();
    private readonly ComboBoxEdit _durumFiltresi = new();
    private readonly AsiSayiKarti[] _kartlar =
    {
        new(AsiDurumu.Gecikti, Tema.Mercan, "Zamanı geçmiş"),
        new(AsiDurumu.Yaklasiyor, Tema.Sari, $"{AsiDurumKurali.YaklasanGun} gün içinde"),
        new(AsiDurumu.Guncel, Tema.Nane, "Hatırlatma gerekmiyor"),
    };
    private readonly GridControl _tablo = new() { Dock = DockStyle.Fill };
    private readonly GridView _gorunum;
    private readonly LabelControl _bosMesaj = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly SimpleButton _yeniKayit = AnaDugme("+  Yeni aşı kaydı");
    private readonly System.Windows.Forms.Timer _aramaZamanlayici = new() { Interval = 250 };
    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Tema.Zemin };

    private int _listeYuklemeNo;
    private int? _secilecekId;
    private AsiListesiSatiri? _secili;
    private bool _listeDolduruluyor, _filtreSessiz, _kayitAciliyor, _secimBekliyor;

    public AsilarEkrani()
    {
        _gorunum = new GridView(_tablo);

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(), 0, 0);
        _kok.Controls.Add(KartSatiriOlustur(), 0, 1);

        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 410));
        govde.Controls.Add(ListeOlustur(), 0, 0);
        govde.Controls.Add(HatirlatmaPaneliOlustur(), 1, 0);
        _kok.Controls.Add(govde, 0, 2);
        Padding = new Padding(0);
        Controls.Add(_kok);

        _arama.EditValueChanged += (_, _) => { if (_filtreSessiz) return; _aramaZamanlayici.Stop(); _aramaZamanlayici.Start(); };
        _aramaZamanlayici.Tick += async (_, _) => { _aramaZamanlayici.Stop(); await YenileAsync(); };
        _durumFiltresi.SelectedIndexChanged += async (_, _) => { if (!_filtreSessiz) await YenileAsync(); };

        Resize += (_, _) => Olcekle();
        Olcekle();
        PaneliGoster();
    }

    public override string Baslik => "Aşılar ve hatırlatmalar";

    /// <summary>Ekran her gösterildiğinde liste ve sayılar arka planda yeniden okunur.</summary>
    public override async Task YenileAsync()
    {
        int no = ++_listeYuklemeNo;
        var durumlar = DurumSecenekleri[Math.Max(0, _durumFiltresi.SelectedIndex)].Deger;
        var aranan = _arama.Text;

        AsiListesi liste;
        try
        {
            liste = await Task.Run(() => _servis.ListeGetir(aranan, durumlar));
        }
        catch (Exception hata)
        {
            if (no == _listeYuklemeNo && !IsDisposed)
                Program.HataGoster(hata);
            return;
        }
        if (no != _listeYuklemeNo || IsDisposed)
            return; // Bu arada filtre değişti; yeni yükleme zaten geliyor.

        foreach (var kart in _kartlar)
        {
            kart.Guncelle(liste.Sayilar[kart.Durum]);
            kart.SeciliYap(durumlar is [var tek] && tek == kart.Durum);
        }

        var satirlar = liste.Satirlar;
        _listeDolduruluyor = true;
        try
        {
            _tablo.DataSource = satirlar;
            SatiraOdaklan(satirlar);
        }
        finally
        {
            _listeDolduruluyor = false;
        }

        bool suzuldu = !string.IsNullOrWhiteSpace(aranan) || durumlar.Length > 0;
        _altBaslik.Text = suzuldu ? $"Filtreye uyan {satirlar.Count} aşı kaydı" : $"{satirlar.Count} aşı kaydı";
        _bosMesaj.Text = suzuldu ? "Bu arama ve filtreye uyan aşı kaydı bulunamadı." : "Henüz aşı kaydı yok.";
        _bosMesaj.Visible = satirlar.Count == 0;
        PaneliGoster();
    }

    /// <summary>
    /// Ana ekrandaki "Hatırlatma hazırla" için: arama temizlenir, liste geciken ve yaklaşan aşılara süzülür.
    /// Ekran gösterilmeden önce çağrılır; veri, gösterimdeki tek yüklemeyle okunur.
    /// </summary>
    public void HatirlatilacaklariSuz()
    {
        _filtreSessiz = true;
        try
        {
            _arama.Text = string.Empty;
            _aramaZamanlayici.Stop();
            _durumFiltresi.SelectedIndex = HatirlatilacaklarSirasi;
        }
        finally
        {
            _filtreSessiz = false;
        }
    }

    /// <summary>
    /// Yenilenen listede seçili kaydı yeniden bulur. Kayıt süzüldüğü için listede yoksa hiçbir satır seçili olmaz;
    /// ama panelde yazılan ya da hazır bir hatırlatma varsa panel o hastada kalır (arama yapmak metni silmesin).
    /// </summary>
    private void SatiraOdaklan(List<AsiListesiSatiri> satirlar)
    {
        int? id = _secilecekId ?? _secili?.AsiKaydiId;
        _secilecekId = null;
        int sira = id is null ? -1 : satirlar.FindIndex(s => s.AsiKaydiId == id);
        _gorunum.FocusedRowHandle = sira >= 0 ? _gorunum.GetRowHandle(sira) : GridControl.InvalidRowHandle;
        if (sira >= 0)
            _secili = satirlar[sira];
        else if (_taslak is null && !_yaziyor)
            _secili = null;
    }

    private void SecimiIsle()
    {
        if (_listeDolduruluyor || _secimBekliyor || !IsHandleCreated)
            return;
        _secimBekliyor = true;
        BeginInvoke(() =>
        {
            try
            {
                SatirDegisti();
            }
            finally
            {
                _secimBekliyor = false;
            }
        });
    }

    private bool SeciliMi(int satirNo)
        => _secili is not null && (_gorunum.GetRow(satirNo) as AsiListesiSatiri)?.AsiKaydiId == _secili.AsiKaydiId;

    /// <summary>
    /// Listede başka satır seçildi. Panelde düzenlenmiş ama onaylanmamış metin varsa önce sorulur;
    /// "Hayır" denirse seçim eski satıra döner. Yapay zeka yazıyorsa istek iptal edilir.
    /// </summary>
    private void SatirDegisti()
    {
        if (IsDisposed || _gorunum.GetFocusedRow() is not AsiListesiSatiri satir || satir.AsiKaydiId == _secili?.AsiKaydiId)
            return;
        if (!DuzenlemelerBirakilsinMi())
        {
            _listeDolduruluyor = true;
            try
            {
                SatiraOdaklan((List<AsiListesiSatiri>)_tablo.DataSource);
            }
            finally
            {
                _listeDolduruluyor = false;
            }
            return;
        }
        TaslagiBirak();
        _secili = satir;
        PaneliGoster();
    }

    /// <summary>
    /// "Yeni aşı kaydı": seçenekler arka planda okunur, sonra form açılır. Kaydedilince liste ve sayılar yenilenir.
    /// </summary>
    private async Task YeniKayitAsync()
    {
        if (_kayitAciliyor)
            return;
        _kayitAciliyor = true;
        _yeniKayit.Enabled = false;
        try
        {
            var secenekler = await Task.Run(AsiKaydiFormu.SecenekleriOku);
            if (IsDisposed)
                return;
            using var form = new AsiKaydiFormu(secenekler, _secili?.HayvanId, _secili?.AsiId);
            if (form.ShowDialog(FindForm()) != DialogResult.OK)
                return;
            if (!_yaziyor && !Duzenlendi)
            {
                TaslagiBirak(); // Eski taslak artık güncel olmayabilir; yeni kayıt seçili gelsin
                _secilecekId = form.KaydedilenId;
            }
            await YenileAsync();
            _altBaslik.Text = $"✓ {form.KayitOzeti}";
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _kayitAciliyor = false;
            _yeniKayit.Enabled = true;
        }
    }

    // ================= Kurulum =================

    private Control UstSatirOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket(Baslik, 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _altBaslik.Dock = DockStyle.Top;
        yazilar.Controls.Add(_altBaslik);
        yazilar.Controls.Add(baslik);

        _arama.Properties.NullValuePrompt = "Hasta, sahip veya aşı ara";
        _arama.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _arama.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _arama.Margin = new Padding(12, 6, 8, 0);
        _arama.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Down)
                return;
            _tablo.Focus();
            SecimiIsle(); // Henüz seçim yoksa ilk satır seçilsin
            e.Handled = true;
        };

        _durumFiltresi.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _durumFiltresi.Properties.Items.AddRange(DurumSecenekleri.Select(s => s.Ad).ToArray());
        _durumFiltresi.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _durumFiltresi.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _durumFiltresi.Margin = new Padding(0, 6, 0, 0);
        _durumFiltresi.SelectedIndex = 0; // Olaylar kurucuda daha sonra bağlanır; burada yükleme başlamaz.

        _yeniKayit.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        _yeniKayit.Margin = new Padding(0, 4, 0, 0);
        _yeniKayit.Click += async (_, _) => await YeniKayitAsync();

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(_arama, 1, 0);
        satir.Controls.Add(_durumFiltresi, 2, 0);
        satir.Controls.Add(_yeniKayit, 3, 0);
        return satir;
    }

    private Control KartSatiriOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = _kartlar.Length, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        for (int i = 0; i < _kartlar.Length; i++)
        {
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / _kartlar.Length));
            var kart = _kartlar[i];
            kart.Dock = DockStyle.Fill;
            kart.Margin = new Padding(i == 0 ? 0 : 7, 4, i == _kartlar.Length - 1 ? 0 : 7, 8);
            kart.Click += (_, _) =>
            {
                // Karta tıklamak listeyi o duruma süzer; aynı karta yeniden tıklamak filtreyi kaldırır.
                int sira = Array.FindIndex(DurumSecenekleri, s => s.Deger is [var tek] && tek == kart.Durum);
                _durumFiltresi.SelectedIndex = _durumFiltresi.SelectedIndex == sira ? 0 : sira;
            };
            satir.Controls.Add(kart, i, 0);
        }
        return satir;
    }

    private Control ListeOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 14, 0) };

        _tablo.MainView = _gorunum;
        _tablo.ViewCollection.Add(_gorunum);
        TabloyuBicimle(_gorunum);
        _gorunum.OptionsFind.AllowFindPanel = false;
        _gorunum.Columns.AddRange(new[]
        {
            Sutun(nameof(AsiListesiSatiri.HastaAdi), "Hasta", 140),
            Sutun(nameof(AsiListesiSatiri.SahipAdi), "Sahip", 130),
            Sutun(nameof(AsiListesiSatiri.AsiAdi), "Aşı / uygulama", 150),
            Sutun(nameof(AsiListesiSatiri.UygulamaTarihi), "Yapıldı", 85, tarih: true),
            Sutun(nameof(AsiListesiSatiri.SonrakiTarih), "Sonraki", 85, tarih: true),
            Sutun(nameof(AsiListesiSatiri.DurumAdi), "Durum", 95),
            Sutun(nameof(AsiListesiSatiri.SonHatirlatma), "Hatırlatma", 90, tarih: true),
        });
        // Pencere daralınca ad sütunları küçülür; tarihler ve durum "…" ile kesilmez.
        foreach (var tarih in new[] { nameof(AsiListesiSatiri.UygulamaTarihi), nameof(AsiListesiSatiri.SonrakiTarih), nameof(AsiListesiSatiri.SonHatirlatma) })
            EnAzGenislik(_gorunum, tarih, "88.88.8888");
        EnAzGenislik(_gorunum, nameof(AsiListesiSatiri.DurumAdi), "Yaklaşıyor");
        _gorunum.CustomDrawCell += HucreCiz;
        _gorunum.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Value is null && e.Column.FieldName is (nameof(AsiListesiSatiri.SonHatirlatma) or nameof(AsiListesiSatiri.SonrakiTarih)))
                e.DisplayText = "—";
        };
        // Soru penceresi tablonun tıklama işleminin ortasında açılmasın diye değişiklik hemen ardından işlenir.
        _gorunum.FocusedRowChanged += (_, _) => SecimiIsle();
        _gorunum.RowClick += (_, _) => SecimiIsle(); // İmleç zaten o satırdaysa FocusedRowChanged gelmez

        // Tablo, seçim yokken de imleci ilk satırda tutar. Renk imlece göre değil, paneldeki kayda göre verilir.
        _gorunum.OptionsSelection.EnableAppearanceFocusedRow = false;
        _gorunum.OptionsSelection.EnableAppearanceHideSelection = false;
        _gorunum.RowStyle += (_, e) =>
        {
            if (SeciliMi(e.RowHandle))
            {
                e.Appearance.BackColor = SeciliSatir;
                e.HighPriority = true;
            }
        };

        _bosMesaj.BackColor = Color.White;
        _bosMesaj.Location = new Point(24, 70);
        _bosMesaj.Visible = false;
        _tablo.Controls.Add(_bosMesaj);

        kutu.Controls.Add(_tablo);
        return kutu;
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik, bool tarih = false)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 40 };
        // Sıra servisten gelir (önce gecikenler, sonra yaklaşanlar); başlığa tıklayınca bozulmasın.
        sutun.OptionsColumn.AllowSort = DefaultBoolean.False;
        if (tarih)
        {
            sutun.DisplayFormat.FormatType = FormatType.DateTime;
            sutun.DisplayFormat.FormatString = "dd.MM.yyyy";
            sutun.DisplayFormat.Format = Turkce;
        }
        return sutun;
    }

    /// <summary>Hasta: tür renginde simge + ad. Durum: renkli etiket. Diğer sütunları DevExpress çizer.</summary>
    private void HucreCiz(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
    {
        if (_gorunum.GetRow(e.RowHandle) is not AsiListesiSatiri satir
            || e.Column.FieldName is not (nameof(AsiListesiSatiri.HastaAdi) or nameof(AsiListesiSatiri.DurumAdi)))
            return;

        using var firca = new SolidBrush(SeciliMi(e.RowHandle) ? SeciliSatir : Color.White);
        e.Graphics.FillRectangle(firca, e.Bounds);
        if (e.Column.FieldName == nameof(AsiListesiSatiri.HastaAdi))
        {
            int boyut = Math.Min(28, e.Bounds.Height - 10);
            var simge = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - boyut) / 2, boyut, boyut);
            HayvanSimgesiCiz(e.Graphics, simge, satir.HastaTuru);
            var yazi = new Rectangle(simge.Right + 8, e.Bounds.Y, e.Bounds.Right - simge.Right - 8, e.Bounds.Height);
            using var font = new Font("Segoe UI Semibold", 10f);
            TextRenderer.DrawText(e.Graphics, satir.HastaAdi, font, yazi, Tema.KoyuMetin,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
        else
        {
            var (zemin, yazi) = AsiDurumRenkleri(satir.Durum);
            using var font = new Font("Segoe UI Semibold", 8.5f);
            int h = font.Height + 6;
            RozetCiz(e.Graphics, satir.DurumAdi, font, new Point(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - h) / 2), zemin, yazi, h);
        }
        e.Handled = true;
    }

    /// <summary>Küçük pencerelerde (1280x720) kenar boşlukları ve satır yüksekliği küçülür.</summary>
    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool kucuk = Height < 720;
        int kenar = kucuk ? 16 : 24;
        _kok.Padding = new Padding(kenar, kucuk ? 8 : 14, kenar, kenar);
        _gorunum.RowHeight = kucuk ? 38 : 44;
    }
}
