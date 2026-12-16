using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace VetNova.UI;

/// <summary>Henüz yapılmamış ekranlar için geçici sayfa (ekran geçişlerini şimdiden denemek için).</summary>
public class HazirlaniyorEkrani : EkranTemeli
{
    private readonly string _baslik;

    public HazirlaniyorEkrani(string baslik, string aciklama)
    {
        _baslik = baslik;

        var baslikEtiketi = new LabelControl
        {
            Text = baslik,
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 44,
        };
        baslikEtiketi.Appearance.Font = new Font("Segoe UI Semibold", 18f);
        baslikEtiketi.Appearance.ForeColor = Tema.KoyuMetin;

        var aciklamaEtiketi = new LabelControl
        {
            Text = aciklama,
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 28,
        };
        aciklamaEtiketi.Appearance.Font = new Font("Segoe UI", 10.5f);
        aciklamaEtiketi.Appearance.ForeColor = Tema.GriMetin;
        aciklamaEtiketi.Appearance.TextOptions.WordWrap = WordWrap.Wrap;

        // Dock=Top olan kontroller ters sırayla eklenir: en son eklenen en üstte durur.
        Controls.Add(aciklamaEtiketi);
        Controls.Add(baslikEtiketi);
    }

    public override string Baslik => _baslik;
}
