using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Hasta (hayvan) ekleme / düzenleme penceresi. Sahip listeden seçilir; listede yoksa "+" ile aynı yerden yeni sahip eklenir.
/// Doğum tarihi ve kilo boş bırakılabilir (sokaktan gelen hayvanlarda bilinmeyebilir).
/// </summary>
public class HayvanFormu : KayitFormu
{
    private readonly HayvanServisi _servis = new();
    private readonly Hayvan? _mevcut;

    private readonly LookUpEdit _sahip = new();
    private readonly TextEdit _ad = new();
    private readonly ImageComboBoxEdit _tur = new();
    private readonly TextEdit _irk = new();
    private readonly ImageComboBoxEdit _cinsiyet = new();
    private readonly DateEdit _dogum = new();
    private readonly TextEdit _kilo = new();
    private readonly TextEdit _mikrocip = new();
    private readonly CheckEdit _kisir = new() { Text = "Kısırlaştırılmış" };
    private readonly MemoEdit _alerjiler = new() { Height = 56 };

    /// <param name="mevcut">Düzenlenecek hayvan; yeni kayıt için null.</param>
    /// <param name="sahipId">Yeni kayıtta önceden seçili gelecek sahip (ör. sahip kartından "hayvan ekle").</param>
    public HayvanFormu(Hayvan? mevcut = null, int? sahipId = null)
        : base(mevcut is null ? "Yeni hasta" : $"{mevcut.Ad} — düzenle", 560)
    {
        _mevcut = mevcut;

        SahipKutusunuAyarla();
        foreach (var tur in Enum.GetValues<HayvanTuru>())
            _tur.Properties.Items.Add(new ImageComboBoxItem(tur.GorunenAd(), tur));
        foreach (var cinsiyet in Enum.GetValues<Cinsiyet>())
            _cinsiyet.Properties.Items.Add(new ImageComboBoxItem(cinsiyet.GorunenAd(), cinsiyet));

        // Doğum tarihi isteğe bağlı: boş bırakılabilir, gelecekteki bir tarih seçilemez.
        _dogum.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
        _dogum.Properties.NullValuePrompt = "Bilinmiyorsa boş bırakın";
        _dogum.Properties.MaxValue = DateTime.Today;
        _dogum.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Delete) { ToolTip = "Tarihi temizle" });
        _dogum.ButtonClick += (_, e) => { if (e.Button.Kind == ButtonPredefines.Delete) _dogum.EditValue = null; };
        _kilo.Properties.NullValuePrompt = "kg — bilinmiyorsa boş bırakın";
        _mikrocip.Properties.NullValuePrompt = "İsteğe bağlı, 15 haneli";
        _alerjiler.Properties.NullValuePrompt = "Örn. Penisilin (yoksa boş bırakın)";

        AlanEkle(_sahip, "Sahibi *", "Sahip");
        AlanEkle(_ad, "Adı *", "Hayvanın adı");
        AlanEkle(_tur, "Türü");
        AlanEkle(_irk, "Irkı");
        YanYana(_tur, _irk);
        AlanEkle(_cinsiyet, "Cinsiyeti");
        AlanEkle(_dogum, "Doğum tarihi", "Doğum tarihi");
        YanYana(_cinsiyet, _dogum);
        AlanEkle(_kilo, "Kilo (kg)", "Kilo");
        AlanEkle(_mikrocip, "Mikroçip no", "Mikroçip");
        YanYana(_kilo, _mikrocip);
        var kisirOgesi = Yerlesim.Root.AddItem(string.Empty, _kisir);
        kisirOgesi.TextVisible = false;
        AlanEkle(_alerjiler, "Bilinen alerjiler");
        NotEkle("* ile işaretli alanlar zorunludur. Alerjiler muayenede ilaç çakışması uyarısı için kullanılır.");
        BoyutuAyarla();

        Doldur(mevcut, sahipId);
    }

    /// <summary>Kaydedilen hayvanın Id'si (yeni hasta eklenince kartı açılsın diye).</summary>
    public int KaydedilenId { get; private set; }

    private void Doldur(Hayvan? hayvan, int? sahipId)
    {
        if (hayvan is null)
        {
            _tur.EditValue = HayvanTuru.Kedi;
            _cinsiyet.EditValue = Cinsiyet.Bilinmiyor;
            _dogum.EditValue = null; // DateEdit kendiliğinden bugünle açılır; bilinmeyen tarih kayda geçmesin
            if (sahipId is not null)
                _sahip.EditValue = sahipId;
            return;
        }

        _sahip.EditValue = hayvan.SahipId;
        _ad.Text = hayvan.Ad;
        _tur.EditValue = hayvan.Tur;
        _irk.Text = hayvan.Irk;
        _cinsiyet.EditValue = hayvan.Cinsiyet;
        _dogum.EditValue = hayvan.DogumTarihi;
        _kilo.Text = hayvan.Kilo?.ToString("0.###", new System.Globalization.CultureInfo("tr-TR"));
        _mikrocip.Text = hayvan.MikrocipNo;
        _kisir.Checked = hayvan.Kisir;
        _alerjiler.Text = hayvan.Alerjiler;
    }

    protected override void Kaydet()
    {
        // Her property kendi kuralını uygular (ad boş olamaz, kilo 0'dan büyük, doğum tarihi gelecekte olamaz);
        // sahibin seçilmesi ve mikroçipin tekrar etmemesi HayvanServisi'nde kontrol edilir.
        var hayvan = new Hayvan
        {
            Id = _mevcut?.Id ?? 0,
            SahipId = _sahip.EditValue is int sahipId ? sahipId : 0,
            Ad = _ad.Text,
            Tur = _tur.EditValue is HayvanTuru tur ? tur : HayvanTuru.Diger,
            Irk = _irk.Text,
            Cinsiyet = _cinsiyet.EditValue is Cinsiyet cinsiyet ? cinsiyet : Cinsiyet.Bilinmiyor,
            DogumTarihi = _dogum.EditValue is DateTime dogum ? dogum.Date : null,
            Kilo = OndalikOku(_kilo, "Kilo"),
            MikrocipNo = _mikrocip.Text,
            Kisir = _kisir.Checked,
            Alerjiler = _alerjiler.Text,
        };

        if (_mevcut is null)
            _servis.Ekle(hayvan);
        else
            _servis.Guncelle(hayvan);
        KaydedilenId = hayvan.Id;
    }

    // ---------------- Sahip seçimi ----------------

    private void SahipKutusunuAyarla()
    {
        _sahip.Properties.DisplayMember = nameof(SahipSecenegi.Gosterim);
        _sahip.Properties.ValueMember = nameof(SahipSecenegi.Id);
        _sahip.Properties.NullText = string.Empty;
        _sahip.Properties.NullValuePrompt = "Sahip adı veya telefonu yazın";
        _sahip.Properties.SearchMode = SearchMode.AutoSearch; // Yazdıkça liste süzülür
        _sahip.Properties.TextEditStyle = TextEditStyles.Standard;
        _sahip.Properties.ShowHeader = false;
        _sahip.Properties.Columns.Add(new LookUpColumnInfo(nameof(SahipSecenegi.Gosterim)));
        _sahip.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Plus) { ToolTip = "Listede yoksa yeni sahip ekle" });
        _sahip.ButtonClick += (_, e) =>
        {
            if (e.Button.Kind == ButtonPredefines.Plus)
                YeniSahipEkle();
        };
        SahipleriYukle();
    }

    private void SahipleriYukle()
    {
        try
        {
            _sahip.Properties.DataSource = new SahipServisi().Listele()
                .Select(s => new SahipSecenegi(s.Id, $"{s.AdSoyad} · {s.Telefon}"))
                .ToList();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private void YeniSahipEkle()
    {
        using var form = new SahipFormu();
        if (form.ShowDialog(this) != DialogResult.OK)
            return;
        SahipleriYukle();
        _sahip.EditValue = form.KaydedilenId;
    }

    /// <summary>Son eklenen iki alanı aynı satıra koyar (form kısa kalsın, küçük ekranlara sığsın).</summary>
    private void YanYana(BaseEdit sol, BaseEdit sag)
    {
        var solOge = Yerlesim.GetItemByControl(sol);
        var sagOge = Yerlesim.GetItemByControl(sag);
        sagOge.Move(solOge, DevExpress.XtraLayout.Utils.InsertType.Right);
    }

    private sealed record SahipSecenegi(int Id, string Gosterim);
}
