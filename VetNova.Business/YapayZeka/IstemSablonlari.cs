using System.Globalization;
using System.Text;
using VetNova.Entities;

namespace VetNova.Business;

/// <summary>
/// Yapay zekaya gönderilen Türkçe komutlar (istem / prompt).
/// GİZLİLİK: Sahibin adı, telefonu, e-postası, adresi ve mikroçip numarası asla gönderilmez.
/// Sahip mesajında ad yerine yer tutucu kullanılır; gerçek ad cevap geldikten sonra bilgisayarda eklenir.
/// </summary>
internal static class IstemSablonlari
{
    public const string SahipYeri = "{SAHIP_ADI}";
    public const string HekimYeri = "{HEKIM_ADI}";
    private const int EnFazlaGecmisZiyaret = 5;

    private static readonly CultureInfo Turkce = new("tr-TR");

    // ---------- Arama ----------

    public const string AramaSistemMesaji = """
        Sen bir veteriner kliniği programının arama yardımcısısın. Kullanıcının Türkçe cümlesini arama ölçütlerine çevirirsin.
        Yalnızca aşağıdaki alanları olan bir JSON nesnesi döndür, başka hiçbir şey yazma.

        {"turler": [], "sikayetler": [], "tarih": null, "asi": [], "odeme": null}

        - turler: cümlede geçen hayvan türleri: "Kedi", "Köpek", "Kuş", "Tavşan", "Kemirgen", "Sürüngen", "Balık".
        - sikayetler: cümlede geçen hastalık belirtisi veya tanı, yalın ad olarak ("kusan" → "kusma", "topallayan" → "topallama"). En fazla 3.
        - tarih: yalnızca şu kodlardan biri: "bugun", "dun", "bu_hafta", "gecen_hafta", "bu_ay", "gecen_ay", "bu_yil", "gecen_yil", "son_gun:N", "son_hafta:N", "son_ay:N", "ay:N" (1-12). Tarih hesaplama.
        - asi: aşı zamanı geçmişse "gecikti", yaklaşıyorsa "yaklasiyor".
        - odeme: borç varsa "odenmemis", ödenmişse "odenmis".

        KURALLAR
        - Cümlede geçmeyen hiçbir ölçütü ekleme; emin değilsen alanı boş bırak.
        - Cümle hasta aramasıyla ilgili değilse bütün alanları boş bırak.
        - [sahip], [hasta], [telefon] gibi köşeli parantezli yerler gizlenmiş bilgilerdir; onları yok say.

        ÖRNEKLER
        "geçen hafta öksüren köpekler" → {"turler": ["Köpek"], "sikayetler": ["öksürük"], "tarih": "gecen_hafta", "asi": [], "odeme": null}
        "aşı zamanı yaklaşan tavşanlar" → {"turler": ["Tavşan"], "sikayetler": [], "tarih": null, "asi": ["yaklasiyor"], "odeme": null}
        "parasını vermeyenler" → {"turler": [], "sikayetler": [], "tarih": null, "asi": [], "odeme": "odenmemis"}
        "yarın yağmur yağar mı" → {"turler": [], "sikayetler": [], "tarih": null, "asi": [], "odeme": null}
        """;

    // ---------- Muayene notu ----------

