using DevExpress.XtraEditors;
using VetNova.Business;
using static VetNova.UI.Arayuz;

namespace VetNova.UI;

/// <summary>
/// Hasta listesinin akıllı arama bölümü: cümle Enter ya da ✦ ile aranır, anlaşılan ölçütler tablonun üstünde etiket olarak durur.
/// </summary>
/// <remarks>
/// - Yazarken yapay zeka çağrılmaz; hızlı arama eskisi gibi çalışır ve yazmaya başlamak akıllı aramayı kapatır.
/// - İstek arka planda çalışır, ekran donmaz. Yeni arama eskisini iptal eder; geç gelen eski cevap gösterilmez (bkz. _surum).
/// - Etiket kaldırılınca ve hasta kartından dönülünce yalnızca veritabanı yeniden sorulur, yapay zeka değil.
/// </remarks>
public partial class HastaListesiGorunumu
{
    private YapayZekaAsistani? _asistan;
    private CancellationTokenSource? _yzIptal;
    private AkilliAramaSonucu? _akilli;
    private bool _metinKodlaDegisiyor;

    private readonly SimpleButton _akilliAra = AcikDugme("✦", 44);
    private readonly FlowLayoutPanel _serit = new() { Dock = DockStyle.Fill, BackColor = Tema.Zemin, WrapContents = true, Margin = new Padding(0), Visible = false };

    /// <summary>Listeye en son hangi istek yazacak? Her yeni istek artırır; numarası eskiyen isteğin sonucu atılır.</summary>
    private int _surum;

    private void AkilliAramayiKur()
    {
        _akilliAra.ToolTip = "Akıllı arama (Enter): cümleyle arayın.\nÖrnek: \"geçen ay kusan kediler\", \"borcu olan köpekler\"";
        _akilliAra.Click += async (_, _) => await AkilliAraAsync();
        Resize += (_, _) => SeritYuksekliginiAyarla();
        Disposed += (_, _) => _yzIptal?.Cancel();
    }

    /// <summary>Enter: hızlı arama sonuç verdiyse seçili hastayı açar; vermediyse (ör. bir cümle yazıldıysa) akıllı aramayı başlatır.</summary>
    private async Task EnterAsync()
    {
        if (_yzIptal is not null || _akilli is not null)
        {
            await AkilliAraAsync();
            return;
        }
        if (_aramaZamanlayici.Enabled) // Henüz yazılana göre aranmadı: ekrandaki liste eski metnin sonucu
        {
            _aramaZamanlayici.Stop();
            await GuvenliAsync(YenileAsync);
        }
        if (string.IsNullOrWhiteSpace(_arama.Text) || _gorunum.DataRowCount > 0)
            SeciliHastayiAc();
        else
            await AkilliAraAsync();
    }

    private async Task AkilliAraAsync()
    {
        _aramaZamanlayici.Stop();
        _yzIptal?.Cancel();
        _yzIptal = null;
        var cumle = _arama.Text.Trim();
        if (cumle.Length == 0)
        {
            _akilli = new AkilliAramaSonucu { Durum = AramaDurumu.Anlasilmadi };
            _surum++;
            SonucuGoster();
            AramayaOdaklan();
            return;
        }

        var iptal = _yzIptal = new CancellationTokenSource();
        int surum = ++_surum;
        _akilli = null;
        SeridiGoster();
        try
        {
            _asistan ??= await Task.Run(() => new YapayZekaAsistani()); // Ayar dosyası okunur; ekran beklemesin
            var asistan = _asistan;
            var sonuc = await Task.Run(() => asistan.AkilliAraAsync(cumle, iptal.Token), iptal.Token);
            if (surum != _surum || IsDisposed)
                return;
            _yzIptal = null;
            _akilli = sonuc;
            SonucuGoster();
        }
        catch (OperationCanceledException)
        {
            // Yeni arama başladı, yazılmaya devam edildi ya da temizlendi.
        }
        catch (Exception hata)
        {
            if (surum != _surum || IsDisposed)
                return;
            _yzIptal = null;
            Program.HataGoster(hata);
            await GuvenliAsync(YenileAsync);
        }
    }

