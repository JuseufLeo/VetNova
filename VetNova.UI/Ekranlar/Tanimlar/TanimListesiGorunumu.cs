using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>"Klinik tanımları" ekranındaki bir bölüm. Ekran bölümleri yalnızca bu arayüz üzerinden tanır.</summary>
public interface ITanimGorunumu
{
    string Baslik { get; }
    Task YenileAsync();
    void AramayaOdaklan();
}

/// <summary>
/// Tanım listelerinin (Hizmetler, Veterinerler) ortak atası: arama, Sil / Düzenle / Yeni düğmeleri ve tablo burada;
/// hangi sütunların olduğunu, verinin nereden geldiğini ve hangi formun açılacağını alt sınıf belirler.
/// </summary>
/// <remarks>
/// Veri her gösterimde Task.Run içinde okunur. Hızlı aramada geç gelen eski sonuç yükleme numarasıyla ayırt edilip atılır.
/// Silme ve kayıt kuralları servislerdedir; burada yalnızca servisin mesajı gösterilir.
/// </remarks>
public abstract class TanimListesiGorunumu<TSatir> : XtraUserControl, ITanimGorunumu where TSatir : class
{
    private readonly string _kayitAdi;
    private readonly LabelControl _altBaslik = Etiket(string.Empty, 10f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly TextEdit _arama = new();
    private readonly SimpleButton _sil = TehlikeDugmesi("Sil", 70);
    private readonly SimpleButton _duzenle = IkincilDugme("Düzenle", 96);
    private readonly SimpleButton _yeni;
    private readonly GridControl _tablo = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _bosMesaj = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly System.Windows.Forms.Timer _aramaZamanlayici = new() { Interval = 250 };
    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Tema.Zemin };
    private int _yuklemeNo;
    private int? _secilecekId;

    /// <param name="baslik">Bölümün adı (ör. "Hizmetler").</param>
    /// <param name="kayitAdi">Tek kaydın küçük harfli adı (ör. "hizmet"); düğme ve mesajlarda kullanılır.</param>
    protected TanimListesiGorunumu(string baslik, string kayitAdi, string aramaIpucu)
    {
        Baslik = baslik;
        _kayitAdi = kayitAdi;
        Dock = DockStyle.Fill;
        BackColor = Tema.Zemin;
        Tablo = new GridView(_tablo);
        _yeni = AnaDugme($"+  Yeni {kayitAdi}");
        _arama.Properties.NullValuePrompt = aramaIpucu;
    }

    public string Baslik { get; }

    protected GridView Tablo { get; }

    // ----- Alt sınıfın dolduracağı adımlar -----

    protected abstract int IdAl(TSatir satir);

    /// <summary>Silmeden önce sorulacak ad; kayıt silinemiyorsa null (soru sorulmaz, servis nedenini söyler).</summary>
    protected abstract string? SilinecekAd(TSatir satir);

    /// <summary>
    /// Ekrandaki filtreleri okuyup listeyi getirecek işi döndürür. Metot arayüzde, döndürdüğü iş arka planda çalışır.
    /// </summary>
    protected abstract Func<List<TSatir>> ListelemeIsi(string aranan);

    /// <summary>Ekleme (satir null) ya da düzenleme penceresini açar; kaydedildiyse kaydın Id'sini, vazgeçildiyse null döndürür.</summary>
    protected abstract Task<int?> FormuAcAsync(TSatir? satir);

    /// <summary>Kaydı siler (arka planda çağrılır). Kural izin vermezse istisna fırlatır.</summary>
    protected abstract void Sil(int id);

    /// <summary>Arama kutusu dışında bir filtre açık mı?</summary>
    protected virtual bool FiltreAcik => false;

    /// <summary>Yeni eklenen kayıt listede görünsün diye alt sınıfın filtresini kaldırır.</summary>
    protected virtual void FiltreyiTemizle() { }

    // ----- Veri -----