    public static string NotSistemMesaji => $$"""
        Sen bir veteriner kliniğinde hekime yardım eden asistansın. Hekimin aceleyle yazdığı kısa notu düzenlersin.

        KURALLAR
        - Yalnızca verilen bilgileri kullan. Bulgu, ilaç, doz veya tanı uydurma; eksik bilgi için "belirtilmedi" yaz.
        - Tanıyı hekim koyar: ön tanıyı yalnızca hekimin bugünkü notundan veya "Hekimin tanısı" satırından al. Hekim bugün tanı yazmadıysa "Belirtilmedi" yaz.
        - Geçmiş ziyaretlerin tanısını ve tedavisini bugünün tanısı veya tedavisi gibi yazma; geçmişi yalnızca Anamnez'de ve uyarılarda an.
        - Vital bulguları olduğu gibi aktar; normal/anormal yorumu yapma.
        - Hekimin yazdığı tıbbi terimleri ve test adlarını çevirme, olduğu gibi bırak (ör. "drawer testi", "RTG").
        - Dil: düzgün, akıcı, yazım kurallarına uygun Türkçe.
        - "SİSTEMİN BULDUĞU UYARILAR" bölümündeki her uyarıyı uyarılar listesine ve tıbbi kaydın Plan kısmına mutlaka yansıt.

        ÇIKTI: Yalnızca aşağıdaki biçimde bir JSON nesnesi döndür, başka hiçbir şey yazma.
        {
          "tibbiKayit": "Anamnez: ...\nBulgular: ...\nÖn tanı: ...\nTedavi: ...\nPlan: ...",
          "sahipMesaji": "...",
          "uyarilar": ["..."]
        }

        - tibbiKayit: Anamnez, Bulgular, Ön tanı, Tedavi, Plan başlıkları; her biri ayrı satırda, tıbbi dille.
        - sahipMesaji: hayvan sahibine yazılmış, sade, sıcak, tıbbi terim içermeyen 4-6 cümle. Selamlama ("Sayın ...") ve imza YAZMA, onları program ekler; yalnızca mesajın gövdesini yaz. Hasta sahibin kendisi DEĞİL, hayvanıdır: hayvandan adıyla, üçüncü kişi olarak bahset (ör. "Duman'ın sol arka bacağı...", "Duman'a ilacını verin"); sahibe "bacağınız", "ağrınız" gibi ifadeler kullanma. Ne yapıldığını, ilaçların nasıl verileceğini, nelere dikkat edileceğini ve ne zaman tekrar gelinmesi gerektiğini anlat. Hekim tanı yazmadıysa hastalık adı verme.
        - uyarilar: hekimin dikkat etmesi gerekenler (tekrarlayan şikayet, alerji–ilaç çakışması, eksik önemli bilgi). Yoksa boş liste [].
        """;

    public static string NotKullaniciMesaji(Muayene muayene, IReadOnlyList<Muayene> gecmis, IReadOnlyList<KlinikUyari> kuralUyarilari)
    {
        var sb = new StringBuilder();
        sb.AppendLine("HASTA");
        HastaBilgisi(sb, muayene.Hayvan, muayene.Tarih);

        sb.AppendLine();
        sb.AppendLine($"BUGÜNKÜ MUAYENE ({muayene.Tarih:dd.MM.yyyy})");
        Satir(sb, "Şikayet", muayene.Sikayet);
        Satir(sb, "Vital bulgular", Vitaller(muayene));
        Satir(sb, "Hekim notu", muayene.HekimNotu);
        Satir(sb, "Hekimin tanısı", muayene.Tani
            ?? "YAZILMADI. Ön tanı satırına aynen \"Belirtilmedi\" yaz; tahmin yürütme, sahip mesajında hastalık adı verme.");
        Satir(sb, "Hekimin tedavisi", muayene.Tedavi);
        Satir(sb, "Yapılan işlemler / verilen ilaçlar", Kalemler(muayene));

        sb.AppendLine();
        sb.AppendLine("GEÇMİŞ ZİYARETLER (yeniden eskiye)");
        GecmisZiyaretler(sb, gecmis);

        sb.AppendLine();
        sb.AppendLine("SİSTEMİN BULDUĞU UYARILAR");
        if (kuralUyarilari.Count == 0)
            sb.AppendLine("- Yok.");
        foreach (var uyari in kuralUyarilari)
            sb.AppendLine($"- {uyari.Mesaj}");

        return sb.ToString();
    }

    // ---------- Hasta özeti ----------

    public const string HastaOzetiSistemMesaji = """
        Sen bir veteriner kliniğinde hekime yardım eden asistansın.
        Hasta kartının en üstünde gösterilecek kısa bir özet yaz: en fazla 4 cümle, sade ve akıcı Türkçe.
        Yalnızca verilen bilgileri kullan, uydurma. Alerjileri, gecikmiş veya yaklaşan aşı ve uygulamaları ve tekrarlayan sorunları mutlaka belirt.
        "İlaç uygulaması" olarak işaretlenenler (ör. iç parazit uygulaması) aşı değildir; onlara "aşı" deme.
        Tek paragraf yaz. Başlık, "Ad: ..., Tür: ..." gibi alan listesi, madde işareti veya biçimlendirme kullanma.
        """;