    /// <summary>Etiketlerdeki ölçütlerle veritabanını yeniden sorar (yapay zekaya gidilmez).</summary>
    private async Task EtiketlerleAraAsync(AkilliAramaSonucu sonuc)
    {
        int surum = ++_surum;
        var satirlar = sonuc.Durum == AramaDurumu.Anlasilmadi ? [] : await Task.Run(() => sonuc.Durum == AramaDurumu.KelimeAramasi
            ? new AramaServisi().KelimeAra(sonuc.Kelimeler, sonuc.Suzgec)
            : new AramaServisi().Ara(sonuc.Suzgec));
        if (surum != _surum || IsDisposed)
            return;
        _akilli = sonuc with { Satirlar = satirlar };
        SonucuGoster();
    }

    private async Task EtiketiKaldirAsync(AramaEtiketi etiket)
    {
        if (_akilli is not { } sonuc)
            return;
        var kalan = sonuc.Suzgec.Kaldir(etiket);
        if (kalan.Bos && sonuc.Kelimeler.Count == 0)
            await TemizleAsync();
        else
        {
            _akilli = sonuc with { Suzgec = kalan }; // Hemen yazılır: art arda kaldırmada eski etiket geri gelmesin
            await GuvenliAsync(() => EtiketlerleAraAsync(_akilli));
        }
    }

    /// <summary>Arama kutusu, etiketler ve süren istek dahil her şeyi bırakıp normal hasta listesine döner.</summary>
    private async Task TemizleAsync()
    {
        MetniYaz(string.Empty);
        AkilliAramayiBirak();
        await GuvenliAsync(YenileAsync);
        AramayaOdaklan();
    }

    /// <summary>Süren isteği iptal eder ve etiket şeridini kapatır; listeyi yenilemez.</summary>
    private void AkilliAramayiBirak()
    {
        _yzIptal?.Cancel();
        _yzIptal = null;
        _akilli = null;
        _surum++;
        SeridiGoster();
    }

    private async Task OrnegiAraAsync(string ornek)
    {
        MetniYaz(ornek);
        await AkilliAraAsync();
    }

    /// <summary>Kutuya kodla yazar; kullanıcı yazmış gibi hızlı arama başlatılmaz.</summary>
    private void MetniYaz(string metin)
    {
        _metinKodlaDegisiyor = true;
        _arama.Text = metin;
        _metinKodlaDegisiyor = false;
        _aramaZamanlayici.Stop();
    }

    // ---------------- Görünüm ----------------

    private void SonucuGoster()
    {
        var sonuc = _akilli!;
        bool anlasilmadi = sonuc.Durum == AramaDurumu.Anlasilmadi;
        ListeyiYaz(sonuc.Satirlar.ToList(),
            anlasilmadi ? "Akıllı arama" : sonuc.Satirlar.Count == 0 ? "Sonuç yok" : $"{sonuc.Satirlar.Count} hasta bulundu",
            sonuc is { Aciklama: not null, Durum: AramaDurumu.Anlasilmadi } ? "Biraz sonra yeniden deneyebilir ya da hasta veya sahip adıyla arayabilirsiniz."
            : anlasilmadi ? "Yukarıdaki örneklerden birine tıklayabilir ya da cümleyi başka sözlerle yazabilirsiniz." : AkilliAramaSonucu.SonucYok);
        SeridiGoster();
    }