    public async Task YenileAsync()
    {
        int no = ++_yuklemeNo;
        var aranan = _arama.Text;
        List<TSatir> liste;
        try
        {
            liste = await Task.Run(ListelemeIsi(aranan));
        }
        catch (Exception hata)
        {
            if (no == _yuklemeNo && !IsDisposed)
                Program.HataGoster(hata);
            return;
        }
        if (no != _yuklemeNo || IsDisposed)
            return; // Bu arada arama ya da filtre değişti; yeni yükleme zaten geliyor.

        int? id = _secilecekId ?? (Secili is { } secili ? IdAl(secili) : null);
        _secilecekId = null;
        _tablo.DataSource = liste;
        int sira = id is null ? -1 : liste.FindIndex(s => IdAl(s) == id);
        if (sira >= 0)
            Tablo.FocusedRowHandle = Tablo.GetRowHandle(sira);

        bool suzuldu = FiltreAcik || !string.IsNullOrWhiteSpace(aranan);
        _altBaslik.Text = suzuldu ? $"Filtreye uyan {liste.Count} {_kayitAdi}" : $"{liste.Count} kayıtlı {_kayitAdi}";
        _bosMesaj.Text = suzuldu
            ? $"Bu arama ve filtreye uyan {_kayitAdi} bulunamadı."
            : $"Henüz kayıtlı {_kayitAdi} yok. \"Yeni {_kayitAdi}\" ile ekleyebilirsiniz.";
        _bosMesaj.Visible = liste.Count == 0;
        DugmeleriGuncelle();
    }

    public void AramayaOdaklan() => _arama.Focus();

    private TSatir? Secili => Tablo.GetFocusedRow() as TSatir;

    private void DugmeleriGuncelle() => _sil.Enabled = _duzenle.Enabled = Secili is not null;

    // ----- İşlemler -----

