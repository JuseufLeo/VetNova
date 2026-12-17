using System.Globalization;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using VetNova.Business;
using VetNova.Entities;

namespace VetNova.UI;

/// <summary>
/// Randevu ekleme / düzenleme penceresi. Hasta adı ya da sahibinin adıyla aranır; saat listeden seçilir
/// ya da elle yazılır (ör. 10:40). Çakışma, geçmiş saat ve durum kuralları RandevuServisi'nde kontrol edilir.
/// </summary>
public class RandevuFormu : KayitFormu
{
    private static readonly CultureInfo Turkce = new("tr-TR");
    private static readonly int[] Sureler = [15, 20, 30, 45, 60, 90, 120];

    private readonly RandevuServisi _servis = new();
    private readonly Randevu? _mevcut;

    private readonly LookUpEdit _hasta = new();
    private readonly LookUpEdit _hekim = new();
    private readonly DateEdit _tarih = new();
    private readonly ComboBoxEdit _saat = new();
    private readonly ImageComboBoxEdit _sure = new();
    private readonly ImageComboBoxEdit _tur = new();
    private readonly ImageComboBoxEdit _durum = new();
    private readonly TextEdit _neden = new();

    /// <param name="mevcut">Düzenlenecek randevu; yeni kayıt için null.</param>
    /// <param name="baslangic">Yeni randevunun önerilen başlangıcı (takvimde tıklanan hücre).</param>
    /// <param name="hayvanId">Önceden seçili gelecek hasta (hasta kartındaki "Randevu ver").</param>
    /// <param name="veterinerId">Önceden seçili gelecek hekim.</param>
    public RandevuFormu(Randevu? mevcut = null, DateTime? baslangic = null, int? hayvanId = null, int? veterinerId = null)
        : base(mevcut is null ? "Yeni randevu" : $"{mevcut.Hayvan?.Ad ?? "Randevu"} — randevuyu düzenle", 560)
    {
        _mevcut = mevcut;

        SecimKutusu(_hasta, "Hasta adı veya sahibinin adını yazın");
        SecimKutusu(_hekim, "Hekim seçin");
        SecenekleriYukle();

        _tarih.Properties.MinValue = mevcut is null ? DateTime.Today : DateTime.MinValue;
        for (var t = TimeSpan.FromHours(TakvimOneriKurali.MesaiBasi); t < TimeSpan.FromHours(TakvimOneriKurali.MesaiSonu); t += TimeSpan.FromMinutes(15))
            _saat.Properties.Items.Add(t.ToString(@"hh\:mm"));
        _saat.Properties.NullValuePrompt = "ör. 10:30";
        foreach (var dakika in Sureler)
            _sure.Properties.Items.Add(new ImageComboBoxItem($"{dakika} dakika", (object)dakika));
        foreach (var tur in Enum.GetValues<RandevuTuru>())
            _tur.Properties.Items.Add(new ImageComboBoxItem(tur.GorunenAd(), tur));
        _neden.Properties.NullValuePrompt = "ör. Kontrol, Karma aşı, Topallama";

        AlanEkle(_hasta, "Hasta *", "Hayvan");
        AlanEkle(_hekim, "Hekim *", "Veteriner");
        AlanEkle(_tarih, "Tarih *", "Tarih");
        AlanEkle(_saat, "Saat *", "Saat");
        YanYana(_tarih, _saat);
        AlanEkle(_tur, "Randevu türü");
        AlanEkle(_sure, "Süre", "Randevu süresi (dakika)");
        YanYana(_tur, _sure);
        AlanEkle(_neden, "Neden");
        if (mevcut is not null)
        {
            // Durum yalnızca kurallara uygun seçeneklerle değişir; "Muayenede/Tamamlandı" muayene ekranından gelir.
            AlanEkle(_durum, "Durum", "Durum");
            _durum.Properties.Items.Add(new ImageComboBoxItem(mevcut.Durum.GorunenAd(), mevcut.Durum));
            foreach (var durum in RandevuDurumKurallari.SonrakiDurumlar(mevcut.Durum)
                         .Where(d => d is not (RandevuDurumu.Muayenede or RandevuDurumu.Tamamlandi)))
                _durum.Properties.Items.Add(new ImageComboBoxItem(durum.GorunenAd(), durum));
        }
        NotEkle("* ile işaretli alanlar zorunludur. Aynı hekimin aynı saatte iki randevusu olamaz.");
        BoyutuAyarla();

        Doldur(mevcut, baslangic, hayvanId, veterinerId);
    }

    private void Doldur(Randevu? randevu, DateTime? baslangic, int? hayvanId, int? veterinerId)
    {
        if (randevu is null)
        {
            var bas = baslangic ?? SonrakiBosCeyrek();
            _hasta.EditValue = hayvanId;
            _hekim.EditValue = veterinerId ?? (_hekim.Properties.DataSource as List<Secenek>)?.FirstOrDefault()?.Id;
            _tarih.DateTime = bas.Date;
            _saat.Text = bas.ToString("HH:mm");
            _sure.EditValue = 30;
            _tur.EditValue = RandevuTuru.Muayene;
            return;
        }

        _hasta.EditValue = randevu.HayvanId;
        _hekim.EditValue = randevu.VeterinerId;
        _tarih.DateTime = randevu.Tarih.Date;
        _saat.Text = randevu.Tarih.ToString("HH:mm");
        if (!Sureler.Contains(randevu.SureDakika))
            _sure.Properties.Items.Add(new ImageComboBoxItem($"{randevu.SureDakika} dakika", (object)randevu.SureDakika));
        _sure.EditValue = randevu.SureDakika;
        _tur.EditValue = randevu.Tur;
        _durum.EditValue = randevu.Durum;
        _neden.Text = randevu.Neden;
    }

