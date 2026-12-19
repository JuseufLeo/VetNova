using System.ComponentModel;
using System.Diagnostics;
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
/// Sol menüdeki "Faturalar" ekranı: solda süzülebilen fatura listesi, sağda seçili faturanın ayrıntısı,
/// ödeme alma ve PDF çıktısı. Faturalar burada kesilmez; Muayene ekranındaki "Fatura kes" ile oluşur.
/// </summary>
/// <remarks>
/// Veri her gösterimde Task.Run içinde okunur (arayüz donmaz). Hızlı filtre değişikliklerinde geç gelen eski
/// sonuç, yükleme numarasıyla ayırt edilip atılır. Tutarlar FaturaServisi'nden hazır gelir; ekran hesap yapmaz.
/// </remarks>
public class FaturalarEkrani : EkranTemeli
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private static readonly (string Ad, FaturaTarihAraligi Deger)[] TarihSecenekleri =
    {
        ("Tüm tarihler", FaturaTarihAraligi.Tumu),
        ("Bugün", FaturaTarihAraligi.Bugun),
        ("Son 7 gün", FaturaTarihAraligi.Son7Gun),
        ("Bu ay", FaturaTarihAraligi.BuAy),
        ("Son 3 ay", FaturaTarihAraligi.Son3Ay),
        ("Bu yıl", FaturaTarihAraligi.BuYil),
    };

    private static readonly (string Ad, FaturaDurumu? Deger)[] DurumSecenekleri =
    {
        ("Tüm durumlar", null),
        ("Ödenmedi", FaturaDurumu.Odenmedi),
        ("Kısmen ödendi", FaturaDurumu.KismenOdendi),
        ("Ödendi", FaturaDurumu.Odendi),
    };

    private readonly FaturaServisi _servis = new();

    // ----- Üst satır ve liste -----
    private readonly LabelControl _altBaslik = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly TextEdit _arama = new();
    private readonly ComboBoxEdit _tarihFiltresi = new();
    private readonly ComboBoxEdit _durumFiltresi = new();
    private readonly GridControl _tablo = new() { Dock = DockStyle.Fill };
    private readonly GridView _gorunum;
    private readonly LabelControl _bosMesaj = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly System.Windows.Forms.Timer _aramaZamanlayici = new() { Interval = 250 };
    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Tema.Zemin };

    // ----- Ayrıntı paneli -----
    private readonly LabelControl _detayBos = Etiket("Ayrıntıları görmek için listeden bir fatura seçin.", 10.5f, FontStyle.Regular, Tema.GriMetin);
    private readonly TableLayoutPanel _detay = new() { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.White, Visible = false };
    private readonly LabelControl _faturaNo = Etiket(string.Empty, 15f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _faturaTarihi = Etiket(string.Empty, 9.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly LabelControl _durumEtiketi = Etiket(string.Empty, 9.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _hasta = Etiket(string.Empty, 11f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _sahip = Etiket(string.Empty, 9.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly LabelControl _muayene = Etiket(string.Empty, 9.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly GridControl _kalemTablosu = new() { Dock = DockStyle.Fill };
    private readonly GridView _kalemGorunumu;
    private readonly LabelControl _toplam = Etiket(string.Empty, 11f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _odenen = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _kalan = Etiket(string.Empty, 11f, FontStyle.Bold, Tema.Mercan, tekSatir: true);
    private readonly SpinEdit _odemeTutari = new();
    private readonly SimpleButton _odemeAl = AnaDugme("Ödeme al");
    private readonly LabelControl _bilgi = Etiket(string.Empty, 9.5f, FontStyle.Regular, Color.FromArgb(16, 135, 107), tekSatir: true);
    private readonly SimpleButton _pdf = CerceveliDugme("PDF oluştur", 140);

    private int _listeYuklemeNo, _detayYuklemeNo;
    private int? _seciliId;
    private FaturaDetayi? _secili;
    private bool _listeDolduruluyor, _filtreSessiz, _odemeSuruyor, _pdfSuruyor;

    public FaturalarEkrani()
    {
        _gorunum = new GridView(_tablo);
        _kalemGorunumu = new GridView(_kalemTablosu);

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(), 0, 0);

        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 410));
        govde.Controls.Add(ListeOlustur(), 0, 0);
        govde.Controls.Add(DetayOlustur(), 1, 0);
        _kok.Controls.Add(govde, 0, 1);
        Padding = new Padding(0);
        Controls.Add(_kok);

        _arama.EditValueChanged += (_, _) => { _aramaZamanlayici.Stop(); _aramaZamanlayici.Start(); };
        _aramaZamanlayici.Tick += async (_, _) => { _aramaZamanlayici.Stop(); await YenileAsync(); };
        _tarihFiltresi.SelectedIndexChanged += async (_, _) => { if (!_filtreSessiz) await YenileAsync(); };
        _durumFiltresi.SelectedIndexChanged += async (_, _) => { if (!_filtreSessiz) await YenileAsync(); };

        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    public override string Baslik => "Faturalar";

    /// <summary>Ekran her gösterildiğinde liste ve seçili faturanın ayrıntısı arka planda yeniden okunur.</summary>
    public override async Task YenileAsync()
    {
        int no = ++_listeYuklemeNo;
        var aralik = TarihSecenekleri[Math.Max(0, _tarihFiltresi.SelectedIndex)].Deger;
        var durum = DurumSecenekleri[Math.Max(0, _durumFiltresi.SelectedIndex)].Deger;
        var aranan = _arama.Text;

        List<FaturaListesiSatiri> liste;
        try
        {
            liste = await Task.Run(() => _servis.Ara(aralik, durum, aranan));
        }
        catch (Exception hata)
        {
            if (no == _listeYuklemeNo && !IsDisposed)
                Program.HataGoster(hata);
            return;
        }
        if (no != _listeYuklemeNo || IsDisposed)
            return; // Bu arada filtre değişti; yeni yükleme zaten geliyor.

        _listeDolduruluyor = true;
        try
        {
            _tablo.DataSource = liste;
            int satir = _seciliId is { } id ? liste.FindIndex(s => s.Id == id) : -1;
            if (satir < 0 && liste.Count > 0)
                satir = 0;
            _gorunum.FocusedRowHandle = satir >= 0 ? _gorunum.GetRowHandle(satir) : GridControl.InvalidRowHandle;
            _seciliId = satir >= 0 ? liste[satir].Id : null;
        }
        finally
        {
            _listeDolduruluyor = false;
        }

        bool suzuldu = !string.IsNullOrWhiteSpace(aranan) || aralik != FaturaTarihAraligi.Tumu || durum is not null;
        var toplam = FaturaListeToplami.Hesapla(liste);
        _altBaslik.Text = $"{toplam.Sayi} fatura · toplam {Para(toplam.Toplam)} · ödenen {Para(toplam.Odenen)}";
        _bosMesaj.Text = suzuldu
            ? "Bu arama ve filtrelere uyan fatura bulunamadı."
            : "Henüz fatura yok. Faturalar Muayene ekranındaki \"Fatura kes\" ile oluşur.";
        _bosMesaj.Visible = liste.Count == 0;

        await DetayiYukleAsync(_seciliId);
    }

    /// <summary>
    /// Muayene ekranındaki "Faturaya git" için: filtreler temizlenir ve bu fatura seçili gelir.
    /// Ekran gösterilmeden önce çağrılır; veri, gösterimdeki tek yüklemeyle okunur.
    /// </summary>
    public void FaturayiSec(int faturaId)
    {
        _filtreSessiz = true;
        try
        {
            _arama.Text = string.Empty;
            _aramaZamanlayici.Stop(); // Aramayı boşaltmak gecikmeli bir yenileme başlatmasın
            _tarihFiltresi.SelectedIndex = 0;
            _durumFiltresi.SelectedIndex = 0;
        }
        finally
        {
            _filtreSessiz = false;
        }
        _seciliId = faturaId;
        _bilgi.Text = string.Empty;
    }

    // ================= Ayrıntı =================

    private async Task DetayiYukleAsync(int? faturaId)
    {
        int no = ++_detayYuklemeNo;
        if (faturaId is not { } id)
        {
            DetayiGoster(null);
            return;
        }
        FaturaDetayi detay;
        try
        {
            detay = await Task.Run(() => _servis.DetayGetir(id));
        }
        catch (Exception hata)
        {
            if (no == _detayYuklemeNo && !IsDisposed)
                Program.HataGoster(hata);
            return;
        }
        if (no == _detayYuklemeNo && !IsDisposed)
            DetayiGoster(detay);
    }

    private void DetayiGoster(FaturaDetayi? f)
    {
        bool degisti = _secili?.FaturaId != f?.FaturaId;
        _secili = f;
        _detay.Visible = f is not null;
        _detayBos.Visible = f is null;
        if (f is null)
            return;
        if (degisti)
            _bilgi.Text = string.Empty;

        _faturaNo.Text = f.FaturaNo;
        _faturaTarihi.Text = $"Kesim tarihi: {f.Tarih.ToString("dd.MM.yyyy HH:mm", Turkce)}";
        _durumEtiketi.Text = $"● {f.DurumAdi}";
        _durumEtiketi.Appearance.ForeColor = DurumRenkleri(f.Durum).Yazi;

        _hasta.Text = string.IsNullOrWhiteSpace(f.Irk) ? $"{f.HastaAdi} · {f.HastaTuru}" : $"{f.HastaAdi} · {f.HastaTuru}, {f.Irk}";
        _sahip.Text = string.IsNullOrWhiteSpace(f.SahipTelefon) ? $"Sahibi: {f.SahipAdi}" : $"Sahibi: {f.SahipAdi} · {f.SahipTelefon}";
        _muayene.Text = $"Muayene: {f.MuayeneTarihi.ToString("dd.MM.yyyy", Turkce)} · {f.HekimAdi}";

        _kalemTablosu.DataSource = f.Kalemler;

        _toplam.Text = FaturaRaporu.Para(f.Toplam);
        _odenen.Text = FaturaRaporu.Para(f.Odenen);
        _kalan.Text = FaturaRaporu.Para(f.Kalan);
        _kalan.Appearance.ForeColor = f.Kalan > 0 ? Tema.Mercan : Tema.KoyuMetin;

        // Varsayılan ödeme: kalan borcun tamamı (kısmi ödeme için kullanıcı azaltabilir).
        _odemeTutari.Value = f.Kalan;
        _odemeTutari.Enabled = f.OdemeAlinabilir;
        _odemeAl.Enabled = f.OdemeAlinabilir && !_odemeSuruyor;
        _odemeAl.Text = f.OdemeAlinabilir ? "Ödeme al" : "Ödendi ✓";
        // Özel renk verilen düğme kapalıyken de mor kalıyordu; tamamen ödenmiş faturada gri görünsün.
        _odemeAl.Appearance.BackColor = f.OdemeAlinabilir ? Tema.Mor : Color.FromArgb(236, 236, 241);
        _odemeAl.Appearance.ForeColor = f.OdemeAlinabilir ? Color.White : Tema.GriMetin;
    }

    // ================= Ödeme ve PDF =================

    private async Task OdemeAlAsync()
    {
        // Çift tıklama ya da hızlı ikinci tıklama ikinci bir ödeme kaydetmesin.
        if (_odemeSuruyor || _secili is not { OdemeAlinabilir: true } f)
            return;
        _odemeSuruyor = true;
        _odemeAl.Enabled = false;
        try
        {
            var tutar = _odemeTutari.Value;
            try
            {
                Fatura.OdemeTutariniDogrula(tutar, f.Kalan); // Hatalı tutarda boşuna onay sorulmasın
            }
            catch (GecersizVeriException hata)
            {
                Program.HataGoster(hata);
                _odemeTutari.Focus();
                return;
            }

            var tur = tutar == f.Kalan ? "kalan borcun tamamı" : "kısmi ödeme";
            if (!Onayla(FindForm(),
                    $"{f.FaturaNo} için {FaturaRaporu.Para(tutar)} ödeme alınsın mı? ({tur})\n\n" +
                    $"Şu anki kalan borç: {FaturaRaporu.Para(f.Kalan)}"))
                return;

            var guncel = await Task.Run(() => _servis.OdemeAl(f.FaturaId, tutar));
            _seciliId = f.FaturaId;
            await YenileAsync();
            _bilgi.Text = guncel.Durum == FaturaDurumu.Odendi
                ? $"✓ {FaturaRaporu.Para(tutar)} alındı. Fatura tamamen ödendi."
                : $"✓ {FaturaRaporu.Para(tutar)} alındı. Kalan: {FaturaRaporu.Para(guncel.Kalan)}";
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _odemeSuruyor = false;
            _odemeAl.Enabled = _secili?.OdemeAlinabilir == true;
        }
    }

    private async Task PdfOlusturAsync()
    {
        if (_pdfSuruyor || _secili is not { } f)
            return;
        _pdfSuruyor = true;
        _pdf.Enabled = false;
        try
        {
            using var pencere = new SaveFileDialog
            {
                Title = "Fatura PDF'ini kaydet",
                Filter = "PDF dosyası (*.pdf)|*.pdf",
                DefaultExt = "pdf",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = $"Fatura-{f.FaturaNo}.pdf",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            };
            if (pencere.ShowDialog(FindForm()) != DialogResult.OK)
                return;
            var yol = pencere.FileName;

            UseWaitCursor = true;
            // Ödeme bu arada başka yerde alınmış olabilir: PDF her zaman veritabanındaki güncel faturadan üretilir.
            var pdf = await Task.Run(() => FaturaRaporu.PdfOlustur(_servis.DetayGetir(f.FaturaId), KlinikBilgisi.Oku()));
            try
            {
                await Task.Run(() => File.WriteAllBytes(yol, pdf));
            }
            catch (IOException)
            {
                UseWaitCursor = false;
                MessageBox.Show(FindForm(),
                    $"\"{Path.GetFileName(yol)}\" kaydedilemedi: dosya şu an başka bir programda (ör. PDF görüntüleyicide) açık.\n\n" +
                    "Dosyayı kapatıp tekrar deneyin ya da farklı bir ad seçin.",
                    "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            catch (UnauthorizedAccessException)
            {
                UseWaitCursor = false;
                MessageBox.Show(FindForm(),
                    "Bu klasöre kaydetme izni yok ya da dosya salt okunur. Belgeler gibi başka bir klasör seçin.",
                    "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            UseWaitCursor = false;
            PdfiAc(yol);
        }
        catch (Exception hata)
        {
            UseWaitCursor = false;
            Program.HataGoster(hata);
        }
        finally
        {
            UseWaitCursor = false;
            _pdfSuruyor = false;
            _pdf.Enabled = true;
        }
    }

    private void PdfiAc(string yol)
    {
        try
        {
            Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            MessageBox.Show(FindForm(), $"PDF kaydedildi:\n{yol}\n\nAncak bu bilgisayarda PDF açan bir program bulunamadı.",
                "VetNova", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ================= Kurulum =================

    private Control UstSatirOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket("Faturalar", 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _altBaslik.Dock = DockStyle.Top;
        yazilar.Controls.Add(_altBaslik);
        yazilar.Controls.Add(baslik);

        _arama.Properties.NullValuePrompt = "Hasta, sahip veya fatura no ara";
        _arama.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _arama.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _arama.Margin = new Padding(12, 6, 8, 0);
        _arama.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down) { _tablo.Focus(); e.Handled = true; }
        };

        foreach (var (kutu, secenekler) in new[]
                 {
                     (_tarihFiltresi, TarihSecenekleri.Select(s => s.Ad).ToArray()),
                     (_durumFiltresi, DurumSecenekleri.Select(s => s.Ad).ToArray()),
                 })
        {
            kutu.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            kutu.Properties.Items.AddRange(secenekler);
            kutu.Properties.Appearance.Font = new Font("Segoe UI", 10f);
            kutu.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            kutu.Margin = new Padding(0, 6, 8, 0);
            _filtreSessiz = true;
            kutu.SelectedIndex = 0;
            _filtreSessiz = false;
        }
        _durumFiltresi.Margin = new Padding(0, 6, 0, 0);

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(_arama, 1, 0);
        satir.Controls.Add(_tarihFiltresi, 2, 0);
        satir.Controls.Add(_durumFiltresi, 3, 0);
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
            Sutun(nameof(FaturaListesiSatiri.FaturaNo), "Fatura no", 120),
            Sutun(nameof(FaturaListesiSatiri.Tarih), "Tarih", 90, "dd.MM.yyyy"),
            Sutun(nameof(FaturaListesiSatiri.HastaAdi), "Hasta", 150),
            Sutun(nameof(FaturaListesiSatiri.SahipAdi), "Sahip", 140),
            Sutun(nameof(FaturaListesiSatiri.Toplam), "Toplam", 95, "N2", " ₺"),
            Sutun(nameof(FaturaListesiSatiri.Odenen), "Ödenen", 95, "N2", " ₺"),
            Sutun(nameof(FaturaListesiSatiri.Kalan), "Kalan", 95, "N2", " ₺"),
            Sutun(nameof(FaturaListesiSatiri.DurumAdi), "Durum", 120),
        });
        // Pencere daralınca hasta ve sahip sütunları küçülür; numara, tarih, tutar ve durum "…" ile kesilmez.
        EnAzGenislik(_gorunum, nameof(FaturaListesiSatiri.FaturaNo), Fatura.NumaraUret(DateTime.Today, 888888));
        EnAzGenislik(_gorunum, nameof(FaturaListesiSatiri.Tarih), "88.88.8888");
        foreach (var tutar in new[] { nameof(FaturaListesiSatiri.Toplam), nameof(FaturaListesiSatiri.Odenen), nameof(FaturaListesiSatiri.Kalan) })
            EnAzGenislik(_gorunum, tutar, "8.888,88 ₺");
        EnAzGenislik(_gorunum, nameof(FaturaListesiSatiri.DurumAdi), "Kısmen ödendi");
        _gorunum.CustomDrawCell += HucreCiz;
        _gorunum.FocusedRowChanged += async (_, _) =>
        {
            if (_listeDolduruluyor || _gorunum.GetFocusedRow() is not FaturaListesiSatiri satir || satir.Id == _seciliId)
                return;
            _seciliId = satir.Id;
            await DetayiYukleAsync(satir.Id);
        };

        _bosMesaj.BackColor = Color.White;
        _bosMesaj.Location = new Point(24, 70);
        _bosMesaj.Visible = false;
        _tablo.Controls.Add(_bosMesaj);

        kutu.Controls.Add(_tablo);
        return kutu;
    }

    private Control DetayOlustur()
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(20, 16, 20, 14) };

        _detay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Satir(Control kontrol, SizeType tur, float yukseklik)
        {
            _detay.RowStyles.Add(new RowStyle(tur, yukseklik));
            kontrol.Dock = DockStyle.Fill;
            kontrol.Margin = new Padding(0);
            _detay.Controls.Add(kontrol, 0, _detay.RowStyles.Count - 1);
        }

        Satir(Yigin(_faturaNo, _faturaTarihi, _durumEtiketi), SizeType.Absolute, 80);
        Satir(Yigin(_hasta, _sahip, _muayene), SizeType.Absolute, 78);
        Satir(Etiket("İşlemler ve ilaçlar", 9f, FontStyle.Bold, Tema.GriMetin, tekSatir: true), SizeType.Absolute, 24);

        _kalemTablosu.MainView = _kalemGorunumu;
        _kalemTablosu.ViewCollection.Add(_kalemGorunumu);
        TabloyuBicimle(_kalemGorunumu);
        _kalemGorunumu.OptionsView.ShowColumnHeaders = false;
        _kalemGorunumu.Appearance.Row.Font = new Font("Segoe UI", 9.5f);
        _kalemGorunumu.RowHeight = 30;
        _kalemGorunumu.Columns.AddRange(new[]
        {
            Sutun(nameof(FaturaKalemi.Ad), "Hizmet", 170),
            Sutun(nameof(FaturaKalemi.Adet), "Adet", 40, "N0", " ad."),
            Sutun(nameof(FaturaKalemi.Tutar), "Tutar", 90, "N2", " ₺"),
        });
        Satir(_kalemTablosu, SizeType.Percent, 100);

        Satir(Toplamlar(), SizeType.Absolute, 92);
        Satir(Etiket(FaturaRaporu.KdvNotu, 9f, FontStyle.Italic, Tema.GriMetin, tekSatir: true), SizeType.Absolute, 26);
        Satir(OdemeSatiri(), SizeType.Absolute, 48);
        Satir(_bilgi, SizeType.Absolute, 26);

        _pdf.Height = 40;
        _pdf.Click += async (_, _) => await PdfOlusturAsync();
        Satir(_pdf, SizeType.Absolute, 44);

        _detayBos.Dock = DockStyle.Top;
        kutu.Controls.Add(_detay);
        kutu.Controls.Add(_detayBos);
        return kutu;
    }

    /// <summary>Etiketleri üstten alta sıralı gösteren panel (ilk verilen en üstte).</summary>
    private static Panel Yigin(params LabelControl[] etiketler)
    {
        var panel = new Panel { BackColor = Color.White };
        foreach (var etiket in etiketler.Reverse())
        {
            etiket.Dock = DockStyle.Top;
            etiket.Padding = new Padding(0, 0, 0, 4);
            panel.Controls.Add(etiket);
        }
        return panel;
    }

    private Control Toplamlar()
    {
        var tablo = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, BackColor = Color.FromArgb(248, 247, 255), Padding = new Padding(12, 6, 12, 6) };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        int satir = 0;
        foreach (var (baslik, deger) in new[] { ("Toplam", _toplam), ("Ödenen", _odenen), ("Kalan", _kalan) })
        {
            tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
            var etiket = Etiket(baslik, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
            etiket.Anchor = AnchorStyles.Left;
            deger.Anchor = AnchorStyles.Right;
            tablo.Controls.Add(etiket, 0, satir);
            tablo.Controls.Add(deger, 1, satir);
            satir++;
        }
        return tablo;
    }

    private Control OdemeSatiri()
    {
        var satir = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, BackColor = Color.White, Padding = new Padding(0, 6, 0, 0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _odemeTutari.Properties.IsFloatValue = true;
        _odemeTutari.Properties.Increment = 50;
        _odemeTutari.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        _odemeTutari.Properties.DisplayFormat.FormatString = "N2";
        _odemeTutari.Properties.EditFormat.FormatType = FormatType.Numeric;
        _odemeTutari.Properties.EditFormat.FormatString = "N2";
        _odemeTutari.Properties.Appearance.Font = new Font("Segoe UI", 11f);
        _odemeTutari.Properties.NullValuePrompt = "Ödeme tutarı";
        _odemeTutari.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _odemeTutari.Margin = new Padding(0, 4, 10, 0);
        _odemeTutari.ToolTip = "Ödeme tutarı (₺). Varsayılan olarak kalan borcun tamamı yazar; kısmi ödeme için azaltabilirsiniz.";
        _odemeTutari.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; await OdemeAlAsync(); }
        };

        _odemeAl.Width = 140;
        _odemeAl.Margin = new Padding(0);
        _odemeAl.Click += async (_, _) => await OdemeAlAsync();

        satir.Controls.Add(_odemeTutari, 0, 0);
        satir.Controls.Add(_odemeAl, 1, 0);
        return satir;
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik, string? bicim = null, string? sonek = null)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 40 };
        if (bicim is null)
            return sutun;
        bool tarih = bicim.Contains("yy");
        sutun.DisplayFormat.FormatType = tarih ? FormatType.DateTime : FormatType.Numeric;
        sutun.DisplayFormat.FormatString = tarih ? bicim : "{0:" + bicim + "}" + sonek;
        sutun.DisplayFormat.Format = Turkce;
        if (!tarih)
        {
            sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
            sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
            sutun.AppearanceHeader.Options.UseTextOptions = true; // Başlık da rakamlar gibi sağa yaslansın.
        }
        return sutun;
    }

    private static (Color Zemin, Color Yazi) DurumRenkleri(FaturaDurumu durum) => durum switch
    {
        FaturaDurumu.Odendi => (Color.FromArgb(221, 247, 240), Color.FromArgb(16, 135, 107)),
        FaturaDurumu.KismenOdendi => (Color.FromArgb(255, 241, 204), Color.FromArgb(138, 90, 0)),
        _ => (Color.FromArgb(253, 228, 224), Tema.Mercan),
    };

    /// <summary>Hasta: tür renginde simge + ad. Durum: renkli etiket. Diğer sütunları DevExpress çizer.</summary>
    private void HucreCiz(object sender, DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e)
    {
        if (_gorunum.GetRow(e.RowHandle) is not FaturaListesiSatiri satir)
            return;
        var zemin = e.RowHandle == _gorunum.FocusedRowHandle ? SeciliSatir : Color.White;
        switch (e.Column.FieldName)
        {
            case nameof(FaturaListesiSatiri.HastaAdi):
            {
                using var firca = new SolidBrush(zemin);
                e.Graphics.FillRectangle(firca, e.Bounds);
                int boyut = Math.Min(28, e.Bounds.Height - 10);
                var simge = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - boyut) / 2, boyut, boyut);
                HayvanSimgesiCiz(e.Graphics, simge, satir.HastaTuru);
                var yazi = new Rectangle(simge.Right + 8, e.Bounds.Y, e.Bounds.Right - simge.Right - 8, e.Bounds.Height);
                using var font = new Font("Segoe UI Semibold", 10f);
                TextRenderer.DrawText(e.Graphics, satir.HastaAdi, font, yazi, Tema.KoyuMetin,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                e.Handled = true;
                break;
            }
            case nameof(FaturaListesiSatiri.DurumAdi):
            {
                using var firca = new SolidBrush(zemin);
                e.Graphics.FillRectangle(firca, e.Bounds);
                var (rozetZemini, rozetYazisi) = DurumRenkleri(satir.Durum);
                using var font = new Font("Segoe UI Semibold", 8.5f);
                int h = font.Height + 6;
                RozetCiz(e.Graphics, satir.DurumAdi, font, new Point(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - h) / 2), rozetZemini, rozetYazisi, h);
                e.Handled = true;
                break;
            }
        }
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

        // Dar pencerede (1366 ve altı) hasta ve sahip adları okunsun diye "Ödenen" sütunu gizlenir;
        // aynı bilgi sağdaki ayrıntıda var, listede Toplam ve Kalan yeterli.
        var odenen = _gorunum.Columns[nameof(FaturaListesiSatiri.Odenen)];
        int sira = Width < 1300 ? -1 : _gorunum.Columns[nameof(FaturaListesiSatiri.Toplam)].VisibleIndex + 1;
        if (odenen.VisibleIndex != sira)
            odenen.VisibleIndex = sira;
    }
}
