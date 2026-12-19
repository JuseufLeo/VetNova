using System.Globalization;
using DevExpress.XtraEditors;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Yapılan bir aşının (ya da parazit uygulamasının) kaydı. Sonraki tarih, aşının tekrar süresinden hesaplanıp gösterilir.
/// İleri tarih kuralı AsiKaydi sınıfındadır; bozulursa uyarı tarih kutusunun yanında ve altta çıkar.
/// </summary>
public class AsiKaydiFormu : KayitFormu
{
    /// <summary>Formun açılması için gereken listeler; ekran bunları arka planda okur.</summary>
    public sealed record Listeler(List<Secenek> Hastalar, List<Secenek> Hekimler, List<Asi> Asilar);

    private static readonly CultureInfo Turkce = new("tr-TR");

    private readonly List<Asi> _asiTanimlari;
    private readonly LookUpEdit _hasta = new();
    private readonly LookUpEdit _asi = new();
    private readonly LookUpEdit _hekim = new();
    private readonly DateEdit _tarih = new();
    private readonly TextEdit _sonraki = new();

    /// <param name="hayvanId">Önceden seçili gelecek hasta (listede seçili satır).</param>
    /// <param name="asiId">Önceden seçili gelecek aşı.</param>
    public AsiKaydiFormu(Listeler listeler, int? hayvanId = null, int? asiId = null) : base("Yeni aşı kaydı", 560)
    {
        _asiTanimlari = listeler.Asilar;
        SecimKutusu(_hasta, "Hasta adı veya sahibinin adını yazın");
        SecimKutusu(_asi, "Aşı veya uygulama seçin");
        SecimKutusu(_hekim, "Hekim seçin");
        _hasta.Properties.DataSource = listeler.Hastalar;
        _hekim.Properties.DataSource = listeler.Hekimler;
        _asi.Properties.DataSource = listeler.Asilar.Select(a => new Secenek(a.Id, a.Ad)).ToList();
        _sonraki.Properties.ReadOnly = true;
        _sonraki.TabStop = false;

        AlanEkle(_hasta, "Hasta *", "Hayvan");
        AlanEkle(_asi, "Aşı / uygulama *", "Aşı");
        AlanEkle(_hekim, "Hekim *", "Veteriner");
        AlanEkle(_tarih, "Yapıldığı tarih *", "Uygulama tarihi");
        AlanEkle(_sonraki, "Sonraki tarih (otomatik)");
        YanYana(_tarih, _sonraki);
        NotEkle("* ile işaretli alanlar zorunludur. Yapıldığı tarih bugünden sonra olamaz.");
        BoyutuAyarla();

        _asi.EditValueChanged += (_, _) => SonrakiTarihiGoster();
        _tarih.EditValueChanged += (_, _) => SonrakiTarihiGoster();

        _hasta.EditValue = hayvanId;
        _asi.EditValue = asiId;
        _hekim.EditValue = listeler.Hekimler.MinBy(h => h.Id)?.Id; // Varsayılan hekim: ilk kaydedilen
        _tarih.DateTime = DateTime.Today;
        SonrakiTarihiGoster();
    }

    /// <summary>Kayıttan sonra ekranda gösterilecek kısa yazı ("Duman: Kuduz kaydedildi. Sonraki tarih 19.12.2027").</summary>
    public string KayitOzeti { get; private set; } = string.Empty;

    /// <summary>Eklenen aşı kaydının Id'si; liste yenilenince bu satır seçilir.</summary>
    public int KaydedilenId { get; private set; }

    /// <summary>Hasta, hekim ve aşı listelerini veritabanından okur (arka planda çağrılır).</summary>
    public static Listeler SecenekleriOku() => new(HastaSecenekleri(), HekimSecenekleri(), new AsiServisi().Listele());

    private void SonrakiTarihiGoster()
    {
        var asi = _asiTanimlari.FirstOrDefault(a => a.Id == (_asi.EditValue as int?));
        _sonraki.Text = asi is null || _tarih.EditValue is not DateTime tarih
            ? string.Empty
            : $"{asi.SonrakiTarihHesapla(tarih).ToString("dd.MM.yyyy", Turkce)}  ({asi.TekrarGun} gün sonra)";
    }

    protected override void Kaydet()
    {
        if (_tarih.EditValue is not DateTime tarih)
            throw new GecersizVeriException("Uygulama tarihi", "Aşının yapıldığı tarihi seçin.");

        var kayit = new AsiServisi().AsiUygula(
            _hasta.EditValue is int hayvanId ? hayvanId : 0,
            _asi.EditValue is int asiId ? asiId : 0,
            _hekim.EditValue is int hekimId ? hekimId : 0,
            tarih);

        KaydedilenId = kayit.Id;
        var hastaAdi = _hasta.Text.Split(" · ")[0];
        KayitOzeti = $"{hastaAdi}: {_asi.Text} kaydedildi. Sonraki tarih {kayit.SonrakiTarih?.ToString("dd.MM.yyyy", Turkce)}";
    }
}