    private async Task YeniAsync()
    {
        try
        {
            if (await FormuAcAsync(null) is not { } id)
                return;
            _arama.Text = string.Empty;
            FiltreyiTemizle();
            _aramaZamanlayici.Stop();
            _secilecekId = id;
            await YenileAsync();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private async Task DuzenleAsync()
    {
        if (Secili is not { } satir)
            return;
        try
        {
            if (await FormuAcAsync(satir) is not null)
                await YenileAsync();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    /// <summary>Silinebilen kayıtta önce onay sorulur. Silinemeyende soru sorulmaz; servis nedenini söyler.</summary>
    private async Task SilAsync()
    {
        if (Secili is not { } satir)
            return;
        if (SilinecekAd(satir) is { } ad && !Onayla(FindForm(), $"{ad} silinsin mi?\n\nBu işlem geri alınamaz."))
            return;
        int id = IdAl(satir);
        try
        {
            await Task.Run(() => Sil(id));
            await YenileAsync();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    // ----- Kurulum -----

    /// <summary>Ekranı kurar; alt sınıfın kurucusu kendi alanları hazır olunca çağırır.</summary>
    /// <param name="filtre">Arama kutusunun yanında duracak isteğe bağlı filtre.</param>
    protected void Kur(GridColumn[] sutunlar, Control? filtre = null)
    {
        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _kok.Controls.Add(UstSatirOlustur(filtre), 0, 0);
        _kok.Controls.Add(TabloPaneliOlustur(sutunlar), 0, 1);
        Controls.Add(_kok);

        _arama.EditValueChanged += (_, _) => { _aramaZamanlayici.Stop(); _aramaZamanlayici.Start(); };
        _aramaZamanlayici.Tick += async (_, _) => { _aramaZamanlayici.Stop(); await YenileAsync(); };
        Disposed += (_, _) => _aramaZamanlayici.Dispose();
        Resize += (_, _) => Olcekle();
        Olcekle();
        DugmeleriGuncelle();
    }

    private Control UstSatirOlustur(Control? filtre)
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, filtre is null ? 0 : 150));
        for (int i = 0; i < 3; i++)
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var yazilar = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, Margin = new Padding(0) };
        var baslik = Etiket(Baslik, 20f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Top;
        _altBaslik.Dock = DockStyle.Top;
        yazilar.Controls.Add(_altBaslik);
        yazilar.Controls.Add(baslik);

        _arama.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _arama.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        _arama.Margin = new Padding(12, 6, 12, 0);
        _arama.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Down) { e.Handled = true; _tablo.Focus(); }
            else if (e.KeyCode == Keys.Enter) { e.Handled = true; await DuzenleAsync(); }
        };

        foreach (var dugme in new[] { _sil, _duzenle, _yeni })
        {
            dugme.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            dugme.Margin = new Padding(0, 4, dugme == _yeni ? 0 : 8, 0);
        }
        _sil.Click += async (_, _) => await SilAsync();
        _duzenle.Click += async (_, _) => await DuzenleAsync();
        _yeni.Click += async (_, _) => await YeniAsync();

        satir.Controls.Add(yazilar, 0, 0);
        satir.Controls.Add(_arama, 1, 0);
        if (filtre is not null)
        {
            filtre.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            filtre.Margin = new Padding(0, 6, 12, 0);
            satir.Controls.Add(filtre, 2, 0);
        }
        satir.Controls.Add(_sil, 3, 0);
        satir.Controls.Add(_duzenle, 4, 0);
        satir.Controls.Add(_yeni, 5, 0);
        return satir;
    }

    private Control TabloPaneliOlustur(GridColumn[] sutunlar)
    {
        var kutu = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0) };
        _tablo.MainView = Tablo;
        _tablo.ViewCollection.Add(Tablo);
        TabloyuBicimle(Tablo);
        Tablo.OptionsFind.AllowFindPanel = false;
        Tablo.Columns.AddRange(sutunlar);
        Tablo.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Value is null or "")
                e.DisplayText = "—";
        };
        Tablo.FocusedRowChanged += (_, _) => DugmeleriGuncelle();
        Tablo.DoubleClick += async (_, _) =>
        {
            if (Tablo.CalcHitInfo(_tablo.PointToClient(MousePosition)).InRow)
                await DuzenleAsync();
        };
        Tablo.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.Handled = true; await DuzenleAsync(); }
            else if (e.KeyCode == Keys.Delete) { e.Handled = true; await SilAsync(); }
        };

        _bosMesaj.BackColor = Color.White;
        _bosMesaj.Location = new Point(24, 70);
        _bosMesaj.Visible = false;
        _tablo.Controls.Add(_bosMesaj);
        kutu.Controls.Add(_tablo);
        return kutu;
    }

    protected static GridColumn Sutun(string alan, string baslik, int genislik, HorzAlignment hiza = HorzAlignment.Default)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 50 };
        sutun.AppearanceCell.TextOptions.HAlignment = hiza;
        sutun.AppearanceHeader.TextOptions.HAlignment = hiza;
        // DevExpress hizayı ancak bu seçenek açıkken uygular; başlık ile rakamlar aynı hizada dursun.
        sutun.AppearanceCell.Options.UseTextOptions = sutun.AppearanceHeader.Options.UseTextOptions = hiza != HorzAlignment.Default;
        return sutun;
    }

    /// <summary>Özel çizilen hücrenin zeminini satırın durumuna göre (seçili: açık mor) boyar.</summary>
    protected void ZeminiBoya(RowCellCustomDrawEventArgs e)
    {
        using var firca = new SolidBrush(e.RowHandle == Tablo.FocusedRowHandle ? SeciliSatir : Color.White);
        e.Graphics.FillRectangle(firca, e.Bounds);
    }

    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool kucuk = Height < 680;
        int kenar = kucuk ? 16 : 24;
        _kok.Padding = new Padding(kenar, kucuk ? 8 : 14, kenar, kenar);
        Tablo.RowHeight = kucuk ? 38 : 44;
    }
}
