using DevExpress.XtraEditors;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>Veteriner ekleme / düzenleme penceresi. Telefon ve e-posta kuralları sahip formuyla aynıdır (Kisi ve IletisimKurallari).</summary>
public class VeterinerFormu : KayitFormu
{
    private readonly VeterinerServisi _servis = new();
    private readonly Veteriner? _mevcut;
    private readonly TextEdit _adSoyad = new();
    private readonly TextEdit _telefon = new();
    private readonly TextEdit _eposta = new();
    private readonly TextEdit _uzmanlik = new();

    /// <param name="mevcut">Düzenlenecek hekim; yeni kayıt için null.</param>
    public VeterinerFormu(Veteriner? mevcut = null)
        : base(mevcut is null ? "Yeni veteriner" : "Veterineri düzenle", 460)
    {
        _mevcut = mevcut;

        // Uzunluklar veritabanındaki alanlarla aynı; daha uzun metin baştan yazılamaz.
        _adSoyad.Properties.MaxLength = _eposta.Properties.MaxLength = _uzmanlik.Properties.MaxLength = 100;
        _telefon.Properties.MaxLength = 20;

        AlanEkle(_adSoyad, "Ad soyad *", "Ad soyad").Properties.NullValuePrompt = "ör. Ahmet Kaya";
        AlanEkle(_telefon, "Telefon *", "Telefon").Properties.NullValuePrompt = "0555 000 00 00";
        AlanEkle(_eposta, "E-posta", "E-posta").Properties.NullValuePrompt = "İsteğe bağlı";
        AlanEkle(_uzmanlik, "Uzmanlık").Properties.NullValuePrompt = "İsteğe bağlı, ör. Cerrahi";
        NotEkle("* zorunlu alan. \"Dr.\" unvanı kendiliğinden eklenir.");
        BoyutuAyarla();

        if (mevcut is not null)
        {
            _adSoyad.Text = mevcut.AdSoyad;
            _telefon.Text = mevcut.Telefon;
            _eposta.Text = mevcut.Eposta;
            _uzmanlik.Text = mevcut.Uzmanlik;
        }
    }

    /// <summary>Kaydedilen hekimin Id'si; liste yenilenince bu satır seçilir.</summary>
    public int KaydedilenId { get; private set; }

    protected override void Kaydet()
    {
        var hekim = new Veteriner
        {
            Id = _mevcut?.Id ?? 0,
            AdSoyad = _adSoyad.Text,
            Telefon = _telefon.Text,
            Eposta = _eposta.Text,
            Uzmanlik = _uzmanlik.Text,
        };

        if (_mevcut is null)
            _servis.Ekle(hekim);
        else
            _servis.Guncelle(hekim);
        KaydedilenId = hekim.Id;
    }
}
