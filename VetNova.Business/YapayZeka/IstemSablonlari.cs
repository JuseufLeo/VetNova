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

    // ---------- Muayene notu ----------

    public static string NotSistemMesaji => $$"""
        Sen bir veteriner kliniğinde hekime yardım eden asistansın. Hekimin aceleyle yazdığı kısa notu düzenlersin.

        KURALLAR
        - Yalnızca verilen bilgileri kullan. Bulgu, ilaç, doz veya tanı uydurma; eksik bilgi için "belirtilmedi" yaz.
        - Tanıyı hekim koyar: ön tanıyı yalnızca hekimin bugünkü notundan veya "Hekimin tanısı" satırından al. Hekim bugün tanı yazmadıysa "Belirtilmedi" yaz.
        - Geçmiş ziyaretlerin tanısını ve tedavisini bugünün tanısı veya tedavisi gibi yazma; geçmişi yalnızca Anamnez'de ve uyarılarda an.
        - Vital bulguları olduğu gibi aktar; normal/anormal yorumu yapma.
        - Dil: düzgün, akıcı, yazım kurallarına uygun Türkçe.
        - "SİSTEMİN BULDUĞU UYARILAR" bölümündeki her uyarıyı uyarılar listesine ve tıbbi kaydın Plan kısmına mutlaka yansıt.

        ÇIKTI: Yalnızca aşağıdaki biçimde bir JSON nesnesi döndür, başka hiçbir şey yazma.
        {
          "tibbiKayit": "Anamnez: ...\nBulgular: ...\nÖn tanı: ...\nTedavi: ...\nPlan: ...",
          "sahipMesaji": "...",
          "uyarilar": ["..."]
        }

        - tibbiKayit: Anamnez, Bulgular, Ön tanı, Tedavi, Plan başlıkları; her biri ayrı satırda, tıbbi dille.
        - sahipMesaji: hayvan sahibine yazılmış, sade, sıcak, tıbbi terim içermeyen 4-6 cümle. "Sayın {{SahipYeri}}," ile başla ve "{{HekimYeri}}" ile bitir; bu yer tutucuları aynen bırak. Ne olduğunu, ilaçların nasıl verileceğini, nelere dikkat edileceğini ve ne zaman tekrar gelinmesi gerektiğini anlat.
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
        Satir(sb, "Hekimin tanısı", muayene.Tani);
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
        Yalnızca verilen bilgileri kullan, uydurma. Alerjileri, gecikmiş veya yaklaşan aşıları ve tekrarlayan sorunları mutlaka belirt.
        Başlık, madde işareti veya biçimlendirme kullanma; sadece düz metin yaz.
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
        sb.AppendLine("AŞILAR (her aşının son kaydı)");
        var sonAsilar = hayvan.AsiKayitlari
            .GroupBy(a => a.AsiId)
            .Select(g => g.OrderByDescending(a => a.UygulamaTarihi).First())
            .OrderBy(a => a.SonrakiTarih)
            .ToList();
        if (sonAsilar.Count == 0)
            sb.AppendLine("- Kayıtlı aşı yok.");
        foreach (var asi in sonAsilar)
        {
            var durum = asi.GecikmisMi(bugun) ? "GECİKMİŞ" : asi.YaklasiyorMu(30, bugun) ? "30 gün içinde yapılmalı" : "zamanı var";
            sb.AppendLine($"- {asi.Asi?.Ad}: son {asi.UygulamaTarihi:dd.MM.yyyy}, sonraki {asi.SonrakiTarih:dd.MM.yyyy} ({durum})");
        }
        return sb.ToString();
    }

    // ---------- Günün özeti ----------

    public const string GunOzetiSistemMesaji = """
        Sen bir veteriner kliniğinin asistanısın. Klinik ekibi için günün kısa özetini yaz.
        En fazla 5 madde; her madde "- " ile başlasın ve tek cümle olsun. Sade Türkçe kullan.
        Önce dikkat gerektirenleri (operasyonlar, gelmiş ve bekleyen hastalar, gecikmiş aşılar), sonra sayıları yaz.
        Yalnızca verilen bilgileri kullan, uydurma.
        """;

    public static string GunOzetiKullaniciMesaji(PanoOzeti pano, DateTime bugun)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"TARİH: {bugun.ToString("dd MMMM yyyy, dddd", Turkce)}");
        sb.AppendLine();
        sb.AppendLine("BUGÜNÜN RANDEVULARI");
        if (pano.BugununAkisi.Count == 0)
            sb.AppendLine("- Randevu yok.");
        foreach (var r in pano.BugununAkisi)
        {
            var hasta = r.Hayvan is null ? "?" : $"{r.Hayvan.Ad} ({r.Hayvan.Tur.GorunenAd()})";
            sb.AppendLine($"- {r.Tarih:HH:mm} {hasta}, {r.Tur.GorunenAd()}, neden: {r.Neden ?? "belirtilmedi"}, " +
                          $"durum: {r.Durum.GorunenAd()}, hekim: {r.Veteriner?.GosterimAdi()}");
        }

        sb.AppendLine();
        sb.AppendLine("SAYILAR");
        sb.AppendLine($"- Kayıtlı hasta: {pano.KayitliHastaSayisi}");
        sb.AppendLine($"- Aşısı 30 gün içinde yaklaşan: {pano.AsisiYaklasanSayisi}, aşısı gecikmiş: {pano.AsisiGecikmisSayisi}");
        sb.AppendLine($"- Bekleyen ödeme: {pano.BekleyenOdemeSayisi} fatura, toplam {pano.BekleyenOdemeTutari.ToString("N2", Turkce)} TL");
        return sb.ToString();
    }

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
