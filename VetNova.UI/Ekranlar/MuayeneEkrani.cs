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
/// Muayene ekranı ("B" tasarımı, docs/tasarim/2-muayene.webp). Solda vital değerler, şikayet, hekim notu, tanı/tedavi,
/// önceki ziyaret kartları ve işlem/ilaç tablosu; sağda koyu yapay zeka paneli (tıbbi kayıt / sahibe mesaj, uyarılar).
/// Açık muayene yokken "Bekleyen hastalar" listesi görünür (MuayeneEkrani.Bekleyenler.cs).
/// </summary>
/// <remarks>
/// - Yazılanlar birkaç saniye sonra kendiliğinden kaydedilir (MuayeneServisi.FormuKaydet). Hatalı değer (ör. 52 °C)
///   kaydedilmez, üst şeritte nedeni yazılır.
/// - Alerji–ilaç çakışması ve tekrarlayan şikayet yapay zekaya bırakılmaz: KlinikUyarilar kurallarla, anında bulur.
/// - Yapay zeka taslağı hekim "Onayla ve kayda ekle" demeden kaydedilmez; hekim taslağı onaylamadan önce düzeltebilir.
/// - Yapay zeka 20 saniyede cevap vermezse istek iptal edilir, panelde anlaşılır mesaj çıkar; ekran hiçbir an donmaz.
/// </remarks>
public partial class MuayeneEkrani : EkranTemeli
{
    private static readonly CultureInfo Turkce = new("tr-TR");
    private static readonly Color PanelIci = Color.FromArgb(40, 35, 82);
    private static readonly Font BosTabloYazisi = new("Segoe UI", 9.5f);

    private readonly MuayeneServisi _muayeneler = new();
    private readonly FaturaServisi _faturalar = new();
    private YapayZekaAsistani? _asistan;

    private int? _muayeneId;
    private Muayene? _muayene;
    private List<Muayene> _gecmis = new();
    private MuayeneTaslagi? _taslak;
    private bool _taslakOnaylandi;
    private string _tibbiMetin = string.Empty;
    private string _sahipMetin = string.Empty;
    private CancellationTokenSource? _yzIptal;
    private bool _sahipGorunuyor; // Yapay zeka panelinde "Sahibe mesaj" sekmesi mi açık

    // Otomatik kayıt: alan değişince 1,5 sn sonra kaydedilir; aynı anda iki kayıt yapılmaz.
    private readonly System.Windows.Forms.Timer _kayitZamanlayici = new() { Interval = 1500 };
    private readonly SemaphoreSlim _kayitKilidi = new(1, 1);
    private bool _dolduruluyor;
    private bool _degisti;
    private bool _ayrilmaSoruluyor;
    private bool _gecisSuruyor; // Muayene açılıyor ya da listeye dönülüyor
    private List<GecersizVeriException> _gecersizler = new(); // Son otomatik kayıtta atlanan değerler

