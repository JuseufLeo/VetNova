using System.Runtime.InteropServices;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Aşılar ekranının sağındaki hatırlatma paneli: yapay zeka yazar, kullanıcı düzenler, onaylar ve kopyalar.
/// Uygulama mesaj göndermez; bu yüzden ekranda "gönderildi" değil "hazırlandı" yazar.
/// </summary>
/// <remarks>
/// - İstek arka planda çalışır; başka satır seçilirse iptal edilir ve geç gelen cevap yanlış hastada gösterilmez.
/// - "Kopyala" yalnızca ekrandaki metin onaylıyken açıktır (HatirlatmaTaslagi.Onayli).
/// - Panelin bütün halleri tek yerden (PaneliGoster) çizilir; düğmeler hiçbir zaman birbirinden kopuk kalmaz.
/// </remarks>
public partial class AsilarEkrani
{
    private static readonly Color PanelIci = Color.FromArgb(40, 35, 82);
    private static readonly Color PanelYazisi = Color.FromArgb(232, 230, 250);
    private static readonly Color AcikMercan = Color.FromArgb(255, 150, 135); // Koyu zeminde okunaklı mercan

    private readonly AsiHatirlatmaServisi _hatirlatmalar = new();
    private YapayZekaAsistani? _asistan;
    private CancellationTokenSource? _yzIptal;
    private HatirlatmaTaslagi? _taslak;
    private bool _yaziyor, _onaySuruyor, _kopyalandi, _metinYukleniyor;

    private readonly LabelControl _panelBos = Etiket("Hatırlatma hazırlamak için listeden bir aşı seçin.", 11f, FontStyle.Regular, Tema.SolukBeyaz);
    private readonly TableLayoutPanel _panel = new() { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Tema.Lacivert, Margin = new Padding(0), Visible = false };
    private readonly LabelControl _panelDurumu = PanelEtiketi(9f, Tema.SolukBeyaz);
    private readonly LabelControl _panelHasta = PanelEtiketi(13f, Color.White, FontStyle.Bold);
    private readonly LabelControl _panelSahip = PanelEtiketi(9.5f, Tema.SolukBeyaz);
    private readonly SimpleButton _hazirla = AnaDugme("Hatırlatma hazırla");
    private readonly LabelControl _kapsam = PanelEtiketi(9.5f, PanelYazisi);
    private readonly LabelControl _uyari = PanelEtiketi(9.5f, Tema.Sari);
    private readonly MemoEdit _metin = new();
    private readonly LabelControl _kaynak = PanelEtiketi(9f, Tema.SolukBeyaz);
    private readonly LabelControl _sayac = PanelEtiketi(9f, Tema.SolukBeyaz);
    private readonly SimpleButton _onayla = AnaDugme("Onayla");
    private readonly SimpleButton _kopyala = AnaDugme("Kopyala");
    private readonly LabelControl _panelBilgi = PanelEtiketi(9.5f, Tema.SolukBeyaz);

    private const int KapsamSatiri = 3, UyariSatiri = 4;

    /// <summary>Panelde düzenlenmiş ama onaylanmamış metin var mı?</summary>
    private bool Duzenlendi => _taslak is { OnaysizDegisiklikVar: true };

    /// <summary>Uygulama kapanırken sorulacak metin: düzenlenmiş ama onaylanmamış hatırlatma varsa kapatmadan önce sorulur.</summary>
    public override string? KapanisUyarisi => Duzenlendi
        ? $"Aşılar ekranında {_secili?.HastaAdi} için düzenlediğiniz hatırlatma metni henüz onaylanmadı. " +
          "VetNova'yı kapatırsanız yaptığınız değişiklikler silinir."
        : null;

    /// <summary>Düzenlenmiş ama onaylanmamış metin silinmeden önce sorar. Böyle bir metin yoksa sormadan true döner.</summary>
    private bool DuzenlemelerBirakilsinMi()
        => !Duzenlendi || Arayuz.Onayla(FindForm(),
            $"{_secili?.HastaAdi} için düzenlediğiniz hatırlatma metni henüz onaylanmadı. Devam ederseniz yaptığınız değişiklikler silinir.\n\n" +
            "Devam edilsin mi?");