    public static string HastaOzetiKullaniciMesaji(Hayvan hayvan, DateTime bugun)
    {
        var sb = new StringBuilder();
        sb.AppendLine("HASTA");
        HastaBilgisi(sb, hayvan, bugun);

        sb.AppendLine();
        sb.AppendLine("MUAYENE GEÇMİŞİ (yeniden eskiye)");
        GecmisZiyaretler(sb, hayvan.Muayeneler.OrderByDescending(m => m.Tarih).ToList());

        sb.AppendLine();
        sb.AppendLine("AŞILAR VE KORUYUCU UYGULAMALAR (her birinin son kaydı)");
        var sonAsilar = AsiDurumKurali.EnSonKayitlar(hayvan.AsiKayitlari)
            .OrderBy(a => a.SonrakiTarih)
            .ToList();
        if (sonAsilar.Count == 0)
            sb.AppendLine("- Kayıtlı aşı yok.");
        foreach (var asi in sonAsilar)
        {
            // Küçük modeller tarihleri karşılaştırırken hata yapabildiği için durumu hazır, açık bir cümleyle veriyoruz.
            int kalanGun = AsiDurumKurali.KalanGun(asi, bugun) ?? int.MaxValue;
            var durum = asi.SonrakiTarih is null ? "sonraki tarih belirlenmemiş"
                : kalanGun < 0 ? $"DİKKAT: GECİKMİŞ, sonraki doz {-kalanGun} gün önce yapılmalıydı"
                : kalanGun <= AsiDurumKurali.YaklasanGun ? $"DİKKAT: YAKLAŞIYOR, sonraki doza {kalanGun} gün kaldı"
                : $"güncel, sonraki doza {kalanGun} gün var";
            sb.AppendLine($"- {asi.Asi?.Ad} ({TurEtiketi(asi.Asi)}): son uygulama {asi.UygulamaTarihi:dd.MM.yyyy}, sonraki doz {asi.SonrakiTarih:dd.MM.yyyy} → {durum}");
        }
        return sb.ToString();
    }

    // ---------- Günün özeti ----------

    public const string GunOzetiSistemMesaji = """
        Sen bir veteriner kliniğinin asistanısın. Klinik ekibi için günün kısa özetini yaz.
        En fazla 5 madde; her madde "- " ile başlasın ve tek cümle olsun. Başlık yazma, doğrudan maddelerle başla. Sade Türkçe kullan.
        Önce dikkat gerektirenleri (operasyonlar, gelmiş ve bekleyen hastalar, gecikmiş aşılar), sonra sayıları yaz.
        Yalnızca verilen bilgileri kullan, uydurma.
        Randevular durumlarına göre ayrı başlıklar altında verilir. Bir hastanın durumunu yalnızca altında listelendiği başlıktan al;
        farklı başlıklardaki hastaları aynı cümlede birleştirme.
        """;

    /// <summary>
    /// Günün randevuları durumlarına göre gruplanır. Tek liste halinde satır sonunda durum yazınca küçük modeller
    /// "kliniğe geldi" ile "henüz gelmedi" hastalarını karıştırabiliyordu; ayrı başlıklar bu karışıklığı önler.
    /// </summary>
    private static readonly (RandevuDurumu Durum, string Baslik)[] DurumGruplari =
    {
        (RandevuDurumu.Muayenede, "ŞU AN MUAYENEDE"),
        (RandevuDurumu.Geldi, "KLİNİĞE GELDİ, SIRA BEKLİYOR"),
        (RandevuDurumu.Bekliyor, "HENÜZ KLİNİĞE GELMEDİ (ileri saatteki randevular)"),
        (RandevuDurumu.Tamamlandi, "MUAYENESİ TAMAMLANDI"),
        (RandevuDurumu.Iptal, "İPTAL EDİLDİ"),
    };

