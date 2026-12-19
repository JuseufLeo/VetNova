using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.DXErrorProvider;
using DevExpress.XtraLayout;
using DevExpress.XtraLayout.Utils;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Ekleme / düzenleme pencerelerinin ortak atası (soyut sınıf). Düzen (DevExpress LayoutControl), Kaydet / Vazgeç
/// butonları ve hata gösterimi burada; hangi alanların olduğunu ve nasıl kaydedileceğini alt sınıf belirler.
/// </summary>
/// <remarks>
/// Doğrulama varlık sınıflarında ve servislerde yapılır. Bir kural bozulunca gelen GecersizVeriException'ın
/// AlanAdi'na bakılır: o alan formda varsa hata, kutunun yanında kırmızı simgeyle gösterilir ve imleç oraya gider;
/// yoksa (ör. "hayvanı var, silinemez") anlaşılır bir uyarı penceresi açılır. Program asla çökmez.
/// </remarks>
public abstract class KayitFormu : XtraForm
{
    private readonly DXErrorProvider _hatalar;
    private readonly Dictionary<string, BaseEdit> _alanlar = new(StringComparer.OrdinalIgnoreCase);
    private readonly SimpleButton _kaydet = AnaDugme("Kaydet");
    private readonly SimpleButton _vazgec = IkincilDugme("Vazgeç");
    private readonly LabelControl _hataMesaji = Etiket(string.Empty, 9f, FontStyle.Bold, Tema.Mercan);

    protected KayitFormu(string baslik, int genislik = 520)
    {
        Text = baslik;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        IconOptions.SvgImage = Simgeler.Logo;
        Width = genislik;
        Font = new Font("Segoe UI", 10f);

        Yerlesim = new LayoutControl { Dock = DockStyle.Fill };
        Yerlesim.Root.GroupBordersVisible = false;
        Yerlesim.Root.Padding = new DevExpress.XtraLayout.Utils.Padding(18, 18, 14, 6);
        _hatalar = new DXErrorProvider(this);

        var alt = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft,
            Padding = new System.Windows.Forms.Padding(18, 10, 18, 10), BackColor = Tema.Zemin,
        };
        _kaydet.Margin = new System.Windows.Forms.Padding(8, 0, 0, 0);
        alt.Controls.Add(_kaydet);
        alt.Controls.Add(_vazgec);
        // Hata mesajı butonların hemen üstünde, tam genişlikte kırmızı yazıyla da gösterilir:
        // yalnızca kutunun yanındaki simgeye güvenilmez (gözden kaçmasın). Hata yokken satır gizlidir.
        _hataMesaji.AutoSizeMode = LabelAutoSizeMode.None;
        _hataMesaji.Dock = DockStyle.Bottom;
        _hataMesaji.Height = 44;
        _hataMesaji.Padding = new System.Windows.Forms.Padding(20, 4, 20, 4);
        _hataMesaji.Appearance.BackColor = Color.FromArgb(253, 236, 233);
        _hataMesaji.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _hataMesaji.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _hataMesaji.Visible = false;
        _kaydet.Click += (_, _) => KaydetTiklandi();
        _vazgec.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        AcceptButton = null; // Not kutularında Enter yeni satır olsun diye Kaydet'e bağlanmaz.
        CancelButton = _vazgec;