    /// <summary>Paneldeki taslağı bırakır; yapay zeka yazıyorsa isteği iptal eder.</summary>
    private void TaslagiBirak()
    {
        _yzIptal?.Cancel();
        _yzIptal = null;
        _yaziyor = false;
        TaslagiYukle(null);
    }

    private void TaslagiYukle(HatirlatmaTaslagi? taslak)
    {
        if (taslak is not null)
            taslak.Metin = taslak.Metin.Replace("\r\n", "\n"); // Panelde tek biçim: karşılaştırmalar satır sonundan etkilenmesin
        _taslak = taslak;
        _kopyalandi = false;
        _metinYukleniyor = true;
        _metin.Text = (taslak?.Metin ?? string.Empty).Replace("\n", "\r\n"); // Metin kutusu Windows satır sonu ister
        _metinYukleniyor = false;
    }

    // ================= İşlemler =================

    private async Task HazirlaAsync()
    {
        if (_yaziyor || _onaySuruyor || _secili is not { } satir || satir.Durum == AsiDurumu.Guncel || !DuzenlemelerBirakilsinMi())
            return;

        TaslagiBirak();
        var iptal = _yzIptal = new CancellationTokenSource();
        _yaziyor = true;
        PaneliGoster();
        try
        {
            _asistan ??= await Task.Run(() => new YapayZekaAsistani()); // Ayar dosyası okunur; ekran beklemesin
            var asistan = _asistan;
            var taslak = await Task.Run(() => asistan.HatirlatmaHazirlaAsync(satir.AsiKaydiId, iptal.Token), iptal.Token);
            if (_yzIptal == iptal && !IsDisposed && _secili?.AsiKaydiId == taslak.SecilenAsiKaydiId)
                TaslagiYukle(taslak);
        }
        catch (OperationCanceledException)
        {
            // Başka satır seçildi; panel artık o satırı gösteriyor.
        }
        catch (Exception hata)
        {
            if (_yzIptal == iptal && !IsDisposed)
                Program.HataGoster(hata);
        }
        finally
        {
            if (_yzIptal == iptal && !IsDisposed)
            {
                _yzIptal = null;
                _yaziyor = false;
                PaneliGoster();
            }
        }
    }

    private async Task OnaylaAsync()
    {
        if (_onaySuruyor || _taslak is not { Onayli: false, OnaylanabilirMi: true } taslak)
            return;
        _onaySuruyor = true;
        PaneliGoster();
        try
        {
            await Task.Run(() => _hatirlatmalar.Onayla(taslak));
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
            return;
        }
        finally
        {
            _onaySuruyor = false;
            if (!IsDisposed)
                PaneliGoster();
        }
        await YenileAsync(); // Listedeki "Hatırlatma" tarihi görünsün
    }

