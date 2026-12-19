using DevExpress.XtraEditors;

namespace VetNova.UI;

/// <summary>
/// Sol menüdeki "Hastalar" ekranı. Üç görünümü vardır: hasta listesi, sahip listesi ve seçilen hastanın kartı.
/// Listeler arasında üstteki "Hastalar | Sahipler" düğmeleriyle geçilir; kart açıkken bu düğmeler gizlenir.
/// Görünümler birbirini tanımaz; aralarındaki geçişi (olaylar üzerinden) bu sınıf yönetir.
/// </summary>
public class HastalarEkrani : EkranTemeli
{
    private readonly HastaListesiGorunumu _liste = new();
    private readonly SahipListesiGorunumu _sahipler = new() { Visible = false };
    private readonly HastaKartiGorunumu _kart = new() { Visible = false };
    private readonly Panel _gecis = new() { Dock = DockStyle.Top, Height = 44, BackColor = Tema.Zemin };
    private readonly CheckButton _hastalarDugmesi = GecisDugmesi("Hastalar", true);
    private readonly CheckButton _sahiplerDugmesi = GecisDugmesi("Sahipler", false);

    public HastalarEkrani()
    {
        Padding = new Padding(0);
        Controls.Add(_kart);
        Controls.Add(_sahipler);
        Controls.Add(_liste);
        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Tema.Zemin, WrapContents = false };
        dugmeler.Controls.Add(_hastalarDugmesi);
        dugmeler.Controls.Add(_sahiplerDugmesi);
        _gecis.Controls.Add(dugmeler);
        Controls.Add(_gecis); // En son eklenen önce yerleşir: geçiş şeridi üstte, görünümler kalan alanı doldurur.

        _hastalarDugmesi.CheckedChanged += async (_, _) => { if (_hastalarDugmesi.Checked) await ListeyiGosterAsync(); };
        _sahiplerDugmesi.CheckedChanged += async (_, _) => { if (_sahiplerDugmesi.Checked) await SahipleriGosterAsync(); };
        _sahipler.SahipEklendi += id => HayvanEklemeyiOner(id);
        Resize += (_, _) => _gecis.Padding = new Padding(Height < 720 ? 12 : 20, 10, 0, 0);

        _liste.HastaSecildi += async id => await KartiAcAsync(id);
        _liste.YeniHastaIstendi += async (_, _) => await YeniHastaAsync();
        _liste.YeniSahipIstendi += (_, _) => YeniSahip();
        _kart.HastaIstendi += async id => await KartiAcAsync(id);
        _kart.ListeyeDonIstendi += async (_, _) => await ListeyiGosterAsync();
    }

    public override string Baslik => _kart.Visible && _kart.HayvanId is not null ? "Hasta kartı"
        : _sahipler.Visible ? "Sahipler" : "Hastalar";

    /// <summary>Ekrana her girişte açık olan görünümün verisi yenilenir (başka ekranda yapılan değişiklikler görünsün).</summary>
    public override async Task YenileAsync()
    {
        if (_kart.Visible && _kart.HayvanId is { } id)
            await GuvenliAsync(() => _kart.YukleAsync(id));
        else if (_sahipler.Visible)
            await GuvenliAsync(_sahipler.YenileAsync);
        else
            await GuvenliAsync(_liste.YenileAsync);
    }

    /// <summary>Hasta kartını açar (başka ekranlar da, ör. ana ekrandaki hasta satırı, bunu kullanabilir).</summary>
    public async Task KartiAcAsync(int hayvanId)
    {
        await GuvenliAsync(async () =>
        {
            await _kart.YukleAsync(hayvanId);
            _kart.Visible = true;
            _kart.BringToFront();
            _liste.Visible = false;
            _sahipler.Visible = false;
            _gecis.Visible = false;
            _kart.OdagiAyarla();
        });
    }

    // Deneme senaryosu için (bkz. OlcumSenaryosu test-arama)
    internal HastaListesiGorunumu Liste => _liste;
    internal bool KartAcik => _kart.Visible;

    internal async Task ListeyiGosterAsync()
    {
        _hastalarDugmesi.Checked = true;
        _gecis.Visible = true;
        _liste.Visible = true;
        _liste.BringToFront();
        _kart.Visible = false;
        _sahipler.Visible = false;
        await GuvenliAsync(_liste.YenileAsync);
        _liste.AramayaOdaklan();
    }

    private async Task SahipleriGosterAsync()
    {
        _sahipler.Visible = true;
        _sahipler.BringToFront();
        _liste.Visible = false;
        _kart.Visible = false;
        await GuvenliAsync(_sahipler.YenileAsync);
        _sahipler.AramayaOdaklan();
    }

    private static CheckButton GecisDugmesi(string metin, bool secili)
    {
        var dugme = new CheckButton { Text = metin, GroupIndex = 1, Checked = secili, Width = 96, Height = 30, Margin = new Padding(0, 0, 4, 0) };
        dugme.Appearance.Font = new Font("Segoe UI Semibold", 9.5f);
        return dugme;
    }

    private async Task YeniHastaAsync()
    {
        using var form = new HayvanFormu();
        if (form.ShowDialog(FindForm()) == DialogResult.OK)
            await KartiAcAsync(form.KaydedilenId); // Yeni hastanın kartı hemen açılır
    }

    private void YeniSahip()
    {
        using var form = new SahipFormu();
        if (form.ShowDialog(FindForm()) == DialogResult.OK)
            HayvanEklemeyiOner(form.KaydedilenId);
    }

    private void HayvanEklemeyiOner(int sahipId)
    {
        if (!Arayuz.Onayla(FindForm(), "Sahip kaydedildi. Şimdi bu sahibe bir hayvan eklemek ister misiniz?", "VetNova"))
            return;
        using var hayvanFormu = new HayvanFormu(sahipId: sahipId);
        if (hayvanFormu.ShowDialog(FindForm()) == DialogResult.OK)
            _ = KartiAcAsync(hayvanFormu.KaydedilenId);
    }

    /// <summary>Veritabanı hatası olursa program kapanmaz; anlaşılır Türkçe mesaj gösterilir.</summary>
    private static async Task GuvenliAsync(Func<Task> islem)
    {
        try
        {
            await islem();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }
}
