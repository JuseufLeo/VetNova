using System.Globalization;
using DevExpress.Utils.Menu;
using DevExpress.XtraEditors;
using DevExpress.XtraScheduler;
using DevExpress.XtraScheduler.Drawing;
using VetNova.Business;
using VetNova.Entities;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Randevu takvimi ("B" tasarımı, docs/tasarim/4-randevu-takvimi.webp): solda ay takvimi, hekim filtresi,
/// randevu türleri ve kural tabanlı öneri; sağda DevExpress SchedulerControl ile haftalık (Pzt–Cmt) takvim.
/// </summary>
/// <remarks>
/// Scheduler veritabanına doğrudan bağlanmaz (arayüz veritabanını bilmez): randevular RandevuServisi'nden okunur ve
/// takvime koddan eklenir. Her takvim kutusunun (Appointment) hangi randevuya ait olduğu bir Dictionary'de tutulur.
/// Ekleme, düzenleme, taşıma, durum değiştirme ve silme yine servis üzerinden yapılır; kurallar orada kontrol edilir.
/// </remarks>
public class TakvimEkrani : EkranTemeli
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    private readonly RandevuServisi _servis = new();
    private readonly SchedulerDataStorage _depo = new();
    private readonly SchedulerControl _takvim = new();
    private readonly DateNavigator _ayTakvimi = new();
    private readonly Dictionary<Appointment, Randevu> _kutular = new();
    private List<Randevu> _aralikRandevulari = new();

    // Üst şerit
    private readonly LabelControl _aralikBasligi = Etiket(string.Empty, 18f, FontStyle.Bold, Tema.KoyuMetin, tekSatir: true);
    private readonly SimpleButton _onceki = IkincilDugme("‹", 40);
    private readonly SimpleButton _bugun = IkincilDugme("Bugün", 80);
    private readonly SimpleButton _sonraki = IkincilDugme("›", 40);
    private readonly Dictionary<SchedulerViewType, CheckButton> _gorunumDugmeleri = new();
    private readonly SimpleButton _yeniRandevu = AnaDugme("+  Yeni randevu");

    // Sol panel
    private readonly TableLayoutPanel _solSutun = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Tema.Zemin, Margin = new Padding(0) };
    private readonly YuvarlakPanel _ayKarti = new(Color.White);
    private readonly FlowLayoutPanel _hekimListesi = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
    private readonly Dictionary<int, CheckEdit> _hekimKutulari = new();
    private readonly TurAciklamasi _turAciklamasi = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _oneriMetni = Etiket("Öneri hazırlanıyor…", 10f, FontStyle.Regular, Color.White);
    private readonly FlowLayoutPanel _bosSaatler = new() { FlowDirection = FlowDirection.LeftToRight, WrapContents = true };

    private readonly TableLayoutPanel _kok = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Tema.Zemin };
    private bool _yukleniyor;
    private bool _tekrarYukle;

    public TakvimEkrani()
    {
        Padding = new Padding(0);
        TakvimiAyarla();

        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        _kok.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        _kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var ust = UstSeritOlustur();
        _kok.Controls.Add(ust, 0, 0);
        _kok.SetColumnSpan(ust, 2);
        _kok.Controls.Add(SolPaneliOlustur(), 0, 1);
        _kok.Controls.Add(TakvimKartiOlustur(), 1, 1);
        Controls.Add(_kok);

        Resize += (_, _) => Olcekle();
        Olcekle();
    }

    public override string Baslik => "Randevu takvimi";

    /// <summary>Ekrana her girişte görünen aralığın randevuları, hekimler ve öneri yeniden okunur.</summary>
    public override async Task YenileAsync()
    {
        await HekimleriYukleAsync();
        await VeriyiYukleAsync();
    }

    /// <summary>
    /// Yeni randevu formunu açar (ana ekrandaki "+ Yeni randevu" ve hasta kartındaki "Randevu ver").
    /// <paramref name="hayvanId"/> verilirse hasta formda seçili gelir; kaydedilince takvim o randevunun haftasına gider.
    /// </summary>
    public async Task YeniRandevuAsync(int? hayvanId = null, DateTime? baslangic = null)
    {
        using var form = new RandevuFormu(baslangic: baslangic, hayvanId: hayvanId, veterinerId: TekSeciliHekim());
        if (form.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        var randevu = await Task.Run(() => _servis.Getir(form.KaydedilenId));
        TariheGit(randevu.Tarih);
        await VeriyiYukleAsync();
    }

    // ---------------- Takvim (DevExpress SchedulerControl) ----------------

    private void TakvimiAyarla()
    {
        // Performans: takvim her ayar değişikliğinde kendini baştan hesaplıyordu (satır başına ~0,2 sn, toplam ~2 sn).
        // Ayarlar BeginInit/BeginUpdate ile toplanır, hesap EndUpdate/EndInit'te bir kez yapılır.
        ((System.ComponentModel.ISupportInitialize)_takvim).BeginInit();
        ((System.ComponentModel.ISupportInitialize)_ayTakvimi).BeginInit();
        _takvim.BeginUpdate();
        try
        {
            TakvimAyarlariniUygula();
        }
        finally
        {
            _takvim.EndUpdate();
            ((System.ComponentModel.ISupportInitialize)_ayTakvimi).EndInit();
            ((System.ComponentModel.ISupportInitialize)_takvim).EndInit();
        }
    }

    private void TakvimAyarlariniUygula()
    {
        _takvim.DataStorage = _depo;
        _takvim.Dock = DockStyle.Fill;
        _takvim.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        _takvim.OptionsView.FirstDayOfWeek = FirstDayOfWeek.Monday;
        _takvim.Appearance.Selection.BackColor = AcikMor; // Seçili boş hücre randevu kutusuyla karışmasın
        _takvim.Appearance.Selection.Options.UseBackColor = true;
        _takvim.DateNavigationBar.Visible = false; // Tarih aralığı ve ‹ › düğmeleri zaten ekranın üst şeridinde

        // Klinik Pazartesi–Cumartesi açık: "çalışma haftası" görünümü 6 gün gösterir.
        _takvim.WorkDays.Clear();
        _takvim.WorkDays.Add(WeekDays.Monday | WeekDays.Tuesday | WeekDays.Wednesday | WeekDays.Thursday | WeekDays.Friday | WeekDays.Saturday);

        var mesai = new TimeOfDayInterval(TimeSpan.FromHours(TakvimOneriKurali.MesaiBasi), TimeSpan.FromHours(TakvimOneriKurali.MesaiSonu));
        foreach (var gorunum in new DayView[] { _takvim.DayView, _takvim.WorkWeekView })
        {
            gorunum.VisibleTime = mesai;
            gorunum.WorkTime = mesai;
            gorunum.TimeScale = TimeSpan.FromMinutes(60);
            gorunum.ShowAllDayArea = false;
            gorunum.NavigationButtonVisibility = NavigationButtonVisibility.Never;
            gorunum.TopRowTime = mesai.Start;
            gorunum.AppointmentDisplayOptions.StatusDisplayType = AppointmentStatusDisplayType.Never;
            gorunum.Appearance.HeaderCaption.Font = new Font("Segoe UI Semibold", 9.5f);
        }
        _takvim.MonthView.AppointmentDisplayOptions.StatusDisplayType = AppointmentStatusDisplayType.Never;
        _takvim.ActiveViewType = SchedulerViewType.WorkWeek;
        _takvim.Start = RandevuServisi.HaftaBasi(DateTime.Today); // Takvim her zaman bugünün haftasıyla açılır

        // Hazır pencereler kapalı: ekleme/düzenleme bizim formumuzla, silme sağ tık menüsünden (onaylı) yapılır.
        var izin = _takvim.OptionsCustomization;
        izin.AllowAppointmentCreate = UsedAppointmentType.All;
        izin.AllowAppointmentEdit = UsedAppointmentType.All;
        izin.AllowAppointmentDrag = UsedAppointmentType.All;
        izin.AllowAppointmentDragBetweenResources = UsedAppointmentType.None;
        izin.AllowAppointmentResize = UsedAppointmentType.None;
        izin.AllowAppointmentCopy = UsedAppointmentType.None;
        izin.AllowAppointmentDelete = UsedAppointmentType.None;
        izin.AllowInplaceEditor = UsedAppointmentType.None;
        izin.AllowAppointmentMultiSelect = false;
        izin.AllowDisplayAppointmentFlyout = false;

        _takvim.EditAppointmentFormShowing += (_, e) =>
        {
            e.Handled = true; // DevExpress'in İngilizce formu yerine RandevuFormu açılır
            var kutu = e.Appointment;
            BeginInvoke(async () => await KutuyuAcAsync(kutu));
        };
        _takvim.PopupMenuShowing += SagTikMenusu;
        _takvim.AppointmentDrop += RandevuBirakildi;
        _takvim.CustomDrawAppointmentBackground += (_, e) => e.Handled = e.ObjectInfo is AppointmentViewInfo;
        _takvim.CustomDrawAppointment += RandevuyuCiz;
        _takvim.CustomDrawDayHeader += GunBasliginiCiz;
        _takvim.VisibleIntervalChanged += async (_, _) => await VeriyiYukleAsync();
        _takvim.ActiveViewChanged += (_, _) => GorunumDugmeleriniGuncelle();

        _ayTakvimi.SchedulerControl = _takvim;
        _ayTakvimi.Dock = DockStyle.Fill;
        _ayTakvimi.FirstDayOfWeek = DayOfWeek.Monday;
        // Hazır 2 harfli kısaltmalarda Pazartesi "PZ", Pazar "PA" görünüyor ve hafta Pazar'dan başlıyormuş gibi
        // okunuyor. Büyük takvimdeki gibi "Pzt, Sal, Çar..." yazılır.
        _ayTakvimi.CustomWeekDayAbbreviation += (_, e) => e.Value = GunKisaltmasi(e.Day) ?? e.Value;
        _ayTakvimi.ShowWeekNumbers = false;
        _ayTakvimi.ShowTodayButton = false;
        _ayTakvimi.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
    }

    private static readonly string[] Kisaltmalar = ["Paz", "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt"];

    /// <summary>Gün adını (İngilizce ya da Türkçe gelebilir) üç harfli Türkçe kısaltmaya çevirir.</summary>
    private static string? GunKisaltmasi(string? gun)
    {
        if (string.IsNullOrWhiteSpace(gun))
            return null;
        if (Enum.TryParse<DayOfWeek>(gun, ignoreCase: true, out var ingilizce))
            return Kisaltmalar[(int)ingilizce];
        var adlar = Turkce.DateTimeFormat.DayNames;
        int i = Array.FindIndex(adlar, a => string.Equals(a, gun, StringComparison.CurrentCultureIgnoreCase));
        return i >= 0 ? Kisaltmalar[i] : null;
    }

    private async Task VeriyiYukleAsync()
    {
        // Görünüm türü ve tarih art arda değişince ikinci istek kaybolmasın: yükleme sürerken gelen istek
        // işaretlenir ve yükleme bitince son görünen aralık için bir kez daha okunur.
        if (_yukleniyor)
        {
            _tekrarYukle = true;
            return;
        }
        _yukleniyor = true;
        try
        {
            do
            {
                _tekrarYukle = false;
                await AraligiOkuAsync();
            }
            while (_tekrarYukle);
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        finally
        {
            _yukleniyor = false;
        }
    }

    private async Task AraligiOkuAsync()
    {
        var araliklar = _takvim.ActiveView.GetVisibleIntervals();
        DateTime bas = araliklar.Start, son = araliklar.End;
        var haftaBasi = RandevuServisi.HaftaBasi(_takvim.ActiveViewType == SchedulerViewType.Month ? DateTime.Today : _takvim.Start);
        var (randevular, oneri) = await Task.Run(() => (_servis.Aralik(bas, son), _servis.TakvimOnerisi(haftaBasi)));
        _aralikRandevulari = randevular;
        _oneriMetni.Text = oneri.Metin;
        BosSaatleriGoster(oneri.BosSaatler);
        KutulariOlustur();
        BasligiGuncelle();
    }

    /// <summary>Seçili hekimlerin randevularını takvime ekler ve tür sayılarını günceller.</summary>
    private void KutulariOlustur()
    {
        var gorunenler = _aralikRandevulari.Where(r => HekimSecili(r.VeterinerId)).ToList();

        _takvim.BeginUpdate();
        try
        {
            _depo.Appointments.Clear();
            _kutular.Clear();
            foreach (var randevu in gorunenler)
            {
                var kutu = _depo.CreateAppointment(AppointmentType.Normal);
                kutu.Start = randevu.Tarih;
                kutu.End = randevu.BitisZamani;
                kutu.Subject = randevu.Hayvan.Ad;
                kutu.Description = randevu.Neden ?? string.Empty;
                _depo.Appointments.Add(kutu);
                _kutular[kutu] = randevu;
            }
        }
        finally
        {
            _takvim.EndUpdate();
        }

        _turAciklamasi.SayilariGuncelle(gorunenler.Where(r => r.Durum != RandevuDurumu.Iptal)
            .GroupBy(r => r.Tur).ToDictionary(g => g.Key, g => g.Count()));
    }

    private bool HekimSecili(int veterinerId)
        => !_hekimKutulari.TryGetValue(veterinerId, out var kutu) || kutu.Checked;

    /// <summary>Yalnızca bir hekim seçiliyse yeni randevuda o hekim seçili gelir.</summary>
    private int? TekSeciliHekim()
    {
        var secili = _hekimKutulari.Where(h => h.Value.Checked).Select(h => h.Key).ToList();
        return secili.Count == 1 ? secili[0] : null;
    }

    // ---------------- Randevu açma, taşıma, sağ tık menüsü ----------------

    /// <summary>Çift tıklama: boş hücrede o saatte yeni randevu, randevuda düzenleme.</summary>
    private async Task KutuyuAcAsync(Appointment kutu)
    {
        if (!_kutular.TryGetValue(kutu, out var randevu))
        {
            await YeniRandevuAsync(baslangic: SaatHucresi(kutu.Start));
            return;
        }
        await DuzenleAsync(randevu);
    }

    private async Task DuzenleAsync(Randevu randevu)
    {
        if (randevu.Durum is RandevuDurumu.Tamamlandi or RandevuDurumu.Iptal or RandevuDurumu.Muayenede)
        {
            XtraMessageBox.Show(FindForm(),
                $"{randevu.Hayvan.Ad} · {randevu.Tarih:dd.MM.yyyy HH:mm}\n{randevu.Neden}\n\n" +
                $"Bu randevu \"{randevu.Durum.GorunenAd()}\" durumunda olduğu için değiştirilemez.",
                "VetNova - Randevu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new RandevuFormu(randevu);
        if (form.ShowDialog(FindForm()) == DialogResult.OK)
            await VeriyiYukleAsync();
    }

    /// <summary>Ay görünümünde tıklanan gün saatsiz gelir; o durumda formda varsayılan saat önerilir.</summary>
    private static DateTime? SaatHucresi(DateTime baslangic)
        => baslangic.TimeOfDay == TimeSpan.Zero ? null : baslangic;

    /// <summary>Sürükle-bırak: randevu yeni saate taşınır; kural bozulursa (çakışma, geçmiş saat) eski yerinde kalır.</summary>
    private void RandevuBirakildi(object? sender, AppointmentDragEventArgs e)
    {
        if (!_kutular.TryGetValue(e.SourceAppointment, out var randevu))
        {
            e.Allow = false;
            return;
        }

        Exception? sorun = null;
        try
        {
            var yeni = e.EditedAppointment.Start;
            if (_takvim.ActiveViewType == SchedulerViewType.Month) // Ay görünümünde yalnızca gün değişir, saat aynı kalır
                yeni = yeni.Date + randevu.Tarih.TimeOfDay;
            _servis.Tasi(randevu.Id, yeni, randevu.SureDakika);
        }
        catch (Exception hata)
        {
            e.Allow = false;
            sorun = hata;
        }

        // Mesaj ve yenileme sürükleme bittikten sonra yapılır (sürükleme sırasında pencere açmak takvimi kilitler).
        BeginInvoke(async () =>
        {
            if (sorun is not null)
                Program.HataGoster(sorun);
            await VeriyiYukleAsync();
        });
    }

    private void SagTikMenusu(object? sender, PopupMenuShowingEventArgs e)
    {
        e.Menu.Items.Clear();

        var secili = _takvim.SelectedAppointments.Count == 1 && _kutular.TryGetValue(_takvim.SelectedAppointments[0], out var r) ? r : null;
        if (e.Menu.Id != SchedulerMenuItemId.AppointmentMenu || secili is null)
        {
            var hucre = _takvim.SelectedInterval.Start;
            e.Menu.Items.Add(new DXMenuItem("Yeni randevu…", async (_, _) => await YeniRandevuAsync(baslangic: SaatHucresi(hucre))));
            e.Menu.Items.Add(new DXMenuItem("Bugüne git", async (_, _) => { TariheGit(DateTime.Today); await VeriyiYukleAsync(); }));
            return;
        }

        bool degisebilir = secili.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Geldi;
        // Bugünkü açık randevunun muayenesi buradan da başlatılır (randevu "Muayenede" olur).
        if (secili.Tarih.Date == DateTime.Today && secili.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Geldi or RandevuDurumu.Muayenede)
        {
            var metin = secili.Durum == RandevuDurumu.Muayenede ? "Muayeneye devam et" : "Muayeneyi başlat";
            e.Menu.Items.Add(new DXMenuItem(metin, async (_, _) =>
            {
                if (FindForm() is AnaPencere pencere)
                    await pencere.MuayeneAcAsync(randevuId: secili.Id);
            }));
        }
        e.Menu.Items.Add(new DXMenuItem(degisebilir ? "Düzenle…" : "Ayrıntılar…", async (_, _) => await DuzenleAsync(secili)) { BeginGroup = e.Menu.Items.Count > 0 });

        // Yalnızca kurallara uygun durum geçişleri listelenir (RandevuDurumKurallari).
        bool ilk = true;
        foreach (var durum in RandevuDurumKurallari.SonrakiDurumlar(secili.Durum)
                     .Where(d => d is not (RandevuDurumu.Muayenede or RandevuDurumu.Tamamlandi)))
        {
            var oge = new DXMenuItem(DurumMenuMetni(durum), async (_, _) => await DurumDegistirAsync(secili, durum)) { BeginGroup = ilk };
            e.Menu.Items.Add(oge);
            ilk = false;
        }

        e.Menu.Items.Add(new DXMenuItem("Sil", async (_, _) => await SilAsync(secili)) { BeginGroup = true });
    }

    private static string DurumMenuMetni(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Geldi => "Geldi olarak işaretle",
        RandevuDurumu.Bekliyor => "Bekliyor'a geri al",
        RandevuDurumu.Iptal => "Randevuyu iptal et",
        _ => durum.GorunenAd(),
    };

    private async Task DurumDegistirAsync(Randevu randevu, RandevuDurumu durum)
    {
        if (durum == RandevuDurumu.Iptal
            && !Onayla(FindForm(), $"{randevu.Hayvan.Ad} için {randevu.Tarih:dd.MM.yyyy HH:mm} randevusu iptal edilsin mi?"))
            return;
        try
        {
            await Task.Run(() => _servis.DurumDegistir(randevu.Id, durum));
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        await VeriyiYukleAsync();
    }

    private async Task SilAsync(Randevu randevu)
    {
        if (!Onayla(FindForm(),
                $"{randevu.Hayvan.Ad} için {randevu.Tarih:dd.MM.yyyy HH:mm} randevusu kalıcı olarak silinsin mi?\n\n" +
                "Bu işlem geri alınamaz. Randevuyu kayıtta tutmak için \"Randevuyu iptal et\" seçeneğini kullanın."))
            return;
        try
        {
            await Task.Run(() => _servis.Sil(randevu.Id));
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
        await VeriyiYukleAsync();
    }

    // ---------------- Çizim ----------------

    /// <summary>Randevu türünün rengi (tasarımdaki gibi): Muayene mor, Aşı sarı, Operasyon mercan.</summary>
    internal static (Color Zemin, Color Yazi) TurRengi(RandevuTuru tur) => tur switch
    {
        RandevuTuru.Asi => (Tema.Sari, Tema.KoyuMetin),
        RandevuTuru.Operasyon => (Tema.Mercan, Color.White),
        _ => (Tema.Mor, Color.White),
    };

    /// <summary>
    /// Randevu kutusu: zemin rengi türden gelir; durum kutunun üstünde görünür
    /// (İptal: gri ve üstü çizili, Tamamlandı: soluk ve ✓, Geldi/Muayenede: sağ üstte küçük etiket).
    /// </summary>
    private void RandevuyuCiz(object? sender, CustomDrawObjectEventArgs e)
    {
        if (e.ObjectInfo is not AppointmentViewInfo bilgi || !_kutular.TryGetValue(bilgi.Appointment, out var r))
            return;
        e.Handled = true;

        var g = e.Cache.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var kutu = Rectangle.Inflate(bilgi.Bounds, -2, -1);
        if (kutu.Width < 4 || kutu.Height < 4)
            return;

        var (zemin, yazi) = TurRengi(r.Tur);
        if (r.Durum == RandevuDurumu.Iptal)
            (zemin, yazi) = (Color.FromArgb(232, 232, 238), Tema.GriMetin);
        else if (r.Durum == RandevuDurumu.Tamamlandi)
            (zemin, yazi) = (Karistir(zemin, Color.White, 0.55f), Tema.KoyuMetin);

        Cizim.YuvarlakDoldur(g, kutu, 6, zemin);
        if (bilgi.Selected)
        {
            using var kalem = new Pen(Tema.Lacivert, 2);
            using var yol = Cizim.YuvarlakDikdortgen(Rectangle.Inflate(kutu, -1, -1), 6);
            g.DrawPath(kalem, yol);
        }

        var stil = r.Durum == RandevuDurumu.Iptal ? FontStyle.Bold | FontStyle.Strikeout : FontStyle.Bold;
        using var adYazi = new Font("Segoe UI", 9.5f, stil);
        using var ayrintiYazi = new Font("Segoe UI", 8.5f, r.Durum == RandevuDurumu.Iptal ? FontStyle.Strikeout : FontStyle.Regular);
        string ad = r.Hayvan.Ad + (r.Durum == RandevuDurumu.Tamamlandi ? "  ✓" : string.Empty);
        string ayrinti = $"{r.Tarih:HH:mm} · {(string.IsNullOrWhiteSpace(r.Neden) ? r.Tur.GorunenAd() : r.Neden)}";
        var bayrak = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

        var ic = Rectangle.Inflate(kutu, -7, -4);
        int satir = adYazi.Height;
        string? etiket = r.Durum switch
        {
            RandevuDurumu.Geldi => "GELDİ",
            RandevuDurumu.Muayenede => "MUAYENEDE",
            RandevuDurumu.Iptal => "İPTAL",
            _ => null,
        };

        // Ay görünümü ya da çok kısa kutu: tek satır "09:00 Duman".
        if (_takvim.ActiveViewType == SchedulerViewType.Month || ic.Height < satir * 2)
        {
            TextRenderer.DrawText(g, $"{r.Tarih:HH:mm} {ad}", adYazi, ic, yazi, bayrak | TextFormatFlags.VerticalCenter);
            return;
        }

        int etiketGenisligi = 0;
        if (etiket is not null && ic.Width > 110)
        {
            using var etiketYazi = new Font("Segoe UI", 7f, FontStyle.Bold);
            var boyut = TextRenderer.MeasureText(g, etiket, etiketYazi, Size.Empty, TextFormatFlags.NoPadding);
            etiketGenisligi = boyut.Width + 10;
            var alan = new Rectangle(ic.Right - etiketGenisligi, ic.Y + 1, etiketGenisligi, boyut.Height + 4);
            Cizim.YuvarlakDoldur(g, alan, 4, Color.FromArgb(r.Durum == RandevuDurumu.Iptal ? 0 : 70, Color.White));
            TextRenderer.DrawText(g, etiket, etiketYazi, alan, yazi, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        TextRenderer.DrawText(g, ad, adYazi, new Rectangle(ic.X, ic.Y, ic.Width - etiketGenisligi - 4, satir), yazi, bayrak);
        var ayrintiAlani = new Rectangle(ic.X, ic.Y + satir + 2, ic.Width, ic.Height - satir - 2);
        TextRenderer.DrawText(g, ayrinti, ayrintiYazi, ayrintiAlani, Color.FromArgb(225, yazi),
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    /// <summary>Gün başlığı tasarımdaki gibi: "ÇAR" ve gün numarası; bugün açık mor zeminde, numara mor daire içinde.</summary>
    private void GunBasliginiCiz(object? sender, CustomDrawObjectEventArgs e)
    {
        if (_takvim.ActiveViewType == SchedulerViewType.Month || e.ObjectInfo is not SchedulerHeader baslik)
            return;
        e.Handled = true;

        var g = e.Cache.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var gun = baslik.Interval.Start.Date;
        bool bugun = gun == DateTime.Today;
        using (var zemin = new SolidBrush(bugun ? AcikMor : Color.White))
            g.FillRectangle(zemin, baslik.Bounds);
        using (var cizgi = new Pen(Cizgi))
            g.DrawLine(cizgi, baslik.Bounds.Left, baslik.Bounds.Bottom - 1, baslik.Bounds.Right, baslik.Bounds.Bottom - 1);

        using var gunYazi = new Font("Segoe UI Semibold", 9f);
        using var sayiYazi = new Font("Segoe UI", 12f, FontStyle.Bold);
        string gunAdi = Turkce.DateTimeFormat.GetAbbreviatedDayName(gun.DayOfWeek).ToUpper(Turkce);
        string sayi = gun.Day.ToString(Turkce);
        var gunBoyut = TextRenderer.MeasureText(g, gunAdi, gunYazi, Size.Empty, TextFormatFlags.NoPadding);
        var sayiBoyut = TextRenderer.MeasureText(g, sayi, sayiYazi, Size.Empty, TextFormatFlags.NoPadding);
        int daire = sayiBoyut.Height + 8;
        int toplam = gunBoyut.Width + 8 + Math.Max(daire, sayiBoyut.Width);
        int x = baslik.Bounds.X + (baslik.Bounds.Width - toplam) / 2;
        int orta = baslik.Bounds.Y + baslik.Bounds.Height / 2;

        TextRenderer.DrawText(g, gunAdi, gunYazi, new Point(x, orta - gunBoyut.Height / 2), bugun ? Tema.Mor : Tema.GriMetin, TextFormatFlags.NoPadding);
        x += gunBoyut.Width + 8;
        var sayiAlani = new Rectangle(x, orta - daire / 2, Math.Max(daire, sayiBoyut.Width + 8), daire);
        if (bugun)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var mor = new SolidBrush(Tema.Mor);
            g.FillEllipse(mor, sayiAlani);
        }
        TextRenderer.DrawText(g, sayi, sayiYazi, sayiAlani, bugun ? Color.White : Tema.KoyuMetin,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private static Color Karistir(Color a, Color b, float oran)
        => Color.FromArgb((int)(a.R + (b.R - a.R) * oran), (int)(a.G + (b.G - a.G) * oran), (int)(a.B + (b.B - a.B) * oran));

    // ---------------- Üst şerit ----------------

    private Control UstSeritOlustur()
    {
        var satir = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 8, RowCount = 1, BackColor = Tema.Zemin, Margin = new Padding(0) };
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < 3; i++)
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        satir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++)
            satir.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _aralikBasligi.Anchor = AnchorStyles.Left;
        _aralikBasligi.Margin = new Padding(0, 0, 18, 0);
        satir.Controls.Add(_aralikBasligi, 0, 0);

        foreach (var (dugme, sutun) in new[] { (_onceki, 1), (_bugun, 2), (_sonraki, 3) })
        {
            dugme.Anchor = AnchorStyles.Left;
            dugme.Margin = new Padding(0, 0, 8, 0);
            satir.Controls.Add(dugme, sutun, 0);
        }
        _onceki.ToolTip = "Önceki";
        _sonraki.ToolTip = "Sonraki";
        _onceki.Click += async (_, _) => { Kaydir(-1); await Task.CompletedTask; };
        _sonraki.Click += async (_, _) => { Kaydir(+1); await Task.CompletedTask; };
        _bugun.Click += (_, _) => TariheGit(DateTime.Today);

        // Gün / Hafta / Ay: birbirine yapışık üç düğme, seçili olan mor.
        var gorunumler = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Tema.Zemin, Margin = new Padding(0, 0, 12, 0), Anchor = AnchorStyles.Right };
        foreach (var (tur, ad) in new[] { (SchedulerViewType.Day, "Gün"), (SchedulerViewType.WorkWeek, "Hafta"), (SchedulerViewType.Month, "Ay") })
        {
            var dugme = new CheckButton { Text = ad, Width = 70, Height = 36, GroupIndex = 1, Margin = new Padding(0), Cursor = Cursors.Hand };
            dugme.Appearance.Font = new Font("Segoe UI Semibold", 10f);
            dugme.Click += (_, _) => GorunumSec(tur);
            _gorunumDugmeleri[tur] = dugme;
            gorunumler.Controls.Add(dugme);
        }
        satir.Controls.Add(gorunumler, 5, 0);

        _yeniRandevu.Anchor = AnchorStyles.Right;
        _yeniRandevu.Margin = new Padding(0);
        _yeniRandevu.Click += async (_, _) => await YeniRandevuAsync();
        satir.Controls.Add(_yeniRandevu, 6, 0);

        GorunumDugmeleriniGuncelle();
        return satir;
    }

    private void GorunumSec(SchedulerViewType tur)
    {
        var odak = _takvim.ActiveViewType == SchedulerViewType.Month ? DateTime.Today : _takvim.SelectedInterval.Start.Date;
        _takvim.ActiveViewType = tur;
        TariheGit(odak);
        GorunumDugmeleriniGuncelle();
    }

    private void GorunumDugmeleriniGuncelle()
    {
        foreach (var (tur, dugme) in _gorunumDugmeleri)
        {
            bool secili = tur == _takvim.ActiveViewType;
            dugme.Checked = secili;
            dugme.Appearance.BackColor = secili ? Tema.Mor : Color.White;
            dugme.Appearance.ForeColor = secili ? Color.White : Tema.KoyuMetin;
            dugme.Appearance.Options.UseBackColor = dugme.Appearance.Options.UseForeColor = true;
            dugme.AppearancePressed.BackColor = Tema.Mor;
            dugme.AppearancePressed.ForeColor = Color.White;
            dugme.AppearancePressed.Options.UseBackColor = dugme.AppearancePressed.Options.UseForeColor = true;
        }
    }

    /// <summary>‹ ve › düğmeleri: görünüme göre bir gün, bir hafta ya da bir ay ileri/geri.</summary>
    private void Kaydir(int yon)
    {
        var simdiki = _takvim.ActiveViewType == SchedulerViewType.Month ? AyinOrtasi() : _takvim.Start;
        TariheGit(_takvim.ActiveViewType switch
        {
            SchedulerViewType.Day => simdiki.AddDays(yon),
            SchedulerViewType.Month => simdiki.AddMonths(yon),
            _ => simdiki.AddDays(7 * yon),
        });
    }

    private void TariheGit(DateTime gun)
    {
        _takvim.Start = _takvim.ActiveViewType switch
        {
            SchedulerViewType.Day => gun.Date.DayOfWeek == DayOfWeek.Sunday ? gun.Date.AddDays(1) : gun.Date,
            SchedulerViewType.Month => new DateTime(gun.Year, gun.Month, 1),
            _ => RandevuServisi.HaftaBasi(gun),
        };
        BasligiGuncelle();
    }

    /// <summary>Ay görünümü önceki/sonraki ayın günlerini de gösterir; asıl ay, görünen aralığın ortasındaki aydır.</summary>
    private DateTime AyinOrtasi()
    {
        var aralik = _takvim.ActiveView.GetVisibleIntervals();
        return aralik.Start.AddDays((aralik.End - aralik.Start).TotalDays / 2);
    }

    /// <summary>"14 – 19 Aralık 2026", "17 Aralık 2026, Perşembe" ya da "Aralık 2026".</summary>
    private void BasligiGuncelle()
    {
        var bas = _takvim.Start.Date;
        _aralikBasligi.Text = _takvim.ActiveViewType switch
        {
            SchedulerViewType.Day => bas.ToString("d MMMM yyyy, dddd", Turkce),
            SchedulerViewType.Month => AyinOrtasi().ToString("MMMM yyyy", Turkce),
            _ => HaftaBasligi(bas, bas.AddDays(5)),
        };
    }

    private static string HaftaBasligi(DateTime bas, DateTime son)
    {
        if (bas.Month == son.Month)
            return $"{bas.Day} – {son.ToString("d MMMM yyyy", Turkce)}";
        if (bas.Year == son.Year)
            return $"{bas.ToString("d MMMM", Turkce)} – {son.ToString("d MMMM yyyy", Turkce)}";
        return $"{bas.ToString("d MMM yyyy", Turkce)} – {son.ToString("d MMM yyyy", Turkce)}";
    }

    // ---------------- Sol panel ----------------

    private Control SolPaneliOlustur()
    {
        _solSutun.Margin = new Padding(0, 0, 16, 0);
        _solSutun.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _solSutun.RowStyles.Add(new RowStyle(SizeType.Absolute, 214)); // Ay takvimi
        _solSutun.RowStyles.Add(new RowStyle(SizeType.Absolute, 112)); // Hekimler
        _solSutun.RowStyles.Add(new RowStyle(SizeType.Absolute, 128)); // Randevu türü
        _solSutun.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Öneri

        _ayKarti.Dock = DockStyle.Fill;
        _ayKarti.Margin = new Padding(0, 0, 0, 10);
        _ayKarti.Padding = new Padding(8, 8, 8, 8);
        _ayKarti.Controls.Add(_ayTakvimi);
        _solSutun.Controls.Add(_ayKarti, 0, 0);

        _hekimListesi.Padding = new Padding(0);
        _solSutun.Controls.Add(BeyazKart("Hekimler", _hekimListesi), 0, 1);
        _solSutun.Controls.Add(BeyazKart("Randevu türü", _turAciklamasi), 0, 2);
        _solSutun.Controls.Add(OneriKartiOlustur(), 0, 3);
        return _solSutun;
    }

    private static YuvarlakPanel BeyazKart(string baslik, Control icerik)
    {
        var kart = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(16, 12, 14, 8) };
        var etiket = Etiket(baslik, 10.5f, FontStyle.Bold, Tema.KoyuMetin);
        etiket.Dock = DockStyle.Top;
        etiket.BackColor = Color.White;
        etiket.Padding = new Padding(0, 0, 0, 6);
        icerik.BackColor = Color.White;
        kart.Controls.Add(icerik);
        kart.Controls.Add(etiket);
        return kart;
    }

    /// <summary>
    /// Koyu "Öneri" kartı: tek cümlelik kural tabanlı öneri ve altında "Önerilen boş saatler" (2-3 düğme).
    /// Bir saate tıklanınca o tarih ve saatle yeni randevu formu açılır.
    /// </summary>
    private Control OneriKartiOlustur()
    {
        var kart = new YuvarlakPanel(Tema.Lacivert) { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(14, 10, 12, 10) };
        var baslik = Etiket("✦  Öneri", 10.5f, FontStyle.Bold, Color.White);
        baslik.Dock = DockStyle.Top;
        baslik.BackColor = Tema.Lacivert;
        baslik.Padding = new Padding(0, 0, 0, 4);

        _oneriMetni.Dock = DockStyle.Top;
        _oneriMetni.BackColor = Tema.Lacivert;
        _oneriMetni.Appearance.Font = new Font("Segoe UI", 9.5f);
        _oneriMetni.Appearance.ForeColor = Color.FromArgb(225, 223, 245);
        _oneriMetni.Padding = new Padding(0, 0, 0, 8);

        var saatBasligi = Etiket("ÖNERİLEN BOŞ SAATLER", 8f, FontStyle.Bold, Tema.SolukBeyaz);
        saatBasligi.Dock = DockStyle.Top;
        saatBasligi.BackColor = Tema.Lacivert;
        saatBasligi.Padding = new Padding(0, 0, 0, 4);

        _bosSaatler.Dock = DockStyle.Fill;
        _bosSaatler.BackColor = Tema.Lacivert;
        _bosSaatler.Margin = new Padding(0);
        _bosSaatler.Padding = new Padding(0);

        // Dock sırası: en son eklenen en üstte durur.
        kart.Controls.Add(_bosSaatler);
        kart.Controls.Add(saatBasligi);
        kart.Controls.Add(_oneriMetni);
        kart.Controls.Add(baslik);
        return kart;
    }

    /// <summary>Boş saat düğmelerini yeniler ("Cum 14:00"). Boş saat yoksa kısa bir not gösterilir.</summary>
    private void BosSaatleriGoster(IReadOnlyList<DateTime> saatler)
    {
        _bosSaatler.SuspendLayout();
        foreach (Control eski in _bosSaatler.Controls)
            eski.Dispose();
        _bosSaatler.Controls.Clear();
        foreach (var saat in saatler)
        {
            var dugme = new SimpleButton
            {
                Text = saat.ToString("ddd HH:mm", Turkce),
                Width = 66, Height = 28, Margin = new Padding(0, 0, 6, 6), Cursor = Cursors.Hand,
                ToolTip = $"{saat.ToString("d MMMM dddd, HH:mm", Turkce)} için yeni randevu",
            };
            dugme.Appearance.BackColor = Color.FromArgb(52, 46, 99);
            dugme.Appearance.ForeColor = Color.White;
            dugme.Appearance.Font = new Font("Segoe UI Semibold", 9f);
            dugme.Appearance.Options.UseBackColor = true;
            dugme.Appearance.Options.UseForeColor = true;
            dugme.Appearance.Options.UseFont = true;
            dugme.Click += async (_, _) => await YeniRandevuAsync(baslangic: saat);
            _bosSaatler.Controls.Add(dugme);
        }
        if (saatler.Count == 0)
        {
            var yok = Etiket("Bu hafta boş saat kalmadı.", 9f, FontStyle.Regular, Tema.SolukBeyaz, tekSatir: true);
            yok.BackColor = Tema.Lacivert;
            _bosSaatler.Controls.Add(yok);
        }
        _bosSaatler.ResumeLayout();
    }

    /// <summary>
    /// Hekim listesi her gösterimde arka planda okunur; yeni eklenen hekim hemen görünür. Kutular yalnızca liste
    /// değiştiyse yeniden oluşturulur ve kullanıcının kaldırdığı işaretler korunur (yeni hekim işaretli gelir).
    /// </summary>
    private async Task HekimleriYukleAsync()
    {
        try
        {
            var hekimler = await Task.Run(() => new VeterinerServisi().Listele());
            if (IsDisposed || hekimler.Select(h => (h.Id, h.GosterimAdi())).SequenceEqual(_hekimKutulari.Select(k => (k.Key, k.Value.Text))))
                return;
            var kapalilar = _hekimKutulari.Where(k => !k.Value.Checked).Select(k => k.Key).ToHashSet();
            foreach (var eski in _hekimKutulari.Values)
                eski.Dispose(); // Listeden de kendiliğinden çıkar
            _hekimKutulari.Clear();
            _hekimListesi.Controls.Clear();
            foreach (var hekim in hekimler)
            {
                var kutu = new CheckEdit { Text = hekim.GosterimAdi(), Checked = !kapalilar.Contains(hekim.Id), Width = 220, Margin = new Padding(0, 0, 0, 2), BackColor = Color.White };
                kutu.Properties.Appearance.Font = new Font("Segoe UI", 10f);
                kutu.Properties.Appearance.ForeColor = Tema.KoyuMetin;
                kutu.CheckedChanged += (_, _) => KutulariOlustur(); // Veritabanına gitmeden süzer
                _hekimListesi.Controls.Add(kutu);
                _hekimKutulari[hekim.Id] = kutu;
            }
            Olcekle();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    // ---------------- Takvim kartı ve ölçekleme ----------------

    private Control TakvimKartiOlustur()
    {
        var kart = new YuvarlakPanel(Color.White) { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(10, 10, 10, 10) };
        kart.Controls.Add(_takvim);
        return kart;
    }

    /// <summary>
    /// Projeksiyon boyutlarında (1280x720, 1366x768) kenar boşlukları ve sol panel küçülür; yükseklik yetmezse
    /// ay takvimi gizlenir (gezinme üstteki ‹ Bugün › düğmeleriyle sürer). Takvim kendi içinde kaydırılır, hiçbir şey taşmaz.
    /// </summary>
    private void Olcekle()
    {
        if (Height <= 0)
            return;
        bool dar = Width < 1150;
        bool kisa = Height < 700;
        int kenar = kisa || dar ? 16 : 24;
        _kok.Padding = new Padding(kenar, kisa ? 8 : 14, kenar, kenar);
        _kok.RowStyles[0].Height = kisa ? 54 : 60;
        _kok.ColumnStyles[0].Width = dar ? 228 : 260;
        _aralikBasligi.Appearance.Font = new Font("Segoe UI", dar ? 15f : 18f, FontStyle.Bold);

        int hekimYuksekligi = 48 + Math.Max(1, _hekimKutulari.Count) * 26;
        _solSutun.RowStyles[1].Height = hekimYuksekligi;
        _solSutun.RowStyles[2].Height = 124;

        // Öneri kartına (metin + boş saat düğmeleri) en az 150 px kalmalı; kalmıyorsa ay takvimi gizlenir.
        int govde = Height - _kok.Padding.Vertical - (int)_kok.RowStyles[0].Height;
        bool ayTakvimiSigar = govde - 214 - hekimYuksekligi - 124 >= 150;
        _ayKarti.Visible = ayTakvimiSigar;
        _solSutun.RowStyles[0].Height = ayTakvimiSigar ? 214 : 0;

        foreach (var gorunum in new DayView[] { _takvim.DayView, _takvim.WorkWeekView })
            gorunum.Appearance.HeaderCaption.Font = new Font("Segoe UI Semibold", kisa ? 9f : 9.5f);
    }

    /// <summary>"Randevu türü" kartındaki renk açıklaması ve görünen aralıktaki sayılar (Muayene ■ 8).</summary>
    private sealed class TurAciklamasi : Control
    {
        private Dictionary<RandevuTuru, int> _sayilar = new();

        public TurAciklamasi()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        public void SayilariGuncelle(Dictionary<RandevuTuru, int> sayilar)
        {
            _sayilar = sayilar;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var yazi = new Font("Segoe UI", 10f);
            int y = 0, satir = 24;
            foreach (var tur in Enum.GetValues<RandevuTuru>())
            {
                var (renk, _) = TurRengi(tur);
                Cizim.YuvarlakDoldur(g, new Rectangle(0, y + 5, 13, 13), 3, renk);
                TextRenderer.DrawText(g, tur.GorunenAd(), yazi, new Point(22, y + 2), Tema.KoyuMetin, TextFormatFlags.NoPadding);
                var sayi = _sayilar.GetValueOrDefault(tur).ToString(CultureInfo.InvariantCulture);
                TextRenderer.DrawText(g, sayi, yazi, new Rectangle(0, y + 2, Width - 2, satir), Tema.GriMetin, TextFormatFlags.Right | TextFormatFlags.NoPadding);
                y += satir;
            }
        }
    }
}
