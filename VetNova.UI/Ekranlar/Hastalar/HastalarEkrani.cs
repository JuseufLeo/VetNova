namespace VetNova.UI;

/// <summary>
/// Sol menüdeki "Hastalar" ekranı. İki görünümü vardır: hasta listesi ve seçilen hastanın kartı.
/// Görünümler birbirini tanımaz; aralarındaki geçişi (olaylar üzerinden) bu sınıf yönetir.
/// </summary>
public class HastalarEkrani : EkranTemeli
{
    private readonly HastaListesiGorunumu _liste = new();
    private readonly HastaKartiGorunumu _kart = new() { Visible = false };

    public HastalarEkrani()
    {
        Padding = new Padding(0);
        Controls.Add(_kart);
        Controls.Add(_liste);

        _liste.HastaSecildi += async id => await KartiAcAsync(id);
        _liste.YeniHastaIstendi += async (_, _) => await YeniHastaAsync();
        _liste.YeniSahipIstendi += (_, _) => YeniSahip();
        _kart.HastaIstendi += async id => await KartiAcAsync(id);
        _kart.ListeyeDonIstendi += async (_, _) => await ListeyiGosterAsync();
    }

    public override string Baslik => _kart.Visible && _kart.HayvanId is not null ? "Hasta kartı" : "Hastalar";

    /// <summary>Ekrana her girişte açık olan görünümün verisi yenilenir (başka ekranda yapılan değişiklikler görünsün).</summary>
    public override async Task YenileAsync()
    {
        if (_kart.Visible && _kart.HayvanId is { } id)
            await GuvenliAsync(() => _kart.YukleAsync(id));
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
            _kart.OdagiAyarla();
        });
    }

    private async Task ListeyiGosterAsync()
    {
        _liste.Visible = true;
        _liste.BringToFront();
        _kart.Visible = false;
        await GuvenliAsync(_liste.YenileAsync);
        _liste.AramayaOdaklan();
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
        if (form.ShowDialog(FindForm()) == DialogResult.OK
            && Arayuz.Onayla(FindForm(), "Sahip kaydedildi. Şimdi bu sahibe bir hayvan eklemek ister misiniz?", "VetNova"))
        {
            using var hayvanFormu = new HayvanFormu(sahipId: form.KaydedilenId);
            if (hayvanFormu.ShowDialog(FindForm()) == DialogResult.OK)
                _ = KartiAcAsync(hayvanFormu.KaydedilenId);
        }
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
