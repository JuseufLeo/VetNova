using DevExpress.XtraEditors;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>Sahip ekleme / düzenleme penceresi. Kurallar (ad zorunlu, telefon zorunlu, e-posta biçimi) Entities ve SahipServisi'nde.</summary>
public class SahipFormu : KayitFormu
{
    private readonly SahipServisi _servis = new();
    private readonly Sahip? _mevcut;
    private readonly TextEdit _adSoyad = new();
    private readonly TextEdit _telefon = new();
    private readonly TextEdit _eposta = new();
    private readonly MemoEdit _adres = new() { Height = 64 };

    /// <param name="mevcut">Düzenlenecek sahip; yeni kayıt için null.</param>
    public SahipFormu(Sahip? mevcut = null)
        : base(mevcut is null ? "Yeni sahip" : "Sahibi düzenle", 460)
    {
        _mevcut = mevcut;

        AlanEkle(_adSoyad, "Ad soyad *", "Ad soyad");
        AlanEkle(_telefon, "Telefon *", "Telefon").Properties.NullValuePrompt = "0555 000 00 00";
        AlanEkle(_eposta, "E-posta", "E-posta").Properties.NullValuePrompt = "İsteğe bağlı";
        AlanEkle(_adres, "Adres").Properties.NullValuePrompt = "İsteğe bağlı";
        NotEkle("* ile işaretli alanlar zorunludur.");
        BoyutuAyarla();

        if (mevcut is not null)
        {
            _adSoyad.Text = mevcut.AdSoyad;
            _telefon.Text = mevcut.Telefon;
            _eposta.Text = mevcut.Eposta;
            _adres.Text = mevcut.Adres;
        }
    }

    /// <summary>Kaydedilen sahibin Id'si (yeni sahip eklenince hayvan formunda otomatik seçilsin diye).</summary>
    public int KaydedilenId { get; private set; }

    protected override void Kaydet()
    {
        // Property'ler kendi doğrulamasını yapar: ad boşsa "Ad soyad" alanına, e-posta hatalıysa "E-posta" alanına hata düşer.
        var sahip = new Sahip
        {
            Id = _mevcut?.Id ?? 0,
            AdSoyad = _adSoyad.Text,
            Telefon = _telefon.Text,
            Eposta = _eposta.Text,
            Adres = _adres.Text,
        };

        if (_mevcut is null)
            _servis.Ekle(sahip);
        else
            _servis.Guncelle(sahip);
        KaydedilenId = sahip.Id;
    }
}