        Controls.Add(Yerlesim);
        Controls.Add(_hataMesaji);
        Controls.Add(alt);
        Shown += (_, _) => IlkAlanaOdaklan();
    }

    protected LayoutControl Yerlesim { get; }

    /// <summary>
    /// Forma etiketli bir alan ekler. <paramref name="hataAlanlari"/>: bu kutuya düşecek hata mesajlarının alan adları
    /// (GecersizVeriException.AlanAdi, ör. "Hayvanın adı").
    /// </summary>
    protected T AlanEkle<T>(T editor, string etiket, params string[] hataAlanlari) where T : BaseEdit
    {
        editor.Name = etiket;
        editor.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        var oge = Yerlesim.Root.AddItem(etiket, editor);
        oge.AppearanceItemCaption.Font = new Font("Segoe UI", 9.5f);
        oge.AppearanceItemCaption.ForeColor = Tema.GriMetin;
        oge.TextLocation = DevExpress.Utils.Locations.Top;
        foreach (var alan in hataAlanlari.Append(etiket))
            _alanlar[alan] = editor;
        return editor;
    }

    /// <summary>Açıklama satırı (ör. "* zorunlu alan").</summary>
    protected void NotEkle(string metin, Color? renk = null)
    {
        var etiket = Etiket(metin, 8.5f, FontStyle.Regular, renk ?? Tema.GriMetin);
        var oge = Yerlesim.Root.AddItem(string.Empty, etiket);
        oge.TextVisible = false;
    }

    /// <summary>Alanlar eklendikten sonra pencere yüksekliğini içeriğe göre ayarlar (ekrandan taşmayacak şekilde).</summary>
    protected void BoyutuAyarla()
    {
        Yerlesim.Root.AddItem(new EmptySpaceItem { SizeConstraintsType = SizeConstraintsType.Custom, MinSize = new Size(1, 1), MaxSize = new Size(0, 4) });
        int icerik = Yerlesim.Root.MinSize.Height + 70;
        int ekran = Screen.FromPoint(Cursor.Position).WorkingArea.Height - 40;
        ClientSize = new Size(ClientSize.Width, Math.Min(icerik, ekran));
    }

    /// <summary>Alt sınıf: alanlardan varlığı oluşturup servise kaydeder. Kural bozulursa istisna fırlatır.</summary>
    protected abstract void Kaydet();

    private void KaydetTiklandi()
    {
        _hatalar.ClearErrors();
        HataYazisiniGoster(null);
        try
        {
            Cursor = Cursors.WaitCursor;
            Kaydet();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (GecersizVeriException hata) when (hata.AlanAdi is not null && _alanlar.TryGetValue(hata.AlanAdi, out var editor))
        {
            _hatalar.SetError(editor, hata.Message, ErrorType.Critical);
            HataYazisiniGoster("⚠  " + hata.Message);
            editor.Focus();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    /// <summary>Hata satırını açar (pencere de o kadar uzar) ya da kapatır; formun alanları yer değiştirmez.</summary>
    private void HataYazisiniGoster(string? metin)
    {
        bool goster = metin is not null;
        if (_hataMesaji.Visible == goster)
        {
            _hataMesaji.Text = metin ?? string.Empty;
            return;
        }
        _hataMesaji.Text = metin ?? string.Empty;
        _hataMesaji.Visible = goster;
        Height += goster ? _hataMesaji.Height : -_hataMesaji.Height;
    }

    private void IlkAlanaOdaklan() => _alanlar.Values.FirstOrDefault(e => e.Enabled && !e.Properties.ReadOnly)?.Focus();

    /// <summary>"4,2" ya da "4.2" → 4,2; boşsa null. Sayı değilse alanın adıyla hata fırlatır.</summary>
    protected static decimal? OndalikOku(BaseEdit kutu, string alanAdi)
    {
        var metin = (kutu.Text ?? string.Empty).Trim().Replace('.', ',');
        if (metin.Length == 0)
            return null;
        if (decimal.TryParse(metin, System.Globalization.NumberStyles.Number, new System.Globalization.CultureInfo("tr-TR"), out var sayi))
            return sayi;
        throw new GecersizVeriException(alanAdi, $"{alanAdi} bir sayı olmalıdır (ör. 4,2).");
    }

    // ---------------- Seçim kutuları (hasta, hekim, aşı) ----------------

    /// <summary>Yazdıkça süzülen seçim kutusu hazırlar.</summary>
    protected static void SecimKutusu(LookUpEdit kutu, string ipucu)
    {
        kutu.Properties.DisplayMember = nameof(Secenek.Gosterim);
        kutu.Properties.ValueMember = nameof(Secenek.Id);
        kutu.Properties.NullText = string.Empty;
        kutu.Properties.NullValuePrompt = ipucu;
        kutu.Properties.SearchMode = SearchMode.AutoSearch; // Yazdıkça liste süzülür; AutoFilter eşleşme yokken alakasız bir satırı seçebiliyordu
        kutu.Properties.TextEditStyle = TextEditStyles.Standard;
        kutu.Properties.ShowHeader = false;
        kutu.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Gosterim)));
    }

    protected static List<Secenek> HastaSecenekleri()
        => new HayvanServisi().HastaListesi()
            .OrderBy(h => h.Ad, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true))
            .Select(h => new Secenek(h.Id, $"{h.Ad} · {h.IrkVeyaTur} · {h.SahipAdi}"))
            .ToList();

    protected static List<Secenek> HekimSecenekleri()
        => new VeterinerServisi().Listele().Select(v => new Secenek(v.Id, v.GosterimAdi())).ToList();

    /// <summary>Son eklenen iki alanı aynı satıra koyar (form kısa kalsın, küçük ekranlara sığsın).</summary>
    protected void YanYana(BaseEdit sol, BaseEdit sag)
        => Yerlesim.GetItemByControl(sag).Move(Yerlesim.GetItemByControl(sol), InsertType.Right);

    /// <summary>Seçim kutusundaki bir satır.</summary>
    public sealed record Secenek(int Id, string Gosterim);
}