    /// <summary>Şu andan sonraki ilk çeyrek saat (mesai dışındaysa ertesi gün 09:00).</summary>
    private static DateTime SonrakiBosCeyrek()
    {
        var simdi = DateTime.Now;
        var ceyrek = simdi.Date.AddMinutes(Math.Ceiling(simdi.TimeOfDay.TotalMinutes / 15) * 15);
        if (ceyrek.Hour < TakvimOneriKurali.MesaiBasi)
            return ceyrek.Date.AddHours(TakvimOneriKurali.MesaiBasi);
        if (ceyrek.Hour >= TakvimOneriKurali.MesaiSonu)
            return ceyrek.Date.AddDays(1).AddHours(TakvimOneriKurali.MesaiBasi);
        return ceyrek;
    }

    protected override void Kaydet()
    {
        var randevu = new Randevu
        {
            Id = _mevcut?.Id ?? 0,
            HayvanId = _hasta.EditValue is int hayvanId ? hayvanId : 0,
            VeterinerId = _hekim.EditValue is int hekimId ? hekimId : 0,
            Tarih = _tarih.DateTime.Date + SaatOku(),
            SureDakika = _sure.EditValue is int sure ? sure : 30,
            Tur = _tur.EditValue is RandevuTuru tur ? tur : RandevuTuru.Muayene,
            Durum = _durum.EditValue is RandevuDurumu durum ? durum : RandevuDurumu.Bekliyor,
            Neden = _neden.Text,
        };

        if (_mevcut is null)
            _servis.Ekle(randevu);
        else
            _servis.Guncelle(randevu);
        KaydedilenId = randevu.Id;
    }

    /// <summary>Kaydedilen randevunun Id'si.</summary>
    public int KaydedilenId { get; private set; }

    /// <summary>"10:30", "10.30" ya da "1030" → 10:30. Mesai dışı ya da hatalıysa anlaşılır uyarı.</summary>
    private TimeSpan SaatOku()
    {
        var metin = (_saat.Text ?? string.Empty).Trim().Replace('.', ':');
        if (metin.Length == 4 && metin.All(char.IsDigit))
            metin = metin.Insert(2, ":");
        if (!TimeSpan.TryParseExact(metin, [@"h\:mm", @"hh\:mm"], Turkce, out var saat))
            throw new GecersizVeriException("Saat", "Saati 10:30 biçiminde yazın ya da listeden seçin.");
        if (saat < TimeSpan.FromHours(TakvimOneriKurali.MesaiBasi) || saat >= TimeSpan.FromHours(TakvimOneriKurali.MesaiSonu))
            throw new GecersizVeriException("Saat",
                $"Randevu mesai saatleri içinde olmalıdır ({TakvimOneriKurali.MesaiBasi:00}:00–{TakvimOneriKurali.MesaiSonu:00}:00).");
        return saat;
    }

    // ---------------- Seçim kutuları ----------------

    private static void SecimKutusu(LookUpEdit kutu, string ipucu)
    {
        kutu.Properties.DisplayMember = nameof(Secenek.Gosterim);
        kutu.Properties.ValueMember = nameof(Secenek.Id);
        kutu.Properties.NullText = string.Empty;
        kutu.Properties.NullValuePrompt = ipucu;
        kutu.Properties.SearchMode = SearchMode.AutoFilter; // Yazdıkça liste süzülür (adın herhangi bir yerinde)
        kutu.Properties.TextEditStyle = TextEditStyles.Standard;
        kutu.Properties.ShowHeader = false;
        kutu.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Gosterim)));
    }

    private void SecenekleriYukle()
    {
        try
        {
            _hasta.Properties.DataSource = new HayvanServisi().HastaListesi()
                .OrderBy(h => h.Ad, StringComparer.Create(Turkce, true))
                .Select(h => new Secenek(h.Id, $"{h.Ad} · {h.IrkVeyaTur} · {h.SahipAdi}"))
                .ToList();
            _hekim.Properties.DataSource = new VeterinerServisi().Listele()
                .Select(v => new Secenek(v.Id, v.GosterimAdi()))
                .ToList();
        }
        catch (Exception hata)
        {
            Program.HataGoster(hata);
        }
    }

    /// <summary>Son eklenen iki alanı aynı satıra koyar (form kısa kalsın, küçük ekranlara sığsın).</summary>
    private void YanYana(BaseEdit sol, BaseEdit sag)
        => Yerlesim.GetItemByControl(sag).Move(Yerlesim.GetItemByControl(sol), DevExpress.XtraLayout.Utils.InsertType.Right);

    private sealed record Secenek(int Id, string Gosterim);
}