    private void Kopyala()
    {
        if (_taslak is not { Onayli: true } taslak)
            return;
        try
        {
            // Pano kısa süre başka bir programda açık olabilir: birkaç kez denenir.
            Clipboard.SetDataObject(taslak.Metin.Replace("\n", "\r\n"), copy: true, retryTimes: 5, retryDelay: 100);
            _kopyalandi = true;
            PaneliGoster();
        }
        catch (ExternalException hata)
        {
            HataGunlugu.Yaz(hata);
            MessageBox.Show(FindForm(), "Metin panoya kopyalanamadı; pano başka bir program tarafından kullanılıyor. Birazdan tekrar deneyin.",
                "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void MetinDegisti()
    {
        if (_metinYukleniyor || _taslak is null)
            return;
        _taslak.Metin = _metin.Text.Replace("\r\n", "\n");
        _kopyalandi = false;
        PaneliGoster();
    }

    // ================= Görünüm =================

    /// <summary>Paneli şu anki duruma göre çizer: seçim yok / hazır değil / yapay zeka yazıyor / taslak var.</summary>
    private void PaneliGoster()
    {
        _gorunum.Invalidate(); // Seçili satırın rengi
        _panelBos.Visible = _secili is null;
        _panel.Visible = _secili is not null;
        if (_secili is not { } satir)
            return;

        bool guncel = satir.Durum == AsiDurumu.Guncel;
        _panelHasta.Text = satir.HastaAdi;
        _panelSahip.Text = $"{satir.SahipAdi} · {satir.AsiAdi}";

        _hazirla.Text = _yaziyor ? "Yapay zeka yazıyor…" : _taslak is null ? "Hatırlatma hazırla" : "↻  Yeniden hazırla";
        DugmeyiAyarla(_hazirla, !_yaziyor && !_onaySuruyor && !guncel, _taslak is null ? Tema.Mor : Color.FromArgb(60, 54, 104), Color.White);

        _panelDurumu.Text = _yaziyor ? "Mesaj yazılıyor, lütfen bekleyin"
            : _taslak is null ? (guncel ? "Hatırlatma gerekmiyor" : "Henüz hazırlanmadı")
            : _taslak.Onayli ? "Onaylandı"
            : "Onay bekliyor";

        SatirMetni(_kapsam, KapsamSatiri, _taslak is { } t
            ? "Mesajın kapsadığı aşılar:\n" + string.Join("\n", t.Kapsam.Select(k => "•  " + k))
            : guncel ? "Bu aşı güncel. Hatırlatma, zamanı yaklaşan veya geciken aşılar için hazırlanır."
            : "Mesaj, sahibin bütün hayvanlarının geciken ve yaklaşan aşılarını kapsar.");
        SatirMetni(_uyari, UyariSatiri, UyariMetni(satir));

        _metin.Properties.ReadOnly = _taslak is null || _onaySuruyor;
        _metin.Properties.NullValuePrompt = _yaziyor
            ? "Yapay zeka mesajı yazıyor…\r\n\r\nCevap gelmezse hazır şablon gösterilir."
            : guncel ? string.Empty
            : "\"Hatırlatma hazırla\"ya basın. Mesaj burada görünür; onaylamadan önce düzenleyebilirsiniz.";

        _kaynak.Text = _taslak is null ? string.Empty : $"Kaynak: {_taslak.KaynakMetni}";
        SayaciGoster();

        DugmeyiAyarla(_onayla, !_onaySuruyor && _taslak is { Onayli: false, OnaylanabilirMi: true }, Tema.Mor, Color.White);
        _onayla.Text = _taslak is { Onayli: true } ? "Onaylandı ✓" : _taslak?.KayitId is not null ? "Yeniden onayla" : "Onayla";
        DugmeyiAyarla(_kopyala, !_onaySuruyor && _taslak is { Onayli: true }, Tema.Nane, Tema.KoyuMetin);

        (_panelBilgi.Text, _panelBilgi.Appearance.ForeColor) = BilgiMetni();
    }

    private string UyariMetni(AsiListesiSatiri satir)
    {
        var satirlar = new List<string>();
        if (_taslak is { YapayZekaIleHazirlandi: false } taslak)
            satirlar.Add($"⚠  Yapay zeka cevap vermedi, hazır şablon kullanıldı. {taslak.SablonNedeni}".TrimEnd());
        if (_taslak is null or { KayitId: null } && (_taslak?.OncekiHazirlanmaTarihi ?? satir.SonHatirlatma) is { } onceki)
            satirlar.Add($"Daha önce {onceki.ToString("dd.MM.yyyy", Turkce)} tarihinde hatırlatma hazırlanmıştı.");
        return string.Join("\n", satirlar);
    }

    private void SayaciGoster()
    {
        if (_taslak is null)
        {
            _sayac.Text = string.Empty;
            return;
        }
        int fazla = _taslak.MetinUzunlugu - Hatirlatma.EnFazlaMetin;
        _sayac.Text = fazla > 0
            ? $"{_taslak.MetinUzunlugu} / {Hatirlatma.EnFazlaMetin} · {fazla} karakter fazla"
            : $"{_taslak.MetinUzunlugu} / {Hatirlatma.EnFazlaMetin}";
        _sayac.Appearance.ForeColor = fazla > 0 ? AcikMercan : fazla > -200 ? Tema.Sari : Tema.SolukBeyaz;
    }

    private (string Metin, Color Renk) BilgiMetni() => _taslak switch
    {
        null => (string.Empty, Tema.SolukBeyaz),
        { MetinUzunlugu: > Hatirlatma.EnFazlaMetin } => ("Metin çok uzun; onaylamak için kısaltın.", AcikMercan),
        { MetinUzunlugu: 0 } => ("Metin boş bırakılamaz.", AcikMercan),
        { Onayli: true } when _kopyalandi => ("✓ Panoya kopyalandı. Mesajı kendiniz iletin.", Tema.Nane),
        { Onayli: true } t => ($"✓ Hatırlatma hazırlandı: {t.OnayTarihi?.ToString("dd.MM.yyyy HH:mm", Turkce)}", Tema.Nane),
        { KayitId: not null } => ("Metin değişti. Kopyalamak için yeniden onaylayın.", Tema.Sari),
        _ => ("Kontrol edip onaylayın; sonra kopyalayabilirsiniz.", Tema.SolukBeyaz),
    };

    /// <summary>Çok satırlı etiketin metnini yazar ve satır yüksekliğini metne göre ayarlar (boşsa satır kapanır).</summary>
    private void SatirMetni(LabelControl etiket, int satir, string metin)
    {
        etiket.Text = metin;
        int genislik = _panel.ClientSize.Width;
        float yukseklik = 0;
        if (metin.Length > 0 && genislik > 0)
            yukseklik = TextRenderer.MeasureText(metin, etiket.Appearance.Font, new Size(genislik - 6, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 12;
        if (Math.Abs(_panel.RowStyles[satir].Height - yukseklik) > 0.5f)
            _panel.RowStyles[satir].Height = yukseklik;
    }

    /// <summary>
    /// Kaydırma çubuğu yalnızca metin kutuya sığmayınca görünür. DevExpress'in AutoHideScrollBars ayarı kullanılmadı:
    /// metin kodla yüklenince (yapay zekanın mesajı gelince) uzun metinde bile çubuğu göstermiyor.
    /// </summary>
    private void KaydirmaCubugunuAyarla()
    {
        const int kenar = 4; // Yazı ile kutunun kenarı arasındaki boşluk
        var alan = new Size(Math.Max(1, _metin.ClientSize.Width - 2 * kenar), int.MaxValue);
        int yukseklik = TextRenderer.MeasureText(_metin.Text + " ", _metin.Properties.Appearance.Font, alan,
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding).Height;
        var cubuk = yukseklik > _metin.ClientSize.Height - kenar ? ScrollBars.Vertical : ScrollBars.None;
        if (_metin.Properties.ScrollBars != cubuk)
            _metin.Properties.ScrollBars = cubuk;
    }

    /// <summary>Özel renkli düğme kapalıyken de renkli kaldığı için kapalı hali elle soluklaştırılır.</summary>
    private static void DugmeyiAyarla(SimpleButton dugme, bool acik, Color zemin, Color yazi)
    {
        dugme.Enabled = acik;
        dugme.Appearance.BackColor = acik ? zemin : PanelIci;
        dugme.Appearance.ForeColor = acik ? yazi : Color.FromArgb(150, 145, 185);
    }

    private static LabelControl PanelEtiketi(float punto, Color renk, FontStyle stil = FontStyle.Regular)
    {
        var etiket = Etiket(string.Empty, punto, stil, renk, tekSatir: true);
        etiket.BackColor = Tema.Lacivert;
        return etiket;
    }

    // ================= Kurulum =================

    private Control HatirlatmaPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Tema.Lacivert) { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0), Padding = new Padding(20, 16, 20, 12) };

        _panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Satir(Control kontrol, SizeType tur, float yukseklik)
        {
            _panel.RowStyles.Add(new RowStyle(tur, yukseklik));
            kontrol.Dock = DockStyle.Fill;
            kontrol.Margin = new Padding(0);
            _panel.Controls.Add(kontrol, 0, _panel.RowStyles.Count - 1);
        }

        var baslik = new Panel { BackColor = Tema.Lacivert };
        var rozet = new Label { Text = "✦", ForeColor = Color.White, BackColor = Tema.Mor, Width = 34, Height = 34, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 12f), Location = new Point(0, 4) };
        var ad = PanelEtiketi(12f, Color.White, FontStyle.Bold);
        ad.Text = "Hatırlatma";
        ad.Location = new Point(44, 1);
        _panelDurumu.Location = new Point(45, 24);
        baslik.Controls.AddRange([rozet, ad, _panelDurumu]);
        Satir(baslik, SizeType.Absolute, 50);

        var hasta = new Panel { BackColor = Tema.Lacivert };
        _panelHasta.Location = new Point(0, 0);
        _panelSahip.AutoSizeMode = LabelAutoSizeMode.None;
        _panelSahip.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        _panelSahip.Dock = DockStyle.Bottom;
        _panelSahip.Height = 26;
        _panelSahip.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        hasta.Controls.AddRange([_panelHasta, _panelSahip]);
        Satir(hasta, SizeType.Absolute, 54);

        var hazirlaKutusu = new Panel { BackColor = Tema.Lacivert, Padding = new Padding(0, 0, 0, 8) };
        _hazirla.Dock = DockStyle.Fill;
        _hazirla.Click += async (_, _) => await HazirlaAsync();
        hazirlaKutusu.Controls.Add(_hazirla);
        Satir(hazirlaKutusu, SizeType.Absolute, 46);

        foreach (var etiket in new[] { _kapsam, _uyari })
        {
            etiket.AutoSizeMode = LabelAutoSizeMode.None;
            etiket.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            etiket.Appearance.TextOptions.VAlignment = VertAlignment.Top;
            Satir(etiket, SizeType.Absolute, 0); // Yüksekliği SatirMetni ayarlar
        }

        _metin.BorderStyle = BorderStyles.NoBorder;
        foreach (var gorunum in new[] { _metin.Properties.Appearance, _metin.Properties.AppearanceFocused, _metin.Properties.AppearanceReadOnly })
        {
            gorunum.BackColor = PanelIci;
            gorunum.ForeColor = PanelYazisi;
            gorunum.Font = new Font("Segoe UI", 10.5f);
            gorunum.Options.UseBackColor = gorunum.Options.UseForeColor = gorunum.Options.UseFont = true;
        }
        _metin.Properties.NullValuePromptShowForEmptyValue = true;
        _metin.Properties.ScrollBars = ScrollBars.None; // KaydirmaCubugunuAyarla gerekince açar
        _metin.EditValueChanged += (_, _) => { KaydirmaCubugunuAyarla(); MetinDegisti(); };
        _metin.SizeChanged += (_, _) => KaydirmaCubugunuAyarla();
        Satir(_metin, SizeType.Percent, 100);

        var altYazi = new Panel { BackColor = Tema.Lacivert, Padding = new Padding(0, 4, 0, 0) };
        _kaynak.Dock = DockStyle.Left;
        _sayac.Dock = DockStyle.Right;
        altYazi.Controls.AddRange([_kaynak, _sayac]);
        Satir(altYazi, SizeType.Absolute, 28);

        var dugmeler = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, BackColor = Tema.Lacivert };
        dugmeler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        dugmeler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _onayla.Dock = _kopyala.Dock = DockStyle.Fill;
        _onayla.Margin = new Padding(0, 0, 5, 0);
        _kopyala.Margin = new Padding(5, 0, 0, 0);
        _onayla.Click += async (_, _) => await OnaylaAsync();
        _kopyala.Click += (_, _) => Kopyala();
        dugmeler.Controls.Add(_onayla, 0, 0);
        dugmeler.Controls.Add(_kopyala, 1, 0);
        Satir(dugmeler, SizeType.Absolute, 38);

        var bilgi = new Panel { BackColor = Tema.Lacivert, Padding = new Padding(0, 8, 0, 0) };
        _panelBilgi.Dock = DockStyle.Top;
        bilgi.Controls.Add(_panelBilgi);
        Satir(bilgi, SizeType.Absolute, 30);

        _panelBos.BackColor = Tema.Lacivert;
        _panelBos.Dock = DockStyle.Top;
        _panel.Resize += (_, _) => { if (_panel.Visible) PaneliGoster(); };
        Disposed += (_, _) => _yzIptal?.Cancel();

        kutu.Controls.Add(_panel);
        kutu.Controls.Add(_panelBos);
        return kutu;
    }
}
