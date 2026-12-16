using DevExpress.Utils;
using DevExpress.XtraBars.FluentDesignSystem;
using DevExpress.XtraBars.Navigation;
using DevExpress.Utils.Svg;

namespace VetNova.UI;

/// <summary>
/// Uygulamanın tek ana penceresi ("B" tasarımı): solda simge modunda koyu menü, sağda seçilen ekran.
/// Ekranlar EkranYoneticisi ile değiştirilir; pencere ekranların içini bilmez, yalnızca EkranTemeli'ni tanır.
/// </summary>
public class AnaPencere : FluentDesignForm
{
    private readonly FluentDesignFormContainer _icerik;
    private readonly AccordionControl _menu;
    private readonly EkranYoneticisi _ekranlar;
    private readonly Dictionary<AccordionControlElement, EkranTuru> _menuEkranlari = new();

    public AnaPencere()
    {
        Text = "VetNova";
        IconOptions.SvgImage = Simgeler.Logo;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1440, 900);
        MinimumSize = new Size(1100, 700);

        _icerik = new FluentDesignFormContainer { Dock = DockStyle.Fill, BackColor = Tema.Zemin };
        _menu = MenuOlustur();

        // Başlık çubuğu: logo + "VetNova"; menünün aç/kapa düğmesi de buraya taşınır.
        var baslikCubugu = new FluentDesignFormControl { FluentDesignForm = this };

        // Önce Fill, sonra Left, en son başlık eklenir; böylece başlık en üstte, menü solda, içerik kalan alanda durur.
        Controls.Add(_icerik);
        Controls.Add(_menu);
        Controls.Add(baslikCubugu);
        FluentDesignFormControl = baslikCubugu;
        ControlContainer = _icerik;
        NavigationControl = _menu;

        _ekranlar = new EkranYoneticisi(_icerik, new Dictionary<EkranTuru, Func<EkranTemeli>>
        {
            [EkranTuru.AnaEkran] = () => new HazirlaniyorEkrani("Ana ekran", "Sıradaki hasta, bugünün akışı, günün özeti ve haftalık grafik burada olacak."),
            [EkranTuru.Hastalar] = () => new HazirlaniyorEkrani("Hastalar", "Hasta listesi ve hasta kartı burada olacak."),
            [EkranTuru.Takvim] = () => new HazirlaniyorEkrani("Randevu takvimi", "Haftalık randevu takvimi burada olacak."),
            [EkranTuru.Muayene] = () => new HazirlaniyorEkrani("Muayene", "Vital değerler, hekim notu ve yapay zeka asistanı burada olacak."),
            [EkranTuru.Asilar] = () => new HazirlaniyorEkrani("Aşılar ve hatırlatmalar", "Aşısı yaklaşan hayvanlar ve sahiplerine hatırlatma mesajları burada olacak."),
            [EkranTuru.Faturalar] = () => new HazirlaniyorEkrani("Faturalar", "Faturalar ve bekleyen ödemeler burada olacak."),
            [EkranTuru.Raporlar] = () => new HazirlaniyorEkrani("Raporlar", "Muayene ve fatura PDF raporları burada olacak."),
        });
        _ekranlar.EkranDegisti += ekran => Text = $"VetNova — {ekran.Baslik}";

        Load += async (_, _) => await GosterAsync(EkranTuru.AnaEkran);
    }

    /// <summary>Başka ekranlar da (ör. ana ekrandaki "Muayeneyi başlat") ekran değiştirmek için bunu çağırır.</summary>
    public async Task GosterAsync(EkranTuru tur)
    {
        try
        {
            await _ekranlar.GosterAsync(tur);
            _menu.SelectedElement = _menuEkranlari.First(m => m.Value == tur).Key;
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    private AccordionControl MenuOlustur()
    {
        var menu = new AccordionControl
        {
            Dock = DockStyle.Left,
            ViewType = AccordionControlViewType.HamburgerMenu,
            AllowItemSelection = true,
            ShowToolTips = true,
        };
        menu.OptionsMinimizing.AllowMinimizeMode = DefaultBoolean.True;
        menu.OptionsMinimizing.State = AccordionControlState.Minimized;
        menu.OptionsMinimizing.MinimizedWidth = 84; // Tasarımdaki geniş simge şeridi

        // Koyu lacivert menü; seçili öğe mor, üzerine gelinen öğe hafif açık.
        menu.Appearance.AccordionControl.BackColor = Tema.Lacivert;
        menu.Appearance.Item.Normal.ForeColor = Tema.SolukBeyaz;
        menu.Appearance.Item.Hovered.BackColor = ControlPaint.Light(Tema.Lacivert, 0.4f);
        menu.Appearance.Item.Hovered.ForeColor = Color.White;
        menu.Appearance.Item.Pressed.BackColor = Tema.Mor;
        menu.Appearance.Item.Pressed.ForeColor = Color.White;

        MenuOgesiEkle(menu, EkranTuru.AnaEkran, "Ana ekran", Simgeler.AnaEkran);
        MenuOgesiEkle(menu, EkranTuru.Hastalar, "Hastalar", Simgeler.Hastalar);
        MenuOgesiEkle(menu, EkranTuru.Takvim, "Randevu takvimi", Simgeler.Takvim);
        MenuOgesiEkle(menu, EkranTuru.Muayene, "Muayene", Simgeler.Muayene);
        MenuOgesiEkle(menu, EkranTuru.Asilar, "Aşılar ve hatırlatmalar", Simgeler.Asilar);
        MenuOgesiEkle(menu, EkranTuru.Faturalar, "Faturalar", Simgeler.Faturalar);
        MenuOgesiEkle(menu, EkranTuru.Raporlar, "Raporlar", Simgeler.Raporlar);

        // En altta hekimin baş harfleri (tasarımdaki sarı "DR" avatarı): menünün altına yapışan küçük bir panel.
        var avatar = new PictureBox
        {
            Image = Simgeler.Avatar("DR", 36),
            SizeMode = PictureBoxSizeMode.CenterImage,
            Dock = DockStyle.Bottom,
            Height = 64,
            BackColor = Tema.Lacivert,
        };
        new ToolTip().SetToolTip(avatar, "Dr. Ahmet Kaya");
        menu.Controls.Add(avatar);

        menu.ElementClick += async (_, e) =>
        {
            if (_menuEkranlari.TryGetValue(e.Element, out var tur) && tur != _ekranlar.Gecerli)
                await GosterAsync(tur);
        };
        return menu;
    }

    private void MenuOgesiEkle(AccordionControl menu, EkranTuru tur, string ad, SvgImage simge)
    {
        var oge = new AccordionControlElement(ElementStyle.Item) { Text = ad, Hint = ad };
        oge.ImageOptions.SvgImage = simge;
        oge.ImageOptions.SvgImageSize = new Size(26, 26);
        menu.Elements.Add(oge);
        _menuEkranlari[oge] = tur;
    }
}