    public static string GunOzetiKullaniciMesaji(PanoOzeti pano, DateTime bugun)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"TARİH: {bugun.ToString("dd MMMM yyyy, dddd", Turkce)}");
        sb.AppendLine();
        sb.AppendLine("BUGÜNÜN RANDEVULARI");
        if (pano.BugununAkisi.Count == 0)
            sb.AppendLine("- Randevu yok.");
        foreach (var (durum, baslik) in DurumGruplari)
        {
            var grup = pano.BugununAkisi.Where(r => r.Durum == durum).OrderBy(r => r.Tarih).ToList();
            if (grup.Count == 0)
                continue;

            sb.AppendLine();
            sb.AppendLine($"{baslik}:");
            foreach (var r in grup)
            {
                var hasta = r.Hayvan is null ? "?" : $"{r.Hayvan.Ad} ({r.Hayvan.Tur.GorunenAd()})";
                // Gizlilik: hekim ve sahip adı gönderilmez.
                sb.AppendLine($"- {r.Tarih:HH:mm} {hasta}, {r.Tur.GorunenAd()}, neden: {r.Neden ?? "belirtilmedi"}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("SAYILAR");
        sb.AppendLine($"- Kayıtlı hasta: {pano.KayitliHastaSayisi}");
        sb.AppendLine($"- Aşısı {AsiDurumKurali.YaklasanGun} gün içinde yaklaşan: {pano.AsisiYaklasanSayisi}, aşısı gecikmiş: {pano.AsisiGecikmisSayisi}");
        sb.AppendLine($"- Bekleyen ödeme: {pano.BekleyenOdemeSayisi} fatura, toplam {pano.BekleyenOdemeTutari.ToString("N2", Turkce)} TL");
        return sb.ToString();
    }

    // ---------- Aşı hatırlatması ----------

    public const string AsiHatirlatmaSistemMesaji = """
        Sen bir veteriner kliniğinin asistanısın. Hayvan sahibine gönderilecek kısa bir aşı / koruyucu uygulama hatırlatma mesajının yalnızca GÖVDESİNİ yaz.

        KURALLAR
        - 3-5 cümle; sıcak, sade, nazik Türkçe. Tıbbi terim kullanma.
        - Selamlama ("Sayın ...") ve imza YAZMA; onları program ekler.
        - Her hayvanı adıyla an. Aşı veya uygulama yapılacak olan sahip değil, hayvandır.
        - "İlaç uygulaması" olarak işaretlenenler AŞI DEĞİLDİR: onlara asla "aşı" deme, adını aynen kullan (ör. "iç parazit uygulaması").
        - Durumu "GECİKTİ" olan kayıt için nazik ama net ol, asla suçlama; hayvanı hastalıklara karşı koruduğunu bir cümleyle belirt ve en kısa sürede randevu almalarını rica et.
        - Durumu "YAKLAŞIYOR" olan kayıt için tarihini yaz ve randevu almalarını öner.
        - Yalnızca verilen bilgileri kullan: fiyat, kampanya, ilaç, hastalık adı veya telefon numarası uydurma.
        - Düz metin yaz; başlık, madde işareti veya biçimlendirme kullanma.
        """;

    /// <summary>Hatırlatılacak aşılar. Sahibin adı, telefonu, e-postası ve adresi bilerek eklenmez.</summary>
    public static string AsiHatirlatmaKullaniciMesaji(IReadOnlyList<AsiKaydi> kayitlar, DateTime bugun)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"HATIRLATILACAKLAR (bugün: {MesajBicimleyici.UzunTarih(bugun)})");
        foreach (var k in kayitlar.OrderBy(k => k.SonrakiTarih))
        {
            var tarih = k.SonrakiTarih is null ? "belirlenmemiş" : MesajBicimleyici.UzunTarih(k.SonrakiTarih.Value);
            // Küçük modeller talimata, ilgili verinin hemen yanında yazıldığında daha iyi uyuyor.
            // "aşının" / "uygulamanın": TurAdi + "nın" ekiyle.
            var talimat = AsiDurumKurali.Hesapla(k, bugun) == AsiDurumu.Gecikti
                ? $"mesajda bu {k.Asi.TurAdi}nın zamanının geçtiğini nazikçe ve açıkça söyle"
                : $"mesajda bu {k.Asi.TurAdi}nın tarihini ({tarih}) mutlaka yaz";
            sb.AppendLine($"- {k.Hayvan.Ad} ({k.Hayvan.Tur.GorunenAd()}): {k.Asi.Ad} ({TurEtiketi(k.Asi)}) — sonraki tarih {tarih} → {AsiZamani.DurumMetni(k, bugun)} → {talimat}");
        }
        sb.AppendLine();
        sb.AppendLine("Mesajı hayvan sahibine \"siz\" diye hitap ederek yaz (ör. \"randevu almanızı rica ederiz\").");
        return sb.ToString();
    }

    /// <summary>İstemde her kaydın yanına yazılan tür: modelin parazit uygulamasına "aşı" dememesi için açıkça belirtilir.</summary>
    private static string TurEtiketi(Asi? asi) => asi?.ParazitUygulamasi == true ? "ilaç uygulaması, aşı DEĞİL" : "aşı";

    // ---------- Ortak parçalar ----------

    /// <summary>Hastanın tıbbi bilgileri. Sahip bilgileri ve mikroçip numarası bilerek eklenmez.</summary>
    private static void HastaBilgisi(StringBuilder sb, Hayvan hayvan, DateTime tarih)
    {
        Satir(sb, "Ad", hayvan.Ad);
        Satir(sb, "Tür", hayvan.Tur.GorunenAd());
        Satir(sb, "Irk", hayvan.Irk);
        Satir(sb, "Cinsiyet", hayvan.Cinsiyet.GorunenAd());
        Satir(sb, "Yaş", hayvan.YasMetni(tarih));
        Satir(sb, "Kilo", hayvan.Kilo is null ? null : $"{Sayi(hayvan.Kilo.Value)} kg");
        Satir(sb, "Kısırlaştırılmış", hayvan.Kisir ? "Evet" : "Hayır");
        Satir(sb, "Bilinen alerjiler", hayvan.Alerjiler ?? "Kayıtlı alerji yok");
    }

    private static void GecmisZiyaretler(StringBuilder sb, IReadOnlyList<Muayene> gecmis)
    {
        if (gecmis.Count == 0)
        {
            sb.AppendLine("- Önceki ziyaret yok.");
            return;
        }

        foreach (var m in gecmis.Take(EnFazlaGecmisZiyaret))
        {
            var parcalar = new[]
            {
                m.Sikayet is null ? null : $"Şikayet: {m.Sikayet}",
                m.Tani is null ? null : $"Tanı: {m.Tani}",
                m.Tedavi is null ? null : $"Tedavi: {m.Tedavi}",
                m.Sonuc is null ? null : $"Sonuç: {m.Sonuc}",
            }.Where(p => p is not null);
            sb.AppendLine($"- {m.Tarih:dd.MM.yyyy}: {string.Join("; ", parcalar)}");
        }
    }

    private static string? Vitaller(Muayene m)
    {
        var parcalar = new[]
        {
            m.Kilo is null ? null : $"kilo {Sayi(m.Kilo.Value)} kg",
            m.Ates is null ? null : $"ateş {Sayi(m.Ates.Value)} °C",
            m.Nabiz is null ? null : $"nabız {m.Nabiz}/dk",
            m.Solunum is null ? null : $"solunum {m.Solunum}/dk",
        }.Where(p => p is not null).ToList();
        return parcalar.Count == 0 ? null : string.Join(", ", parcalar);
    }

    private static string? Kalemler(Muayene m)
    {
        if (m.Kalemler.Count == 0)
            return null;
        return string.Join("; ", m.Kalemler.Select(k =>
            $"{k.Hizmet?.Ad} × {k.Adet}" + (k.Doz is null ? string.Empty : $" ({k.Doz})")));
    }

    private static void Satir(StringBuilder sb, string baslik, string? deger)
    {
        if (!string.IsNullOrWhiteSpace(deger))
            sb.AppendLine($"- {baslik}: {deger.Trim()}");
    }

    private static string Sayi(decimal deger) => deger.ToString("0.###", Turkce);
}