    /// <summary>Şeridin bütün halleri (aranıyor, etiketler, anlaşılmadı, kapalı) tek yerden çizilir.</summary>
    private void SeridiGoster()
    {
        _serit.SuspendLayout();
        var eskiler = _serit.Controls.Cast<Control>().ToList();
        _serit.Controls.Clear();
        if (eskiler.Count > 0 && IsHandleCreated)
            BeginInvoke(() => eskiler.ForEach(k => k.Dispose())); // Tıklanan düğme, tıklama işi bitmeden yok edilmesin

        bool araniyor = _yzIptal is not null;
        if (araniyor)
        {
            _altBaslik.Text = "Aranıyor…";
            SeriteEkle(SeritYazisi("✦ Aranıyor…", Tema.Mor));
            SeriteEkle(TemizleDugmesi("Vazgeç"));
        }
        else if (_akilli is { Durum: AramaDurumu.Anlasilmadi, Aciklama: not null } cevapsiz)
        {
            // Cümle yanlış değil, yapay zekaya ulaşılamadı: örnek cümleler de aynı şekilde sonuçsuz kalırdı.
            KaynakVeAciklamaEkle(cevapsiz);
            SeriteEkle(TemizleDugmesi("Temizle"));
        }
        else if (_akilli is { Durum: AramaDurumu.Anlasilmadi } bos)
        {
            bool yazilmadi = string.IsNullOrWhiteSpace(_arama.Text);
            SeriteEkle(SeritYazisi(yazilmadi ? "Bir cümle yazın, örneğin:" : "Anlaşılmadı. Örneğin şöyle sorabilirsiniz:", Tema.KoyuMetin));
            foreach (var ornek in AkilliAramaSonucu.OrnekCumleler)
            {
                var dugme = SeritDugmesi(ornek);
                dugme.Click += async (_, _) => await OrnegiAraAsync(ornek);
                SeriteEkle(dugme);
            }
            SeriteEkle(TemizleDugmesi("Temizle"));
            KaynakVeAciklamaEkle(bos);
        }
        else if (_akilli is { } sonuc)
        {
            foreach (var etiket in sonuc.Suzgec.Etiketler)
            {
                var kutu = new AramaEtiketiKutusu(etiket.Metin, DeviceDpi);
                kutu.Kaldirildi += async (_, _) => await EtiketiKaldirAsync(etiket);
                SeriteEkle(kutu);
            }
            if (sonuc.Kelimeler.Count > 0)
                SeriteEkle(SeritYazisi($"Aranan kelimeler: {string.Join(", ", sonuc.Kelimeler)}", Tema.KoyuMetin));
            SeriteEkle(TemizleDugmesi("Temizle"));
            if (sonuc.Anlasilmayanlar.Count > 0)
                SeriteEkle(SeritYazisi(sonuc.Durum == AramaDurumu.KelimeAramasi
                    ? $"Aranamadı: {string.Join(", ", sonuc.Anlasilmayanlar)}"
                    : $"Anlaşılmadı: {string.Join(", ", sonuc.Anlasilmayanlar)}", Tema.Mercan));
            KaynakVeAciklamaEkle(sonuc);
        }

        bool acik = _serit.Controls.Count > 0;
        bool eslesme = _akilli?.Satirlar.Any(s => !string.IsNullOrEmpty(s.EslesenKayit)) == true;
        if (_eslesenSutun.Visible != eslesme)
        {
            // Yer açmak için ziyaret sayısı, eşleşen kayıt görünürken gizlenir.
            _ziyaretSutunu.Visible = !eslesme;
            _eslesenSutun.Visible = eslesme;
            (eslesme ? _eslesenSutun : _ziyaretSutunu).VisibleIndex = 6;
        }
        _serit.ResumeLayout(true);
        SeritYuksekliginiAyarla(); // Görünmeden önce: yerleşim sürerken değişen satır yüksekliği dikkate alınmıyor
        _serit.Visible = acik;
    }

