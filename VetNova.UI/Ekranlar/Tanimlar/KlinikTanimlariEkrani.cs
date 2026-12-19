using DevExpress.XtraEditors;

namespace VetNova.UI;

/// <summary>
/// Sol menüdeki "Klinik tanımları" ekranı (dişli simgesi): seyrek değişen listeler tek yerde.
/// Bölümler arasında, Hastalar ekranındaki gibi üstteki düğmelerle geçilir. Yeni bir bölüm eklemek için
/// ITanimGorunumu uygulayan görünümü listeye yazmak yeterlidir.
/// </summary>
public class KlinikTanimlariEkrani : EkranTemeli
{
    private readonly ITanimGorunumu[] _bolumler = [new HizmetListesiGorunumu(), new VeterinerListesiGorunumu()];
    private ITanimGorunumu _acik;

    public KlinikTanimlariEkrani()
    {
        Padding = new Padding(0);
        _acik = _bolumler[0];
        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, WrapContents = false };
        foreach (var bolum in _bolumler)
        {
            var gorunum = (Control)bolum;
            gorunum.Visible = bolum == _acik;
            Controls.Add(gorunum);

            var dugme = new CheckButton { Text = bolum.Baslik, GroupIndex = 1, Checked = bolum == _acik, Width = 110, Height = 30, Margin = new Padding(0, 0, 4, 0) };
            dugme.Appearance.Font = new Font("Segoe UI Semibold", 9.5f);
            dugme.CheckedChanged += async (_, _) => { if (dugme.Checked) await BolumuGosterAsync(bolum); };
            dugmeler.Controls.Add(dugme);
        }
        var gecis = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Tema.Zemin };
        gecis.Controls.Add(dugmeler);
        Controls.Add(gecis); // En son eklenen önce yerleşir: geçiş şeridi üstte, görünümler kalan alanı doldurur.
        Resize += (_, _) => gecis.Padding = new Padding(Height < 720 ? 12 : 20, 10, 0, 0);
    }

    public override string Baslik => "Klinik tanımları";

    public override Task YenileAsync() => _acik.YenileAsync();

    private async Task BolumuGosterAsync(ITanimGorunumu bolum)
    {
        _acik = bolum;
        foreach (var diger in _bolumler)
            ((Control)diger).Visible = diger == bolum;
        await bolum.YenileAsync();
        bolum.AramayaOdaklan();
    }
}
