using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Hizmet (ilaç / işlem) ekleme ve düzenleme penceresi. Seçilen türe göre Ilac ya da Islem nesnesi oluşturulur.
/// Kilitler burada yalnızca gösterilir; asıl kontrol HizmetServisi'ndedir.
/// </summary>
public class HizmetFormu : KayitFormu
{
    private readonly HizmetServisi _servis = new();
    private readonly Hizmet? _mevcut;
    private readonly ImageComboBoxEdit _tur = new();
    private readonly TextEdit _ad = new();
    private readonly SpinEdit _fiyat = new();

    /// <param name="mevcut">Düzenlenecek hizmet; yeni kayıt için null.</param>
    /// <param name="kullanimSayisi">Hizmetin kullanıldığı muayene sayısı; 0'dan büyükse ad da kilitlenir.</param>
    public HizmetFormu(Hizmet? mevcut = null, int kullanimSayisi = 0)
        : base(mevcut is null ? "Yeni hizmet" : "Hizmeti düzenle", 500)
    {
        _mevcut = mevcut;
        bool kullanilmis = mevcut is not null && kullanimSayisi > 0;

        _tur.Properties.Items.Add(new ImageComboBoxItem("İlaç (fiyat adetle çarpılır)", (object)true));
        _tur.Properties.Items.Add(new ImageComboBoxItem("İşlem (sabit ücret)", (object)false));
        _tur.Properties.NullValuePrompt = "İlaç mı, işlem mi?";
        _ad.Properties.MaxLength = 100;
        _ad.Properties.NullValuePrompt = "ör. Karprofen 50 mg tablet, Röntgen";
        _fiyat.Properties.IsFloatValue = true;
        _fiyat.Properties.Increment = 10;
        _fiyat.Properties.EditMask = "n2";
        _fiyat.Properties.UseMaskAsDisplayFormat = true;
        _fiyat.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
        _fiyat.EditValue = null;

        AlanEkle(_tur, "Tür *", "Tür");
        AlanEkle(_ad, "Hizmet adı *", "Hizmet adı");
        AlanEkle(_fiyat, "Birim fiyat (₺) *", "Birim fiyat");
        if (mevcut is null)
        {
            NotEkle("* zorunlu alan. Tür, kaydettikten sonra değiştirilemez.");
        }
        else
        {
            NotEkle("Yeni fiyat yalnızca bundan sonraki muayenelerde geçerli olur.", Tema.Mor);
            NotEkle(kullanilmis
                ? $"Ad ve tür kilitli: {kullanimSayisi} muayenede kullanıldı, eski faturalar değişmesin."
                : "Tür sonradan değiştirilemez. Gerekirse yeni bir hizmet ekleyin.");
            _tur.EditValue = mevcut is Ilac;
            _ad.Text = mevcut.Ad;
            _fiyat.EditValue = mevcut.BirimFiyat;
            _tur.Enabled = false;
            _ad.Enabled = !kullanilmis;
        }
        BoyutuAyarla();
    }

    /// <summary>Kaydedilen hizmetin Id'si; liste yenilenince bu satır seçilir.</summary>
    public int KaydedilenId { get; private set; }

    protected override void Kaydet()
    {
        if (_tur.EditValue is not bool ilacMi)
            throw new GecersizVeriException("Tür", "Hizmetin türünü seçin: ilaç ya da işlem.");

        // Ad ve fiyat doğrulaması Hizmet sınıfının property'lerindedir (boş ad, eksi fiyat).
        Hizmet hizmet = ilacMi ? new Ilac() : new Islem();
        hizmet.Id = _mevcut?.Id ?? 0;
        hizmet.Ad = _ad.Text;
        if (_fiyat.EditValue is null)
            throw new GecersizVeriException("Birim fiyat", "Birim fiyatı yazın (ücretsizse 0).");
        hizmet.BirimFiyat = _fiyat.Value;

        if (_mevcut is null)
            _servis.Ekle(hizmet);
        else
            _servis.Guncelle(hizmet);
        KaydedilenId = hizmet.Id;
    }
}