    private void KaynakVeAciklamaEkle(AkilliAramaSonucu sonuc)
    {
        if (sonuc.Aciklama is { } aciklama)
        {
            var yazi = SeritYazisi(sonuc.Durum == AramaDurumu.KelimeAramasi
                ? "Yapay zeka cevap vermedi, normal kelime araması yapıldı."
                : "Yapay zeka cevap vermedi; cümlede normal aramayla bulunabilecek bir kelime yok.", Tema.Mercan);
            yazi.ToolTip = aciklama; // Ayrıntılı neden, üzerine gelince
            SeriteEkle(yazi);
        }
        else if (sonuc.Kaynak is { } kaynak)
        {
            SeriteEkle(SeritYazisi(kaynak, Tema.GriMetin, 9f));
        }
    }

    private void SeriteEkle(Control kontrol) => _serit.Controls.Add(kontrol);

    private LabelControl SeritYazisi(string metin, Color renk, float punto = 9.5f)
    {
        var yazi = Etiket(metin, punto, FontStyle.Regular, renk, tekSatir: true);
        yazi.Margin = new Padding(2, Px(6), Px(12), Px(6));
        return yazi;
    }

    /// <summary>Örnek cümle ve "Temizle" için şeride sığan küçük, beyaz düğme.</summary>
    private SimpleButton SeritDugmesi(string metin)
    {
        var dugme = CerceveliDugme(metin);
        dugme.Appearance.Font = new Font("Segoe UI Semibold", 9f);
        var yazi = TextRenderer.MeasureText(metin, dugme.Appearance.Font);
        dugme.Size = new Size(yazi.Width + Px(22), AramaEtiketiKutusu.Yukseklik(DeviceDpi));
        dugme.Margin = new Padding(0, 0, Px(8), Px(6));
        return dugme;
    }

    private SimpleButton TemizleDugmesi(string metin)
    {
        var dugme = SeritDugmesi(metin);
        dugme.Click += async (_, _) => await TemizleAsync();
        return dugme;
    }

    private int Px(int deger) => deger * DeviceDpi / 96;

    /// <summary>
    /// Etiketler kaç satıra sığıyorsa şerit o kadar yükselir; tablo altında kalır, üstüne binmez.
    /// Yükseklik kontrollerin kendi boyutlarından hesaplanır: şerit gizliyken kontroller henüz yerleşmediği için konumlarına bakılmaz.
    /// </summary>
    private void SeritYuksekliginiAyarla()
    {
        int genislik = _kok.ClientSize.Width - _kok.Padding.Horizontal;
        int x = 0, satir = 0, toplam = 0;
        foreach (Control k in _serit.Controls)
        {
            int en = k.Width + k.Margin.Horizontal;
            if (x > 0 && x + en > genislik)
            {
                toplam += satir;
                x = satir = 0;
            }
            x += en;
            satir = Math.Max(satir, k.Height + k.Margin.Vertical);
        }
        toplam += satir;
        if (_kok.RowStyles[1].Height != toplam)
            _kok.RowStyles[1].Height = toplam;
    }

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

    // ---------------- Deneme senaryosu (bkz. OlcumSenaryosu test-arama) ----------------

    internal AkilliAramaSonucu? GosterilenArama => _akilli;
    internal bool Araniyor => _yzIptal is not null;
    internal int SatirSayisi => _gorunum.DataRowCount;
    internal string YazilanMetin() => _arama.Text;
    internal void KullaniciGibiYaz(string metin) => _arama.Text = metin;
    internal SimpleButton AkilliAraDugmesi => _akilliAra;
    internal IReadOnlyList<Control> SeritKontrolleri => _serit.Controls.Cast<Control>().ToList();
    internal (int SeritAlti, int TabloUstu) Yerlesim => (_serit.Controls.Cast<Control>().Select(c => _serit.Top + c.Bottom).DefaultIfEmpty(0).Max(), _tablo.Parent!.Top);
    internal string SeritOlculeri => $"gorunur={_serit.Visible} serit={_serit.Bounds} satir={_kok.RowStyles[1].Height} kontroller={string.Join(" ", _serit.Controls.Cast<Control>().Select(c => $"{c.Top}+{c.Height}"))}";
    internal Task EnterIleAraAsync() => EnterAsync();
    internal void HastayiAc() => SeciliHastayiAc();
}