    // ----- Üst şerit -----
    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Tema.Zemin, Margin = new Padding(0) };
    private readonly SimpleButton _geri = IkincilDugme("←  Bekleyen hastalar", 176);
    private readonly LabelControl _yol = Etiket("Muayene  ›", 11f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
    private readonly LabelControl _baslik = Etiket(string.Empty, 18f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _durumRozeti = Etiket(string.Empty, 9f, FontStyle.Bold, Tema.Mor, tekSatir: true);
    private readonly LabelControl _hastaBilgisi = Etiket(string.Empty, 10.5f, FontStyle.Regular, Tema.KoyuMetin, tekSatir: true);
    private readonly LabelControl _alerji = Etiket(string.Empty, 9.5f, FontStyle.Bold, Tema.Mercan, tekSatir: true);
    private readonly LabelControl _kayitDurumu = Etiket(string.Empty, 9.5f, FontStyle.Bold, Tema.GriMetin, tekSatir: true);

    // ----- Sol: form -----
    private readonly VitalKutusu _kilo = new("Kilo", "kg", Color.FromArgb(236, 233, 255), Tema.Mor);
    private readonly VitalKutusu _ates = new("Ateş", "°C", Color.FromArgb(253, 228, 224), Tema.Mercan);
    private readonly VitalKutusu _nabiz = new("Nabız", "/dk", Color.FromArgb(252, 231, 243), Color.FromArgb(190, 24, 93), tamSayi: true);
    private readonly VitalKutusu _solunum = new("Solunum", "/dk", Color.FromArgb(220, 247, 239), Color.FromArgb(16, 135, 107), tamSayi: true);
    private readonly TextEdit _sikayet = new();
    private readonly LookUpEdit _hekim = new();
    private readonly MemoEdit _hekimNotu = new();
    private readonly TextEdit _tani = new();
    private readonly TextEdit _tedavi = new();
    private readonly LabelControl _gecmisBaglantisi = Etiket(string.Empty, 9.5f, FontStyle.Bold, Tema.Mor, tekSatir: true);
    private readonly TableLayoutPanel _ziyaretKartlari = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White, Margin = new Padding(0) };
    private readonly LookUpEdit _hizmetSecimi = new();
    private readonly TextEdit _doz = new();
    private readonly SpinEdit _adet = new();
    private readonly SimpleButton _kalemEkle = AcikDugme("+ Ekle", 72);
    private readonly SimpleButton _kalemSil = TehlikeDugmesi("Sil", 56);
    private readonly GridControl _kalemTablosu = new();
    private readonly GridView _kalemGorunumu = new();
    private readonly LabelControl _toplam = Etiket("0 ₺", 18f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly SimpleButton _faturaKes = IkincilDugme("Fatura kes", 140);
    private readonly SimpleButton _tamamla = AnaDugme("Muayeneyi tamamla");

    // ----- Sağ: yapay zeka paneli -----
    private readonly LabelControl _yzDurumu = Etiket("Hekim notunu yazın, sonra düzenletin.", 8.5f, FontStyle.Regular, Tema.SolukBeyaz, tekSatir: true);
    private readonly SimpleButton _duzenle = new() { Text = "✦  Düzenle", Width = 120, Height = 32, Cursor = Cursors.Hand };
    private readonly CheckButton _tibbiSekme = new() { Text = "Tıbbi kayıt", Checked = true, GroupIndex = 7 };
    private readonly CheckButton _sahipSekme = new() { Text = "Sahibe mesaj", GroupIndex = 7 };
    private readonly MemoEdit _taslakMetni = new();
    private readonly XtraScrollableControl _uyarilar = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly SimpleButton _onayla = AnaDugme("✓  Onayla ve kayda ekle");

    public MuayeneEkrani()
    {
        Padding = new Padding(20, 12, 20, 18);
        for (int i = 0; i < 3; i++)
            _ziyaretKartlari.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var ust = UstSeritOlustur();
        _kok.Controls.Add(ust, 0, 0);
        _kok.SetColumnSpan(ust, 2);
        _kok.Controls.Add(FormKartiOlustur(), 0, 1);
        _kok.Controls.Add(YapayZekaPaneliOlustur(), 1, 1);
        Controls.Add(_kok);
        _kok.Visible = false; // İlk açılışta bekleyen hastalar listesi görünür
        Controls.Add(BekleyenlerOlustur());

        _kayitZamanlayici.Tick += async (_, _) =>
        {
            _kayitZamanlayici.Stop();
            await KaydetAsync(sessiz: true);
        };
        VisibleChanged += async (_, _) =>
        {
            if (!Visible && _degisti)
                await KaydetAsync(sessiz: true); // Başka ekrana geçerken yazılanlar kaybolmasın
        };
        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    public override string Baslik => _muayene is null ? "Muayene" : $"Muayene · {_muayene.Hayvan.Ad}";

    /// <summary>Ekran her açıldığında: açık muayene varsa yeniden okunur, yoksa bugün bekleyen hastalar listelenir.</summary>
    public override async Task YenileAsync()
    {
        if (_muayeneId is null)
        {
            await BekleyenleriGosterAsync();
            return;
        }
        if (!_degisti)
            await YukleAsync();
        else
            await SecimListeleriniYenileAsync(); // Kaydedilemeyen yazılar dururken de yeni hizmet ve hekim görünsün
    }

    /// <summary>Yalnızca hekim ve hizmet seçim listelerini yeniden okur; ekrandaki yazılara dokunmaz.</summary>
    private async Task SecimListeleriniYenileAsync()
    {
        try
        {
            var (hizmetler, hekimler) = await Task.Run(() => (new HizmetServisi().Listele(), new VeterinerServisi().Listele()));
            if (!IsDisposed)
                SecimListeleriniDoldur(hizmetler, hekimler);
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private void SecimListeleriniDoldur(List<Hizmet> hizmetler, List<Veteriner> hekimler)
    {
        _hekim.Properties.DataSource = hekimler.Select(v => new Secenek(v.Id, v.GosterimAdi())).ToList();
        _hizmetSecimi.Properties.DataSource = hizmetler
            .OrderBy(x => x is Ilac).ThenBy(x => x.Ad, StringComparer.Create(Turkce, false))
            .Select(x => new Secenek(x.Id, x.Ad, x is Ilac ? "İlaç" : "İşlem", Para(x.BirimFiyat)))
            .ToList();
    }

    /// <summary>Ana ekrandaki "Muayeneyi başlat", akış tablosu ve takvimdeki sağ tık menüsü buradan açar.</summary>
    public Task RandevudanAcAsync(int randevuId)
        => AcAsync(() => _muayeneler.RandevudanAc(randevuId), ayniMuayene: _muayene?.RandevuId == randevuId);

    /// <summary>Hasta kartındaki "Muayene başlat": bugünkü randevusu varsa o, yoksa randevusuz (acil) muayene.</summary>
    public Task HastaIcinAcAsync(int hayvanId)
        => AcAsync(() =>
        {
            var hekim = new VeterinerServisi().VarsayilanHekim()
                ?? throw new GecersizVeriException("Muayene başlatmak için önce Klinik tanımları ekranından bir veteriner ekleyin.");
            return _muayeneler.HastaIcinAc(hayvanId, hekim.Id);
        }, ayniMuayene: _muayene?.HayvanId == hayvanId);

    /// <param name="ayniMuayene">Zaten açık olan muayene yeniden açılıyor; yapay zeka taslağı yerinde kalır.</param>
    private async Task AcAsync(Func<int> acici, bool ayniMuayene = false)
    {
        if (_gecisSuruyor)
            return; // Aynı satıra hızlı iki kez basılınca ikinci basış ikinci bir muayene açmasın
        _gecisSuruyor = true;
        try
        {
            if (ayniMuayene ? !await AyrilabilirMiAsync(yazilarKaybolur: true) : !await MuayeneBirakilabilirMiAsync())
                return;
            var id = await Task.Run(acici); // Veritabanı işi arka planda: ekran donmaz
            if (id != _muayeneId)
                TaslagiBirak();
            _muayeneId = id;
            await YukleAsync();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _gecisSuruyor = false;
        }
    }

    // ================= Bekleyen hastalara dönüş =================

    /// <summary>Muayene açıkken sol menüdeki Muayene simgesine tekrar basıldı: geri düğmesiyle aynı iş.</summary>
    public override Task MenudenTekrarSecildiAsync() => ListeyeDonAsync();

    /// <summary>
    /// Açık muayeneden bekleyen hastalar listesine döner. Yazılanlar önce kaydedilir; kaybolacak bir şey varsa sorulur ve
    /// kullanıcı "Hayır" derse muayene açık kalır.
    /// </summary>
    private async Task ListeyeDonAsync()
    {
        if (_gecisSuruyor)
            return;
        _gecisSuruyor = true;
        try
        {
            if (_muayene is not null)
            {
                if (!await MuayeneBirakilabilirMiAsync())
                    return;
                if (AcilMuayeneKurali.BitmisSayilir(_muayene.RandevuId, _tani.Text, _muayene.Fatura is not null)
                    && !Onayla(FindForm(), $"{_muayene.Hayvan.Ad} için bu randevusuz muayenenin tanısı yazılmış ya da faturası kesilmiş; " +
                        "listeye dönünce bitmiş sayılır ve bekleyen hastalar arasında görünmez.\n\nYine de dönülsün mü?"))
                    return;
            }
            MuayeneyiKapat();
            await BekleyenleriGosterAsync();
            _bekleyenTablosu.Focus();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _gecisSuruyor = false;
        }
    }

    /// <summary>Yazılanları kaydeder; geçersiz değer ya da onaylanmamış yapay zeka taslağı varsa sorar.</summary>
    private async Task<bool> MuayeneBirakilabilirMiAsync()
    {
        bool kaydedilmemisVardi = KaydedilmemisVar;
        if (!await AyrilabilirMiAsync(yazilarKaybolur: true))
            return false;
        if (_muayene is null || _taslak is null || _taslakOnaylandi
            || Onayla(FindForm(), $"{_muayene.Hayvan.Ad} için hazırlanan yapay zeka taslağı onaylanmadı; çıkarsanız silinir.\n\nYine de çıkılsın mı?"))
            return true;
        if (kaydedilmemisVardi && _gecersizler.Count > 0)
            _degisti = true; // Muayenede kalındı: ekrandaki geçersiz değer hâlâ kaydedilmemiş durumda
        return false;
    }

    private void MuayeneyiKapat()
    {
        _kayitZamanlayici.Stop();
        TaslagiBirak();
        _muayeneId = null;
        _muayene = null;
        _degisti = false;
        _gecersizler.Clear();
    }

    /// <summary>Süren yapay zeka isteğini iptal eder ve taslağı siler (başka muayeneye geçilirken).</summary>
    private void TaslagiBirak()
    {
        _yzIptal?.Cancel();
        _yzIptal = null;
        _duzenle.Enabled = true;
        _taslak = null;
        _taslakOnaylandi = false;
        _tibbiMetin = _sahipMetin = string.Empty;
    }

    // ================= Veri =================

    private async Task YukleAsync()
    {
        if (_muayeneId is not { } id)
            return;
        try
        {
            var (muayene, gecmis, hizmetler, hekimler) = await Task.Run(() =>
            {
                var m = _muayeneler.DetayGetir(id);
                return (m, _muayeneler.OncekiZiyaretler(m.HayvanId, id), new HizmetServisi().Listele(), new VeterinerServisi().Listele());
            });
            if (_muayeneId != id)
                return; // Bu arada listeye dönüldü ya da başka muayene açıldı
            _muayene = muayene;
            _gecmis = gecmis;
            FormuDoldur(hizmetler, hekimler);
            _kok.Visible = true;
            _bekleyenler.Visible = false;
            if (Visible && FindForm() is { } pencere)
                pencere.Text = $"VetNova — {Baslik}";
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private void FormuDoldur(List<Hizmet> hizmetler, List<Veteriner> hekimler)
    {
        var m = _muayene!;
        var h = m.Hayvan;
        _dolduruluyor = true;
        try
        {
            // Üst şerit
            var bilgi = new[] { h.Irk ?? h.Tur.GorunenAd(), h.DogumTarihi is null ? null : h.YasMetni(), h.Sahip?.AdSoyad }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            _baslik.Text = h.Ad.Length > 20 ? h.Ad[..19] + "…" : h.Ad;
            _hastaBilgisi.Text = string.Join(" · ", bilgi);
            _alerji.Text = string.IsNullOrWhiteSpace(h.Alerjiler) ? string.Empty : $"   ⚠ Alerji: {h.Alerjiler}";
            _durumRozeti.Text = m.Randevu is null ? "Acil (randevusuz)" : $"Randevu: {m.Randevu.Durum.GorunenAd()}";
            _kayitDurumu.Text = string.Empty;

            // Vital değerler
            _kilo.DegeriYaz(m.Kilo);
            _ates.DegeriYaz(m.Ates);
            _nabiz.DegeriYaz(m.Nabiz);
            _solunum.DegeriYaz(m.Solunum);
            VitalDurumlariniGuncelle();

            _sikayet.Text = m.Sikayet ?? string.Empty;
            SecimListeleriniDoldur(hizmetler, hekimler);
            _hekim.EditValue = m.VeterinerId;
            _hekimNotu.Text = m.HekimNotu ?? string.Empty;
            _tani.Text = m.Tani ?? string.Empty;
            _tedavi.Text = m.Tedavi ?? string.Empty;

            ZiyaretKartlariniDoldur();
            KalemleriGoster();

            // Yapay zeka paneli: yeni taslak yoksa daha önce onaylanıp kaydedilmiş metin gösterilir.
            if (_taslak is null)
            {
                _tibbiMetin = m.YzTibbiKayit ?? string.Empty;
                _sahipMetin = m.YzSahipMesaji ?? string.Empty;
                _yzDurumu.Text = m.YzTibbiKayit is null ? "Hekim notunu yazın, sonra düzenletin." : "Onaylanmış kayıt (kayıtlı)";
                _duzenle.Text = m.YzTibbiKayit is null ? "✦  Düzenle" : "↻  Yeniden yaz";
                _onayla.Enabled = false;
            }
            TaslakSekmesiniGoster();
            UyarilariGoster();
        }
        finally
        {
            _dolduruluyor = false;
            _degisti = false;
        }
    }

    /// <summary>"Önceki ziyaretler": benzer şikayetli olanlar önce, sonra en yeniler; en fazla 3 kart.</summary>
    private void ZiyaretKartlariniDoldur()
    {
        var m = _muayene!;
        var benzerler = KlinikUyarilar.BenzerZiyaretler(MuayeneKopyasi(), _gecmis).Select(b => b.Ziyaret.Id).ToHashSet();
        var secilen = _gecmis.Where(z => benzerler.Contains(z.Id))
            .Concat(_gecmis.Where(z => !benzerler.Contains(z.Id)))
            .Take(3).ToList();

        _ziyaretKartlari.SuspendLayout();
        foreach (Control eski in _ziyaretKartlari.Controls)
            eski.Dispose();
        _ziyaretKartlari.Controls.Clear();
        for (int i = 0; i < 3; i++)
        {
            Control kart = i < secilen.Count
                ? new OncekiZiyaretKarti(secilen[i], benzerler.Contains(secilen[i].Id))
                : new Panel { BackColor = Color.White };
            if (i == 0 && secilen.Count == 0)
            {
                var ilk = Etiket($"{m.Hayvan.Ad} için önceki ziyaret kaydı yok (ilk ziyaret).", 9.5f, FontStyle.Regular, Tema.GriMetin);
                ilk.Dock = DockStyle.Top;
                kart.Controls.Add(ilk);
            }
            kart.Dock = DockStyle.Fill;
            kart.Margin = new Padding(0, 0, i < 2 ? 10 : 0, 0);
            _ziyaretKartlari.Controls.Add(kart, i, 0);
        }
        _ziyaretKartlari.ResumeLayout();
        _gecmisBaglantisi.Text = _gecmis.Count == 0 ? string.Empty : $"Tüm geçmiş ({_gecmis.Count})  →";
    }

    private void KalemleriGoster()
    {
        var m = _muayene!;
        _kalemTablosu.DataSource = m.Kalemler
            .Select(k => new KalemSatiri(k.Id, k.Hizmet?.Ad ?? "?", string.IsNullOrWhiteSpace(k.Doz) ? "—" : k.Doz!, k.Adet,
                                         Para(k.Fiyat)))
            .ToList();
        _toplam.Text = Para(m.ToplamTutar());

        // Fatura kesildiyse düğme "Faturaya git" olur: ödeme ve PDF için Faturalar ekranına tek tıkla geçilir.
        bool faturaVar = m.Fatura is not null;
        _faturaKes.Text = faturaVar ? "Faturaya git  →" : "Fatura kes";
        foreach (var kontrol in new Control[] { _hizmetSecimi, _doz, _adet, _kalemEkle, _kalemSil })
            kontrol.Enabled = !faturaVar;
    }

    /// <summary>Ekrandaki (henüz kaydedilmemiş olabilecek) metinlerle muayenenin bir kopyası: uyarılar anında güncellensin.</summary>
    private Muayene MuayeneKopyasi()
    {
        var m = _muayene!;
        return new Muayene
        {
            Id = m.Id, Hayvan = m.Hayvan, Tarih = m.Tarih, Kalemler = m.Kalemler,
            Sikayet = _sikayet.Text, HekimNotu = _hekimNotu.Text, Tedavi = _tedavi.Text,
        };
    }

    // ================= Kaydetme =================

    /// <param name="okunamayanlar">Verilirse sayı olmayan değerler hata fırlatmaz, bu listeye eklenir (kutu boş sayılır).</param>
    private MuayeneFormu FormuOku(List<GecersizVeriException>? okunamayanlar = null)
    {
        return new()
        {
            VeterinerId = _hekim.EditValue is int hekimId ? hekimId : 0,
            Sikayet = _sikayet.Text,
            HekimNotu = _hekimNotu.Text,
            Tani = _tani.Text,
            Tedavi = _tedavi.Text,
            Kilo = Oku(_kilo, "Kilo"),
            Ates = Oku(_ates, "Ateş"),
            Nabiz = (int?)Oku(_nabiz, "Nabız"),
            Solunum = (int?)Oku(_solunum, "Solunum"),
        };

        decimal? Oku(VitalKutusu kutu, string alan)
        {
            try
            {
                return kutu.Deger(alan);
            }
            catch (GecersizVeriException hata) when (okunamayanlar is not null)
            {
                okunamayanlar.Add(hata);
                return null;
            }
        }
    }

    /// <summary>Süren bir kayıt da sayılır: sonucu (geçersiz değer var mı) henüz belli değildir.</summary>
    public override bool KaydedilmemisVar => _muayeneId is not null && (_degisti || _kayitKilidi.CurrentCount == 0);

    /// <summary>
    /// Ekrandan çıkmadan önce yazılanları hemen kaydeder. Geçersiz bir değer (ör. ateş 52) varsa yalnızca o kaydedilmez
    /// ve kullanıcıya sorulur: düzeltmek için kalabilir ya da değeri bırakıp çıkabilir.
    /// </summary>
    public override async Task<bool> AyrilabilirMiAsync(bool yazilarKaybolur)
    {
        if (!KaydedilmemisVar)
            return true;
        if (_ayrilmaSoruluyor)
            return false; // Soru zaten ekranda
        _ayrilmaSoruluyor = true;
        try
        {
            if (await KaydetAsync(sessiz: true))
                return true;

            if (_gecersizler.Count == 0) // Veritabanına yazılamadı: ekran açık kaldıkça yazılar durur, kapanırsa kaybolur
                return !yazilarKaybolur || Onayla(FindForm(),
                    "Muayenede yazdıklarınız kaydedilemedi. Devam ederseniz silinir.\n\nYine de devam edilsin mi?");

            if (Onayla(FindForm(), string.Join("\n", _gecersizler.Select(h => h.Message)) +
                    "\n\nBu değer kaydedilmedi; diğer yazdıklarınız kaydedildi.\n\nDeğeri düzeltmeden çıkılsın mı?"))
            {
                _degisti = false; // Geçersiz değer bırakılır; ekran yeniden açılınca kayıtlı hali okunur
                return true;
            }
            (_gecersizler[0].AlanAdi switch
            {
                "Kilo" => _kilo,
                "Ateş" => _ates,
                "Nabız" => _nabiz,
                "Solunum" => _solunum,
                _ => null,
            })?.Odaklan();
            return false;
        }
        finally
        {
            _ayrilmaSoruluyor = false;
        }
    }

    /// <summary>
    /// Formu kaydeder. <paramref name="sessiz"/>: otomatik kayıtta hata penceresi açılmaz, nedeni üst şeritte yazılır;
    /// geçersiz bir değer varsa yalnızca o atlanır, diğerleri kaydedilir.
    /// Her şey kaydedildiyse true döner (butonlar kayıt başarılıysa devam eder).
    /// </summary>
    private async Task<bool> KaydetAsync(bool sessiz)
    {
        if (_muayeneId is not { } id || _dolduruluyor)
            return true;
        _kayitZamanlayici.Stop();
        await _kayitKilidi.WaitAsync();
        try
        {
            var okunamayanlar = new List<GecersizVeriException>();
            var form = FormuOku(sessiz ? okunamayanlar : null);
            KayitDurumu("Kaydediliyor…", Tema.GriMetin);
            _degisti = false; // Kayıt sürerken yazılan olursa yeniden true olur
            if (sessiz)
            {
                var atlanacaklar = okunamayanlar.Select(h => h.AlanAdi!).ToList();
                var reddedilenler = await Task.Run(() => _muayeneler.GecerliOlanlariKaydet(id, form, atlanacaklar));
                _gecersizler = [.. okunamayanlar, .. reddedilenler];
                if (_gecersizler.Count > 0)
                {
                    _degisti = true;
                    KayitDurumu("⚠  " + _gecersizler[0].Message, Tema.Mercan);
                    return false;
                }
            }
            else
                await Task.Run(() => _muayeneler.FormuKaydet(id, form));
            KayitDurumu($"●  Kaydedildi {DateTime.Now:HH:mm}", Color.FromArgb(16, 135, 107));
            return true;
        }
        catch (Exception hata)
        {
            _degisti = true;
            _gecersizler.Clear();
            KayitDurumu("⚠  " + (hata is GecersizVeriException ? hata.Message : "Kaydedilemedi, tekrar denenecek."), Tema.Mercan);
            if (sessiz)
                HataGunlugu.Yaz(hata);
            else
                Program.HataGoster(hata);
            return false;
        }
        finally
        {
            _kayitKilidi.Release();
        }
    }

    private void KayitDurumu(string metin, Color renk)
    {
        _kayitDurumu.Text = metin;
        _kayitDurumu.Appearance.ForeColor = renk;
    }

    /// <summary>Bir alan değişti: 1,5 sn sonra kaydedilir; etiketler ve kural uyarıları hemen güncellenir.</summary>
    private void AlanDegisti()
    {
        if (_dolduruluyor || _muayene is null)
            return;
        _degisti = true;
        KayitDurumu("Kaydedilmedi…", Tema.GriMetin);
        _kayitZamanlayici.Stop();
        _kayitZamanlayici.Start();
        VitalDurumlariniGuncelle();
        UyarilariGoster();
    }

    private void VitalDurumlariniGuncelle()
    {
        if (_muayene is null)
            return;
        var tur = _muayene.Hayvan.Tur;
        _ates.DurumuYaz(VitalKurallari.Degerlendir(tur, VitalTuru.Ates, Sessiz(() => _ates.Deger("Ateş"))));
        _nabiz.DurumuYaz(VitalKurallari.Degerlendir(tur, VitalTuru.Nabiz, Sessiz(() => _nabiz.Deger("Nabız"))));
        _solunum.DurumuYaz(VitalKurallari.Degerlendir(tur, VitalTuru.Solunum, Sessiz(() => _solunum.Deger("Solunum"))));
        var oncekiKilo = _gecmis.FirstOrDefault(g => g.Kilo is not null)?.Kilo;
        var kiloDurumu = VitalKurallari.KiloDegisimi(Sessiz(() => _kilo.Deger("Kilo")), oncekiKilo);
        _kilo.DurumuYaz(kiloDurumu is null ? null : $"{kiloDurumu} (önceki {oncekiKilo?.ToString("0.##", Turkce)})");
    }

    /// <summary>Yazılırken (ör. "38,") geçersiz değer hata vermesin; etiket yalnızca boş kalır.</summary>
    private static decimal? Sessiz(Func<decimal?> oku)
    {
        try { return oku(); }
        catch (GecersizVeriException) { return null; }
    }

    // ================= İşlem / ilaç =================

    private async Task KalemEkleAsync()
    {
        if (_muayeneId is not { } id)
            return;
        if (_hizmetSecimi.EditValue is not int hizmetId)
        {
            MessageBox.Show("Lütfen listeden bir işlem veya ilaç seçin.", "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            int adet = (int)_adet.Value;
            string? doz = string.IsNullOrWhiteSpace(_doz.Text) ? null : _doz.Text.Trim();
            await Task.Run(() => _muayeneler.KalemEkle(id, hizmetId, adet, doz));
            _hizmetSecimi.EditValue = null;
            _doz.Text = string.Empty;
            _adet.Value = 1;
            await KalemleriYenileAsync();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private async Task KalemSilAsync()
    {
        if (_kalemGorunumu.GetFocusedRow() is not KalemSatiri satir)
            return;
        if (!Onayla(FindForm(), $"\"{satir.Ad}\" muayeneden çıkarılsın mı?"))
            return;
        try
        {
            await Task.Run(() => _muayeneler.KalemSil(satir.Id));
            await KalemleriYenileAsync();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    /// <summary>Yalnızca kalemleri, toplamı, faturayı ve uyarıları yeniler (yazılmakta olan metinlere dokunmaz).</summary>
    private async Task KalemleriYenileAsync()
    {
        if (_muayeneId is not { } id || _muayene is null)
            return;
        var guncel = await Task.Run(() => _muayeneler.DetayGetir(id));
        if (_muayeneId != id || _muayene is null)
            return; // Bu arada listeye dönüldü
        _muayene.Kalemler = guncel.Kalemler;
        _muayene.Fatura = guncel.Fatura;
        KalemleriGoster();
        UyarilariGoster();
    }

    // ================= Fatura ve tamamlama =================

    /// <summary>Fatura yoksa keser; kesilmişse Faturalar ekranında o faturayı açar.</summary>
    private async Task FaturaKesVeyaGitAsync()
    {
        if (_muayene?.Fatura is { } fatura)
        {
            if (FindForm() is AnaPencere pencere)
                await pencere.FaturayiAcAsync(fatura.Id);
            return;
        }
        await FaturaKesAsync();
    }

    private async Task FaturaKesAsync()
    {
        if (_muayeneId is not { } id || _muayene is null || !await KaydetAsync(sessiz: false))
            return;
        if (!Onayla(FindForm(), $"{_toplam.Text} tutarında fatura kesilsin mi?\n\nFatura kesildikten sonra işlem ve ilaçlar değiştirilemez."))
            return;
        try
        {
            var fatura = await Task.Run(() => _faturalar.FaturaKes(id));
            await KalemleriYenileAsync();
            var cevap = MessageBox.Show(FindForm(),
                $"Fatura kesildi: {fatura.FaturaNo}, {fatura.Toplam.ToString("N2", Turkce)} ₺ ({fatura.Durum.GorunenAd()}).\n\n" +
                "Ödeme almak ve PDF oluşturmak için faturaya gidilsin mi?",
                "VetNova - Fatura", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (cevap == DialogResult.Yes && FindForm() is AnaPencere pencere)
                await pencere.FaturayiAcAsync(fatura.Id);
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private async Task TamamlaAsync()
    {
        if (_muayeneId is not { } id || _muayene is null || !await KaydetAsync(sessiz: false))
            return;
        if (string.IsNullOrWhiteSpace(_tani.Text))
        {
            MessageBox.Show("Muayeneyi tamamlamak için tanı girilmelidir.", "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _tani.Focus();
            return;
        }
        if (_taslak is not null && !_taslakOnaylandi
            && !Onayla(FindForm(), "Yapay zeka taslağı onaylanmadı; onaylanmayan taslak kayda eklenmez.\n\nMuayene yine de tamamlansın mı?"))
            return;
        if (_gecisSuruyor || _muayene is null)
            return;
        var ad = _muayene.Hayvan.Ad;
        bool randevulu = _muayene.RandevuId is not null;
        _gecisSuruyor = true; // Tamamlanırken geri düğmesi araya girmesin
        try
        {
            await Task.Run(() => _muayeneler.Tamamla(id));
            MuayeneyiKapat();
            MessageBox.Show($"{ad} için muayene tamamlandı." + (randevulu ? " Randevu durumu \"Tamamlandı\" oldu." : string.Empty),
                "VetNova - Muayene", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await BekleyenleriGosterAsync(); // Sıradaki hasta hemen seçilebilsin
            _bekleyenTablosu.Focus();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _gecisSuruyor = false;
        }
    }

    // ================= Yapay zeka =================

    /// <summary>
    /// Yalnızca ölçüm/deneme modunda (bkz. OlcumSenaryosu): hekim notunu yazar, "Yapay zeka ile düzenle"ye basar,
    /// sonra durum yazısını ve taslak metnini döndürür.
    /// </summary>
    internal async Task<(string Durum, string Taslak, string Not)> YapayZekaDenemesiAsync(string hekimNotu)
    {
        _hekimNotu.Text = hekimNotu;
        await YapayZekaIleDuzenleAsync();
        return (_yzDurumu.Text, _taslakMetni.Text, _hekimNotu.Text);
    }

    private async Task YapayZekaIleDuzenleAsync()
    {
        if (_muayeneId is not { } id || _muayene is null)
            return;
        if (string.IsNullOrWhiteSpace(_hekimNotu.Text) && string.IsNullOrWhiteSpace(_sikayet.Text))
        {
            MessageBox.Show("Yapay zekanın düzenleyebilmesi için önce hekim notunu yazın.", "VetNova - Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _hekimNotu.Focus();
            return;
        }
        if (!await KaydetAsync(sessiz: false)) // Yapay zeka veritabanındaki son hali okur
            return;

        _yzIptal?.Cancel();
        var iptal = _yzIptal = new CancellationTokenSource();
        _duzenle.Enabled = false;
        _onayla.Enabled = false;
        var sure = Stopwatch.StartNew();
        try
        {
            _asistan ??= await Task.Run(() => new YapayZekaAsistani()); // Ayar dosyası okunur; ekran beklemesin
            var asistan = _asistan;
            _yzDurumu.Text = $"Yapay zeka düzenliyor… (en fazla {asistan.EnFazlaBekleme.TotalSeconds:0} sn)";
            var taslak = await Task.Run(() => asistan.MuayeneTaslagiHazirlaAsync(id, iptal.Token), iptal.Token);
            if (iptal.IsCancellationRequested || _muayeneId != id)
                return;
            _taslak = taslak;
            _taslakOnaylandi = false;
            _tibbiMetin = taslak.TibbiKayit;
            _sahipMetin = taslak.SahipMesaji;
            _yzDurumu.Text = $"Onay bekliyor · {sure.Elapsed.TotalSeconds:0} sn{Arayuz.KaynakYazisi(taslak.Kaynak)}";
            _onayla.Enabled = true;
            TaslakSekmesiniGoster();
            UyarilariGoster();
        }
        catch (OperationCanceledException)
        {
            // Başka muayeneye geçildi.
        }
        catch (Exception hata)
        {
            HataGunlugu.Yaz(hata);
            if (_muayeneId != id)
                return;
            var neden = hata is IslemHatasiException or GecersizVeriException
                ? hata.Message
                : "Yapay zeka şu an kullanılamıyor. Kaydı kendiniz yazabilir ya da biraz sonra tekrar deneyebilirsiniz.";
            _yzDurumu.Text = "Taslak hazırlanamadı";
            _taslakMetni.Text = "⚠  " + neden;
        }
        finally
        {
            if (_yzIptal == iptal)
            {
                _duzenle.Enabled = true;
                _duzenle.Text = "↻  Yeniden yaz";
            }
        }
    }

    /// <summary>"Onayla ve kayda ekle": hekimin (gerekirse düzelttiği) metinler kaydedilir. Onaysız hiçbir şey kaydedilmez.</summary>
    private async Task OnaylaAsync()
    {
        if (_muayeneId is not { } id || _taslak is null)
            return;
        TaslakMetniniSakla();
        try
        {
            string tibbi = _tibbiMetin, sahip = _sahipMetin;
            await Task.Run(() => _muayeneler.YapayZekaCiktisiniKaydet(id, tibbi, sahip, hekimOnayladi: true));
            _taslakOnaylandi = true;
            _onayla.Enabled = false;
            _yzDurumu.Text = $"Hekim onayladı · kayda eklendi {DateTime.Now:HH:mm}";
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private void TaslakMetniniSakla()
    {
        if (_taslakMetni.Text.StartsWith("⚠"))
            return;
        if (_sahipGorunuyor)
            _sahipMetin = _taslakMetni.Text;
        else
            _tibbiMetin = _taslakMetni.Text;
    }

    private void TaslakSekmesiniGoster()
    {
        // Yapay zeka satır sonunu "\n" yazar; metin kutusu Windows'taki gibi "\r\n" ister, yoksa satırlar birleşir.
        _taslakMetni.Text = SatirSonlariniDuzelt(_sahipGorunuyor ? _sahipMetin : _tibbiMetin);
        _taslakMetni.Properties.NullValuePrompt = !_sahipGorunuyor
            ? "Hekim notunu yazıp \"Düzenle\"ye basın. Yapay zeka Anamnez, Bulgular, Ön tanı, Tedavi ve Plan başlıklı kaydı burada hazırlar; onaylamadan önce düzeltebilirsiniz."
            : "Sahibe gidecek sade mesaj burada görünür. Sahibin adı ve telefonu yapay zekaya gönderilmez; selamlama ve imza bilgisayarda eklenir.";
    }

    /// <summary>
    /// Uyarılar: önce kodun kesin bulduğu alerji çakışması ve tekrarlayan şikayet (mercan); ilaç verildiyse ve çakışma yoksa
    /// yeşil "çakışan alerji yok"; en sonda yapay zekanın önerileri (sarı, hekim doğrulamalı).
    /// </summary>
    private void UyarilariGoster()
    {
        if (_muayene is null)
            return;
        var kopya = MuayeneKopyasi();
        var kurallar = KlinikUyarilar.Hepsi(kopya, _gecmis);
        var liste = kurallar.Select(u => (u.Mesaj, UyariSeviyesi.Tehlike)).ToList();

        var ilaclar = kopya.Kalemler.Where(k => k.Hizmet is Ilac).Select(k => k.Hizmet.Ad).ToList();
        if (ilaclar.Count > 0 && kurallar.All(u => u.Tur != UyariTuru.AlerjiCakismasi))
        {
            var ad = string.Join(", ", ilaclar.Select(KisaAd).Distinct());
            liste.Add((string.IsNullOrWhiteSpace(kopya.Hayvan.Alerjiler)
                ? $"Kayıtlı alerji yok; {ad} için sorun görünmüyor."
                : $"{ad} ile çakışan alerji yok.", UyariSeviyesi.Basari));
        }
        if (_taslak is not null)
            liste.AddRange(_taslak.Uyarilar.Where(u => !u.KuralKaynakli).Select(u => ("Yapay zeka önerisi: " + u.Mesaj, UyariSeviyesi.Oneri)));

        _uyarilar.SuspendLayout();
        foreach (Control eski in _uyarilar.Controls)
            eski.Dispose();
        _uyarilar.Controls.Clear();
        if (liste.Count == 0)
        {
            var yok = Etiket("Kural uyarısı yok. (Alerji–ilaç çakışması ve tekrarlayan şikayet burada görünür.)", 8.5f, FontStyle.Regular, Tema.SolukBeyaz);
            yok.BackColor = Tema.Lacivert;
            yok.Width = Math.Max(100, _uyarilar.ClientSize.Width - 4);
            _uyarilar.Controls.Add(yok);
        }
        foreach (var (metin, seviye) in liste)
            _uyarilar.Controls.Add(new UyariKutusu(metin, seviye));
        UyarilariYerlestir();
        _uyarilar.ResumeLayout();
    }

    private static string SatirSonlariniDuzelt(string metin)
        => metin.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);

    /// <summary>"Karprofen 50 mg tablet" → "Karprofen" (uyarı metni kısa kalsın).</summary>
    private static string KisaAd(string ad) => ad.Split(' ', '-')[0];

    private void UyarilariYerlestir()
    {
        // Önce toplam yükseklik: taşıyorsa dikey kaydırma çubuğuna yer bırakılır (yatay çubuk hiç çıkmaz).
        int toplam = 0, tamGenislik = Math.Max(120, _uyarilar.Width);
        foreach (Control kontrol in _uyarilar.Controls)
            toplam += (kontrol is UyariKutusu k ? k.YukseklikHesapla(tamGenislik) : kontrol.Height) + 6;
        int y = 0, w = toplam > _uyarilar.Height ? tamGenislik - SystemInformation.VerticalScrollBarWidth - 4 : tamGenislik;
        foreach (Control kontrol in _uyarilar.Controls)
        {
            kontrol.Location = new Point(0, y - _uyarilar.VerticalScroll.Value);
            kontrol.Width = w;
            if (kontrol is UyariKutusu kutu)
                kutu.Height = kutu.YukseklikHesapla(w);
            y += kontrol.Height + 6;
        }
    }

    // ================= Arayüz kurulumu =================

    private Control UstSeritOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0, 0, 0, 8) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _geri.Height = 38;
        _geri.Margin = new Padding(0, 6, 16, 0);
        _geri.ToolTip = "Bekleyen hastalar listesine dön (yazılanlar kaydedilir)";
        _geri.Click += async (_, _) => await ListeyeDonAsync();

        // Yol bilgisi: "Muayene › Mia", altında randevu durumu
        var adSatiri = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Tema.Zemin, Margin = new Padding(0) };
        _yol.Margin = new Padding(0, 9, 8, 0);
        _baslik.Margin = new Padding(0);
        adSatiri.Controls.Add(_yol);
        adSatiri.Controls.Add(_baslik);
        var yol = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Tema.Zemin, Margin = new Padding(0, 0, 16, 0) };
        _durumRozeti.Margin = new Padding(0);
        yol.Controls.Add(adSatiri);
        yol.Controls.Add(_durumRozeti);

        var hasta = new YuvarlakPanel(Color.White, 10) { Dock = DockStyle.Fill, Padding = new Padding(14, 14, 8, 6), Margin = new Padding(0, 2, 12, 2) };
        _hastaBilgisi.Dock = DockStyle.Left;
        _hastaBilgisi.BackColor = Color.White;
        _alerji.Dock = DockStyle.Left;
        _alerji.BackColor = Color.White;
        hasta.Controls.Add(_alerji);
        hasta.Controls.Add(_hastaBilgisi);
        _gecmisBaglantisi.Cursor = Cursors.Hand;

        _kayitDurumu.Margin = new Padding(0, 18, 0, 0);

        satir.Controls.Add(_geri, 0, 0);
        satir.Controls.Add(yol, 1, 0);
        satir.Controls.Add(hasta, 3, 0);
        satir.Controls.Add(_kayitDurumu, 5, 0);
        return satir;
    }

    private Control FormKartiOlustur()
    {
        var kart = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0), Padding = new Padding(16, 14, 16, 10) };

        // Alt çubuk: toplam ve düğmeler her zaman görünür (form kaydırılsa da).
        var alt = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 58, ColumnCount = 3, RowCount = 1, BackColor = Color.White, Padding = new Padding(0, 8, 0, 0) };
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var toplamKutusu = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0) };
        var toplamBasligi = Etiket("Toplam", 9f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
        toplamBasligi.Dock = DockStyle.Top;
        _toplam.Dock = DockStyle.Top;
        toplamKutusu.Controls.Add(_toplam);
        toplamKutusu.Controls.Add(toplamBasligi);
        _faturaKes.Height = _tamamla.Height = 40;
        _faturaKes.Margin = new Padding(0, 4, 10, 0);
        _tamamla.Margin = new Padding(0, 4, 0, 0);
        _tamamla.Width = 180;
        _tamamla.Appearance.BackColor = Tema.KoyuMetin; // Tasarımdaki gibi koyu düğme
        _faturaKes.Click += async (_, _) => await FaturaKesVeyaGitAsync();
        _tamamla.Click += async (_, _) => await TamamlaAsync();
        alt.Controls.Add(toplamKutusu, 0, 0);
        alt.Controls.Add(_faturaKes, 1, 0);
        alt.Controls.Add(_tamamla, 2, 0);

        // Form: küçük ekranlarda kart içinde aşağı kaydırılır, hiçbir şey kesilmez.
        var kaydirma = new XtraScrollableControl { Dock = DockStyle.Fill, AutoScroll = true };
        kaydirma.Appearance.BackColor = Color.White;
        kaydirma.Appearance.Options.UseBackColor = true;
        var form = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, BackColor = Color.White, Margin = new Padding(0) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Ekle(Control c, int yukseklik, int altBosluk = 10)
        {
            c.Dock = DockStyle.Fill;
            c.Margin = new Padding(0, 0, 4, altBosluk);
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, yukseklik + altBosluk));
            form.Controls.Add(c, 0, form.RowStyles.Count - 1);
        }

        Ekle(VitalSatiriOlustur(), 96, 12);
        Ekle(IkiliSatir(("Şikayet", _sikayet, 60), ("Hekim", _hekim, 40)), 58);
        Ekle(HekimNotuOlustur(), 118);
        Ekle(IkiliSatir(("Tanı", _tani, 50), ("Tedavi", _tedavi, 50)), 58, 12);
        Ekle(ZiyaretBasligiOlustur(), 22, 6);
        Ekle(_ziyaretKartlari, 148, 14);
        Ekle(KalemSatiriOlustur(), 34, 6);
        Ekle(KalemTablosuOlustur(), 150, 4);

        kaydirma.Controls.Add(form);
        kart.Controls.Add(kaydirma);
        kart.Controls.Add(alt);

        _hekim.Properties.DisplayMember = nameof(Secenek.Ad);
        _hekim.Properties.ValueMember = nameof(Secenek.Id);
        _hekim.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), "Hekim"));
        _hekim.Properties.ShowHeader = false;
        _hekim.Properties.ShowFooter = false;
        _hekim.Properties.NullText = "Hekim seçin";
        _sikayet.Properties.NullValuePrompt = "örn. 2 gündür kusma";

        foreach (var kutu in new[] { _kilo, _ates, _nabiz, _solunum })
            kutu.Degisti += (_, _) => AlanDegisti();
        foreach (var alan in new BaseEdit[] { _sikayet, _hekim, _hekimNotu, _tani, _tedavi })
            alan.EditValueChanged += (_, _) => AlanDegisti();
        return kart;
    }

    private Control VitalSatiriOlustur()
    {
        var satir = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, BackColor = Color.White };
        for (int i = 0; i < 4; i++)
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        foreach (var (kutu, i) in new[] { _kilo, _ates, _nabiz, _solunum }.Select((k, i) => (k, i)))
        {
            kutu.Dock = DockStyle.Fill;
            kutu.Margin = new Padding(0, 0, i < 3 ? 10 : 0, 0);
            satir.Controls.Add(kutu, i, 0);
        }
        return satir;
    }

    private static Control IkiliSatir((string Baslik, BaseEdit Alan, int Yuzde) sol, (string Baslik, BaseEdit Alan, int Yuzde) sag)
    {
        var satir = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, sol.Yuzde));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, sag.Yuzde));
        foreach (var ((baslik, alan, _), i) in new[] { sol, sag }.Select((x, i) => (x, i)))
        {
            var hucre = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, i == 0 ? 12 : 0, 0) };
            var etiket = Etiket(baslik, 9.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
            etiket.Dock = DockStyle.Top;
            etiket.Padding = new Padding(0, 0, 0, 4);
            alan.Dock = DockStyle.Top;
            alan.Properties.Appearance.Font = new Font("Segoe UI", 10.5f);
            alan.Properties.AutoHeight = false;
            alan.Height = 32;
            hucre.Controls.Add(alan);
            hucre.Controls.Add(etiket);
            satir.Controls.Add(hucre, i, 0);
        }
        return satir;
    }

    private Control HekimNotuOlustur()
    {
        var kutu = new Panel { BackColor = Color.White };
        var baslik = Etiket("Hekim notu   ", 9.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        var ipucu = Etiket("Kısa yaz, yapay zeka toparlasın", 8.5f, FontStyle.Regular, Tema.GriMetin, tekSatir: true);
        var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 22, BackColor = Color.White, WrapContents = false };
        ipucu.Padding = new Padding(0, 1, 0, 0);
        ust.Controls.Add(baslik);
        ust.Controls.Add(ipucu);
        _hekimNotu.Dock = DockStyle.Fill;
        _hekimNotu.Properties.Appearance.Font = new Font("Segoe UI", 10.5f);
        _hekimNotu.Properties.NullValuePrompt = "örn. 2 gündür kusma, iştah az, karın palpasyonu hassas, ateş yok…";
        _hekimNotu.Properties.ScrollBars = ScrollBars.Vertical;
        kutu.Controls.Add(_hekimNotu);
        kutu.Controls.Add(ust);
        return kutu;
    }

    private Control ZiyaretBasligiOlustur()
    {
        var satir = new Panel { BackColor = Color.White };
        var baslik = Etiket("Önceki ziyaretler", 9.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Dock = DockStyle.Left;
        _gecmisBaglantisi.Dock = DockStyle.Right;
        _gecmisBaglantisi.ToolTip = "Hasta kartında tüm geçmişi aç";
        _gecmisBaglantisi.Click += async (_, _) =>
        {
            if (_muayene is not null && FindForm() is AnaPencere pencere)
                await pencere.HastaKartiniAcAsync(_muayene.HayvanId);
        };
        satir.Controls.Add(baslik);
        satir.Controls.Add(_gecmisBaglantisi);
        return satir;
    }

    private Control KalemSatiriOlustur()
    {
        var satir = new TableLayoutPanel { ColumnCount = 6, RowCount = 1, BackColor = Color.White };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));

        var baslik = Etiket("İşlem / ilaç", 9.5f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
        baslik.Margin = new Padding(0, 8, 12, 0);

        // Uzunluklar veritabanındaki alanlarla aynı: fazlası yazılamaz, otomatik kayıt reddedilip yazı kaybolmaz.
        _sikayet.Properties.MaxLength = _tani.Properties.MaxLength = 500;
        _tedavi.Properties.MaxLength = 1000;
        _doz.Properties.MaxLength = 100;

        _hizmetSecimi.Properties.NullText = string.Empty;
        _hizmetSecimi.Properties.NullValuePrompt = "İşlem veya ilaç ara / seç";
        _hizmetSecimi.Properties.DisplayMember = nameof(Secenek.Ad);
        _hizmetSecimi.Properties.ValueMember = nameof(Secenek.Id);
        _hizmetSecimi.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), "Ad", 220));
        _hizmetSecimi.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Tur), "Tür", 60));
        _hizmetSecimi.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Fiyat), "Birim fiyat", 80));
        _hizmetSecimi.Properties.SearchMode = SearchMode.AutoSearch; // AutoFilter eşleşme yokken alakasız bir ilacı seçebiliyordu
        _hizmetSecimi.Properties.TextEditStyle = TextEditStyles.Standard;
        _hizmetSecimi.Properties.PopupWidth = 380;
        _doz.Properties.NullValuePrompt = "Doz (örn. 2x1, 5 gün)";
        _adet.Properties.MinValue = 1;
        _adet.Properties.MaxValue = 99;
        _adet.Properties.IsFloatValue = false;
        _adet.Value = 1;
        _adet.ToolTip = "Adet (ilaçta fiyat adetle çarpılır)";
        _kalemEkle.Height = _kalemSil.Height = 30;
        _kalemEkle.Click += async (_, _) => await KalemEkleAsync();
        _kalemSil.Click += async (_, _) => await KalemSilAsync();
        _kalemSil.ToolTip = "Seçili satırı çıkar";

        foreach (var (kontrol, i) in new Control[] { baslik, _hizmetSecimi, _doz, _adet, _kalemEkle, _kalemSil }.Select((k, i) => (k, i)))
        {
            if (i > 0)
            {
                kontrol.Dock = DockStyle.Fill;
                kontrol.Margin = new Padding(0, 2, i < 5 ? 6 : 0, 0);
            }
            if (kontrol is BaseEdit edit)
                edit.Properties.Appearance.Font = new Font("Segoe UI", 10f);
            satir.Controls.Add(kontrol, i, 0);
        }
        return satir;
    }

    private Control KalemTablosuOlustur()
    {
        _kalemTablosu.MainView = _kalemGorunumu;
        _kalemTablosu.ViewCollection.Add(_kalemGorunumu);
        TabloyuBicimle(_kalemGorunumu);
        _kalemGorunumu.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        _kalemGorunumu.RowHeight = 34;
        _kalemGorunumu.CustomDrawEmptyForeground += (_, e) =>
            TextRenderer.DrawText(e.Cache.Graphics, "Henüz işlem veya ilaç eklenmedi.", BosTabloYazisi, e.Bounds, Tema.GriMetin,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        _kalemGorunumu.Columns.AddRange(new[]
        {
            Sutun(nameof(KalemSatiri.Ad), "İşlem / İlaç", 240),
            Sutun(nameof(KalemSatiri.Doz), "Doz", 120),
            Sutun(nameof(KalemSatiri.Adet), "Adet", 50, sag: true),
            Sutun(nameof(KalemSatiri.Ucret), "Ücret", 80, sag: true),
        });
        _kalemTablosu.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
                await KalemSilAsync();
        };
        return _kalemTablosu;
    }

    private static GridColumn Sutun(string alan, string baslik, int genislik, bool sag = false)
    {
        var sutun = new GridColumn { FieldName = alan, Caption = baslik, Visible = true, Width = genislik, MinWidth = 40 };
        if (sag)
        {
            sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
            sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        }
        return sutun;
    }

    private Control YapayZekaPaneliOlustur()
    {
        var kutu = new YuvarlakPanel(Tema.Lacivert) { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(16, 14, 16, 10) };
        var izgara = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Tema.Lacivert, Margin = new Padding(0) };
        izgara.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));   // Başlık
        izgara.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));   // Sekmeler
        izgara.RowStyles.Add(new RowStyle(SizeType.Percent, 58));    // Taslak metni
        izgara.RowStyles.Add(new RowStyle(SizeType.Percent, 42));    // Uyarılar
        izgara.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));   // Onay düğmesi
        izgara.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));   // Dipnot

        // Başlık: rozet + ad + durum, sağda Düzenle / Yeniden yaz
        var baslik = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Lacivert, Margin = new Padding(0) };
        var rozet = new Label { Text = "✦", ForeColor = Color.White, BackColor = Tema.Mor, Width = 34, Height = 34, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 12f), Location = new Point(0, 4) };
        var ad = Etiket("Yapay Zeka Asistanı", 12f, FontStyle.Bold, Color.White, tekSatir: true);
        ad.Location = new Point(44, 2);
        ad.BackColor = Tema.Lacivert;
        _yzDurumu.Location = new Point(45, 26);
        _yzDurumu.BackColor = Tema.Lacivert;
        _duzenle.Dock = DockStyle.Right;
        _duzenle.Appearance.BackColor = Color.FromArgb(60, 54, 104);
        _duzenle.Appearance.ForeColor = Color.White;
        _duzenle.Appearance.Font = new Font("Segoe UI Semibold", 9.5f);
        _duzenle.Appearance.Options.UseBackColor = _duzenle.Appearance.Options.UseForeColor = _duzenle.Appearance.Options.UseFont = true;
        _duzenle.ToolTip = "Hekim notunu düzenli tıbbi kayda ve sahibe mesaja çevir (geçmiş ziyaretler de okunur)";
        _duzenle.Click += async (_, _) => await YapayZekaIleDuzenleAsync();
        var duzenleKutusu = new Panel { Dock = DockStyle.Right, Width = 124, BackColor = Tema.Lacivert, Padding = new Padding(0, 6, 0, 8) };
        duzenleKutusu.Controls.Add(_duzenle);
        baslik.Controls.Add(duzenleKutusu);
        baslik.Controls.Add(rozet);
        baslik.Controls.Add(ad);
        baslik.Controls.Add(_yzDurumu);

        // Sekmeler: Tıbbi kayıt / Sahibe mesaj
        var sekmeler = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Tema.Lacivert, Margin = new Padding(0, 2, 0, 8) };
        sekmeler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        sekmeler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        foreach (var (sekme, i) in new[] { _tibbiSekme, _sahipSekme }.Select((s, i) => (s, i)))
        {
            sekme.Dock = DockStyle.Fill;
            sekme.Margin = new Padding(0);
            sekme.Appearance.Font = new Font("Segoe UI Semibold", 10f);
            sekme.Appearance.BackColor = PanelIci;
            sekme.Appearance.ForeColor = Tema.SolukBeyaz;
            sekme.AppearancePressed.BackColor = Tema.Mor;
            sekme.AppearancePressed.ForeColor = Color.White;
            sekme.Appearance.Options.UseBackColor = sekme.Appearance.Options.UseForeColor = sekme.Appearance.Options.UseFont = true;
            sekme.AppearancePressed.Options.UseBackColor = sekme.AppearancePressed.Options.UseForeColor = true;
            bool sahipSekmesi = i == 1;
            sekme.CheckedChanged += (_, _) =>
            {
                if (!sekme.Checked || _sahipGorunuyor == sahipSekmesi)
                    return;
                TaslakMetniniSakla(); // Bırakılan sekmedeki düzeltmeler kaybolmasın
                _sahipGorunuyor = sahipSekmesi;
                TaslakSekmesiniGoster();
            };
            sekmeler.Controls.Add(sekme, i, 0);
        }

        _taslakMetni.Dock = DockStyle.Fill;
        _taslakMetni.Margin = new Padding(0, 0, 0, 10);
        _taslakMetni.BorderStyle = BorderStyles.NoBorder;
        _taslakMetni.Properties.Appearance.BackColor = PanelIci;
        _taslakMetni.Properties.Appearance.ForeColor = Color.FromArgb(232, 230, 250);
        _taslakMetni.Properties.Appearance.Font = new Font("Segoe UI", 10f);
        _taslakMetni.Properties.Appearance.Options.UseBackColor = _taslakMetni.Properties.Appearance.Options.UseForeColor = true;
        _taslakMetni.Properties.AppearanceFocused.BackColor = PanelIci;
        _taslakMetni.Properties.AppearanceFocused.Options.UseBackColor = true;
        _taslakMetni.Properties.NullValuePromptShowForEmptyValue = true;
        _taslakMetni.Properties.ScrollBars = ScrollBars.Vertical;
        _taslakMetni.Padding = new Padding(8);

        _uyarilar.Margin = new Padding(0);
        _uyarilar.Appearance.BackColor = Tema.Lacivert;
        _uyarilar.Appearance.Options.UseBackColor = true;
        _uyarilar.Resize += (_, _) => UyarilariYerlestir();

        _onayla.Dock = DockStyle.Fill;
        _onayla.Margin = new Padding(0, 6, 0, 0);
        _onayla.Enabled = false;
        _onayla.Click += async (_, _) => await OnaylaAsync();

        var dipnot = Etiket("Hekim onayı olmadan hiçbir şey kaydedilmez", 8.5f, FontStyle.Regular, Tema.SolukBeyaz, tekSatir: true);
        dipnot.Anchor = AnchorStyles.Top;
        dipnot.BackColor = Tema.Lacivert;

        izgara.Controls.Add(baslik, 0, 0);
        izgara.Controls.Add(sekmeler, 0, 1);
        izgara.Controls.Add(_taslakMetni, 0, 2);
        izgara.Controls.Add(_uyarilar, 0, 3);
        izgara.Controls.Add(_onayla, 0, 4);
        izgara.Controls.Add(dipnot, 0, 5);
        kutu.Controls.Add(izgara);
        return kutu;
    }

    /// <summary>Projeksiyon boyutlarında (1280x720, 1366x768) sağ panel biraz daralır; sol form kendi içinde kaydırılır.</summary>
    private void Olcekle()
    {
        if (Width <= 0)
            return;
        BekleyenleriOlcekle();
        bool dar = Width < 1150;
        _kok.ColumnStyles[0].Width = dar ? 60 : 63;
        _kok.ColumnStyles[1].Width = dar ? 40 : 37;
        _baslik.Appearance.Font = new Font("Segoe UI", dar ? 15f : 18f, FontStyle.Bold);
        _hastaBilgisi.Appearance.Font = new Font("Segoe UI", dar ? 9.5f : 10.5f);
    }

    /// <summary>Açılır listelerdeki seçenek (hekim, işlem/ilaç).</summary>
    private sealed record Secenek(int Id, string Ad, string Tur = "", string Fiyat = "");

    /// <summary>İşlem / ilaç tablosundaki satır (yalnızca ekranda gösterilecek bilgiler).</summary>
    private sealed record KalemSatiri(int Id, string Ad, string Doz, int Adet, string Ucret);
}
