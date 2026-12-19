using VetNova.Entities;

namespace VetNova.Data.OrnekVeri;

/// <summary>
/// Örnek verinin "son 2 hafta" bölümü: kliniğin günlük akışını gerçekçi göstermek için
/// ek sahipler/hayvanlar ve son 14 güne dağılmış muayeneler üretir (günde 3-6 hasta).
/// Bu muayenelerin birkaçı kliniğe ilk kez gelen, o gün kaydedilen hastalardır ("Yeni hasta" sayısı buradan gelir).
/// Böylece ana ekrandaki haftalık grafik dolu görünür ve geçen haftayla karşılaştırma anlamlı olur.
///
/// Rastgele sayı kullanılmaz: aynı gün yüklenen veri her seferinde aynıdır (demo ve testler için önemli).
/// Demo senaryosundaki hayvanlara (Duman, Mia...) burada ziyaret eklenmez; onların geçmişi ana dosyadadır.
/// </summary>
public static partial class OrnekVeriYukleyici
{
    /// <summary>Üreticinin ihtiyaç duyduğu, ana dosyada oluşturulmuş hekimler, hizmetler ve aşılar.</summary>
    private sealed record Katalog(
        Veteriner DrAhmet, Veteriner DrElif,
        Islem GenelMuayene, Islem Kontrol, Islem AsiUygulama, Islem KanTahlili, Islem Pansuman,
        Islem TirnakKesimi, Islem DisTorpuleme,
        Ilac Meloksikam, Ilac Probiyotik, Ilac KulakDamlasi, Ilac GozDamlasi, Ilac DisParazitDamlasi,
        Asi Kuduz, Asi KarmaKopek, Asi KarmaKedi, Asi Rhd);

    /// <summary>Bir hastalık şablonu: ilk ziyarette yazılanlar ve birkaç gün sonraki kontrolün adı.</summary>
    private sealed record Vaka(string Sikayet, string Not, string Tani, string Tedavi, string KontrolAdi,
                               Func<Katalog, MuayeneKalemi[]> Kalemler, decimal? Ates = null);

    private sealed class SonIkiHaftaVerisi
    {
        public List<Sahip> Sahipler { get; } = new();
        public List<Hayvan> Hayvanlar { get; } = new();
        public List<Muayene> Muayeneler { get; } = new();
        public List<AsiKaydi> AsiKayitlari { get; } = new();
    }

    private enum ZiyaretTuru { Ilk, Kontrol, Rutin }

    // Gün başına muayene sayısı: önce 13-7 gün öncesi (geçen hafta), sonra 6-1 gün öncesi (bu hafta).
    // Geçen hafta 26, bu hafta 28 + bugün tamamlanan 2 = 30 hasta: grafikte yaklaşık %15 artış.
    private static readonly int[] GunlukMuayeneSayisi = { 3, 4, 5, 3, 4, 4, 3, /* bu hafta */ 5, 4, 5, 4, 6, 4 };

    /// <summary>Son 2 haftada kliniğe ilk kez gelen hasta. Gun: GunlukMuayeneSayisi dizisindeki sıra (0 = 13 gün önce).</summary>
    private sealed record YeniKayit(int Gun, string Sahip, string Telefon, string Ad, HayvanTuru Tur, string Irk,
                                    Cinsiyet Cinsiyet, int YasGun, decimal Kilo, int VakaNo, Vaka? OzelVaka = null);

    /// <summary>Listelerdeki sıralı vakalara eklenmedi: eklenseydi bütün köpeklerin geçmişi değişirdi.</summary>
    private static readonly Vaka OksurukVakasi =
        new("3 gündür öksürük, geceleri artıyor", "kuru öksürük, boğaz hassas, ateş yok, akciğer sesleri temiz. park arkadaşında da varmış",
            "Bulaşıcı trakeobronşit (barınak öksürüğü) şüphesi", "Meloksikam 1x1, 3 gün; 1 hafta dinlenme, diğer köpeklerden uzak tutulmalı", "Öksürük kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.Meloksikam, 1, "1x1, 3 gün")]);

    // İki haftaya eşit yayılır: ay başında da ay sonunda da "bu ay yeni hasta" önceki aya yakın kalır.
    private static readonly YeniKayit[] YeniKayitlar =
    [
        new(0, "Tuna Bilgin", "0555 000 31 01", "Kurabiye", HayvanTuru.Kopek, "Melez", Cinsiyet.Erkek, 210, 11.4m, 0),
        new(2, "Melis Çetin", "0555 000 31 02", "Latte", HayvanTuru.Kedi, "Scottish Fold", Cinsiyet.Disi, 400, 3.6m, 1),
        new(4, "Arda Güler", "0555 000 31 03", "Pırtık", HayvanTuru.Kedi, "Tekir", Cinsiyet.Erkek, 150, 2.4m, 4),
        new(5, "Sevgi Aktaş", "0555 000 31 04", "Bambam", HayvanTuru.Kopek, "Cocker Spaniel", Cinsiyet.Erkek, 900, 12.8m, 1, OksurukVakasi),
        new(7, "Koray Deniz", "0555 000 31 05", "Melodi", HayvanTuru.Kus, "Kanarya", Cinsiyet.Bilinmiyor, 300, 0.03m, 1),
        new(9, "Esra Toprak", "0555 000 31 06", "Mırnav", HayvanTuru.Kedi, "Melez", Cinsiyet.Disi, 700, 3.9m, 0),
        new(11, "Yiğit Sarı", "0555 000 31 07", "Çorap", HayvanTuru.Kopek, "Terrier", Cinsiyet.Disi, 500, 7.9m, 4),
    ];

    private static readonly TimeSpan[] Saatler =
    {
        new(9, 0, 0), new(9, 45, 0), new(10, 30, 0), new(11, 30, 0), new(13, 30, 0), new(14, 30, 0),
    };

    private static readonly Vaka[] KopekVakalari =
    {
        new("2 gündür ishal, iştah biraz azalmış", "2 gün ishal, kusma yok, karın yumuşak, hafif dehidre. mama değişikliği olmuş",
            "Akut enterit (beslenme kaynaklı)", "Probiyotik 1x1, 5 gün; haşlanmış tavuk-pirinç diyeti", "İshal kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.Probiyotik, 1, "1x1, 5 gün")]),
        new("Kulağını sürekli kaşıyor, kötü koku var", "sağ kulak kızarık, kahverengi akıntı, koku var. temizlendi",
            "Otitis externa (dış kulak iltihabı)", "Kulak temizliği; kulak damlası 2x1, 7 gün", "Kulak kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.KulakDamlasi, 1, "2x1, 7 gün")]),
        new("Sağ ön patide kesik, basmıyor", "sağ ön pati yastığında 1 cm kesi, cam olabilir. temizlendi, pansuman. meloksikam 3g",
            "Sağ ön patide yüzeysel kesi", "Yara temizliği ve pansuman; meloksikam 1x1, 3 gün", "Pansuman kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.Pansuman), Kalem(k.Meloksikam, 1, "1x1, 3 gün")]),
        new("Halsizlik, 1 gündür yemek yemiyor", "halsiz, ateş yüksek, mukozalar normal. kan tahlili alındı: lökosit hafif yüksek",
            "Ateşli enfeksiyon şüphesi", "Meloksikam 1x1, 3 gün; bol su, ateş takibi", "Ateş kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.KanTahlili), Kalem(k.Meloksikam, 1, "1x1, 3 gün")], Ates: 39.8m),
        new("Sırtında kızarıklık ve kaşıntı", "bel bölgesinde kızarıklık, pire dışkısı görüldü. dış parazit damlası uygulandı",
            "Pire alerjisi dermatiti", "Dış parazit damlası; 1 ay sonra tekrar, ev ortamı ilaçlanmalı", "Deri kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.DisParazitDamlasi)]),
    };

    private static readonly Vaka[] KediVakalari =
    {
        new("Kusma, tüy yumağı çıkarıyor", "haftada 2-3 kusma, tüy yumağı. karın palpasyonu normal, ateş yok",
            "Tüy yumağına bağlı gastrit", "Probiyotik 1x1, 5 gün; düzenli tarama, malt macunu", "Kusma kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.Probiyotik, 1, "1x1, 5 gün")]),
        new("Gözünde akıntı ve kızarıklık", "sol gözde sulu akıntı, konjonktiva kızarık, kornea temiz",
            "Konjonktivit", "Göz damlası 3x1, 7 gün", "Göz kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.GozDamlasi, 1, "3x1, 7 gün")]),
        new("Sık sık kuma gidiyor, zorlanıyor", "sık idrar, az miktarda, mesane küçük ve hassas. kan tahlili normal",
            "Sistit (idrar kesesi iltihabı) şüphesi", "Meloksikam 1x1, 3 gün; ıslak mama, su tüketimini artırma", "İdrar kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.KanTahlili), Kalem(k.Meloksikam, 1, "1x1, 3 gün")]),
        new("Ağızdan kötü koku, kuru mamayı yemiyor", "diş taşı fazla, dişetleri kızarık, ateş yok",
            "Diş taşı ve dişeti iltihabı", "Ağız bakımı önerildi; diş temizliği için randevu verildi", "Ağız kontrolü",
            k => [Kalem(k.GenelMuayene)]),
        new("Kaşıntı ve tüy dökülmesi", "boyun ve kuyruk dibinde kaşıntı, pire görüldü. damla uygulandı",
            "Dış parazit (pire)", "Dış parazit damlası; evdeki diğer hayvanlar da uygulanmalı", "Parazit kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.DisParazitDamlasi)]),
    };

    private static readonly Vaka[] KusVakalari =
    {
        new("Göğüs tüylerini yoluyor", "göğüste tüy kaybı, deri sağlam. kafes küçük, tek başına",
            "Stres kaynaklı tüy yolma", "Kafes düzeni, oyuncak ve günlük uçuş önerildi", "Tüy kontrolü",
            k => [Kalem(k.GenelMuayene)]),
        new("Tırnakları uzamış, tünekten düşüyor", "tırnaklar uzun ve kıvrık, kesildi. tünek kalınlığı değiştirilmeli",
            "Tırnak uzaması", "Tırnak kesimi; doğal ağaç tünek önerildi", "Tırnak kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.TirnakKesimi)]),
        new("Hapşırıyor, burnunda akıntı var", "hapşırma, burun deliklerinde hafif akıntı, kafes cereyanda",
            "Üst solunum yolu enfeksiyonu şüphesi", "Kafes sıcak ve cereyansız yere alındı; 1 hafta takip", "Solunum kontrolü",
            k => [Kalem(k.GenelMuayene)]),
    };

    private static readonly Vaka[] KemirgenVeTavsanVakalari =
    {
        new("Yem yemiyor, dışkısı azaldı", "1 gündür iştahsız, dışkı küçük ve az. karın gazlı",
            "Sindirim yavaşlaması (GI staz)", "Meloksikam 1x1, 3 gün; bol kuru ot, bağırsak hareketi takibi", "Sindirim kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.Meloksikam, 1, "1x1, 3 gün")]),
        new("Ön dişleri uzamış, yemekte zorlanıyor", "kesici dişler uzun, hizası bozuk. törpülendi",
            "Diş uzaması", "Diş törpüleme; kemirme için odun ve bol kuru ot", "Diş kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.DisTorpuleme)]),
        new("Kulağında kabuklanma, kafasını sallıyor", "kulak içinde kabuklar, kaşıntı. uyuz akarı şüphesi, damla uygulandı",
            "Kulak uyuzu", "Dış parazit damlası; 2 hafta sonra tekrar", "Kulak kontrolü",
            k => [Kalem(k.GenelMuayene), Kalem(k.DisParazitDamlasi)]),
    };

    /// <summary>
    /// Ek sahip ve hayvanları oluşturur, son 13 güne muayeneleri dağıtır ve bugün tamamlanan aşı ziyaretini ekler.
    /// Her günün son hastası yeni kayıt olabilir (YeniKayitlar). Diğer hayvanlar sırayla gelir: 1. ziyaret bir şikayet, ~5 gün sonraki 2. ziyaret kontrol, 3. ziyaret aşı / rutin kontrol.
    /// </summary>
    private static SonIkiHaftaVerisi SonIkiHaftayiOlustur(Katalog k, DateTime bugun, out Dictionary<string, Hayvan> hayvanlar)
    {
        var veri = new SonIkiHaftaVerisi();

        Sahip S(string adSoyad, string telefon, string? eposta, int ayOnce)
        {
            var sahip = new Sahip { AdSoyad = adSoyad, Telefon = telefon, Eposta = eposta, OlusturmaTarihi = bugun.AddMonths(-ayOnce) };
            veri.Sahipler.Add(sahip);
            return sahip;
        }

        void H(Sahip sahip, string ad, HayvanTuru tur, string irk, Cinsiyet cinsiyet, DateTime? dogum, decimal kilo, bool kisir = false)
            => veri.Hayvanlar.Add(new Hayvan
            {
                Sahip = sahip, Ad = ad, Tur = tur, Irk = irk, Cinsiyet = cinsiyet, DogumTarihi = dogum, Kilo = kilo, Kisir = kisir,
                OlusturmaTarihi = sahip.OlusturmaTarihi,
            });

        // Kliniğin eski hastaları: kayıtları geçmiş aylarda, "Bu ay yeni hasta" sayısına girmezler.
        var selin = S("Selin Aydın", "0555 000 30 01", "selin.aydin@example.com", 16);
        H(selin, "Zeytin", HayvanTuru.Kedi, "Tekir", Cinsiyet.Disi, new DateTime(2019, 11, 3), 4.6m, kisir: true);
        H(selin, "Biber", HayvanTuru.Kemirgen, "Ginepig", Cinsiyet.Erkek, new DateTime(2024, 2, 15), 0.95m);
        var emre = S("Emre Koç", "0555 000 30 02", null, 11);
        H(emre, "Paşa", HayvanTuru.Kopek, "Kangal", Cinsiyet.Erkek, new DateTime(2020, 6, 10), 48.5m);
        var deniz = S("Deniz Çelik", "0555 000 30 03", "deniz.celik@example.com", 8);
        H(deniz, "Lokum", HayvanTuru.Kopek, "Maltese", Cinsiyet.Disi, new DateTime(2021, 12, 1), 3.4m, kisir: true);
        H(deniz, "Şeker", HayvanTuru.Kedi, "Van kedisi", Cinsiyet.Disi, new DateTime(2022, 4, 18), 3.9m);
        var hakan = S("Hakan Yurt", "0555 000 30 04", "hakan.yurt@example.com", 19);
        H(hakan, "Max", HayvanTuru.Kopek, "Labrador", Cinsiyet.Erkek, new DateTime(2019, 2, 22), 34.0m, kisir: true);
        var gamze = S("Gamze Polat", "0555 000 30 05", null, 5);
        H(gamze, "Maviş", HayvanTuru.Kus, "Muhabbet kuşu", Cinsiyet.Erkek, new DateTime(2023, 7, 1), 0.04m);
        H(gamze, "Sultan", HayvanTuru.Kus, "Sultan papağanı", Cinsiyet.Disi, new DateTime(2021, 5, 5), 0.09m);
        var oguz = S("Oğuz Tan", "0555 000 30 06", "oguz.tan@example.com", 22);
        H(oguz, "Bulut", HayvanTuru.Kedi, "Ankara kedisi", Cinsiyet.Erkek, new DateTime(2018, 9, 9), 5.4m, kisir: true);
        var ebru = S("Ebru Şimşek", "0555 000 30 07", "ebru.simsek@example.com", 4);
        H(ebru, "Pofuduk", HayvanTuru.Tavsan, "Aslan baş", Cinsiyet.Disi, new DateTime(2023, 3, 3), 1.6m);
        var kerem = S("Kerem Aksoy", "0555 000 30 08", null, 13);
        H(kerem, "Rocky", HayvanTuru.Kopek, "Alman çoban köpeği", Cinsiyet.Erkek, new DateTime(2020, 1, 12), 38.2m);
        var merve = S("Merve Güneş", "0555 000 30 09", "merve.gunes@example.com", 7);
        H(merve, "Tarçın", HayvanTuru.Kedi, "Scottish Fold", Cinsiyet.Erkek, new DateTime(2022, 10, 10), 4.8m, kisir: true);
        var serkan = S("Serkan Doğan", "0555 000 30 10", null, 10);
        H(serkan, "Çakıl", HayvanTuru.Kopek, "Jack Russell Terrier", Cinsiyet.Erkek, new DateTime(2021, 8, 8), 7.2m);
        var nazli = S("Nazlı Erdem", "0555 000 30 11", "nazli.erdem@example.com", 3);
        H(nazli, "Kartopu", HayvanTuru.Tavsan, "Hollanda cüce", Cinsiyet.Erkek, new DateTime(2024, 5, 5), 1.1m);
        H(nazli, "Misket", HayvanTuru.Kedi, "Sarman", Cinsiyet.Disi, new DateTime(2024, 1, 20), 3.2m);
        var tolga = S("Tolga Kurt", "0555 000 30 12", null, 15);
        H(tolga, "Odin", HayvanTuru.Kopek, "Sibirya kurdu", Cinsiyet.Erkek, new DateTime(2022, 2, 2), 24.5m);
        var pinar = S("Pınar Acar", "0555 000 30 13", "pinar.acar@example.com", 26);
        H(pinar, "Prenses", HayvanTuru.Kedi, "İran kedisi", Cinsiyet.Disi, new DateTime(2017, 6, 6), 3.7m, kisir: true);
        var irem = S("İrem Koçak", "0555 000 30 14", "irem.kocak@example.com", 12);
        H(irem, "Fıstık", HayvanTuru.Kopek, "Yorkshire Terrier", Cinsiyet.Disi, new DateTime(2020, 12, 12), 2.8m, kisir: true);
        // Son üç hayvan bugünün akışında da yer alır (3. ziyaretleri üretilmez, bugüne kalır).
        H(irem, "Gölge", HayvanTuru.Kedi, "Siyah tekir", Cinsiyet.Erkek, new DateTime(2021, 3, 30), 5.0m);
        var volkan = S("Volkan Eren", "0555 000 30 15", null, 6);
        H(volkan, "Kuki", HayvanTuru.Kus, "Cennet papağanı", Cinsiyet.Erkek, new DateTime(2022, 9, 1), 0.055m);
        var baris = S("Barış Yalçın", "0555 000 30 16", "baris.yalcin@example.com", 18);
        H(baris, "Zorro", HayvanTuru.Kopek, "Beagle", Cinsiyet.Erkek, new DateTime(2019, 7, 7), 13.5m);

        // ----- Son 13 güne ziyaretleri dağıt -----
        int sira = 0;
        int hayvanSayisi = veri.Hayvanlar.Count;
        for (int g = 0; g < GunlukMuayeneSayisi.Length; g++)
        {
            var gun = bugun.AddDays(-(GunlukMuayeneSayisi.Length - g)); // 13 gün önceden düne
            var yeni = YeniKayitlar.FirstOrDefault(y => y.Gun == g);
            int eskiHastaSayisi = GunlukMuayeneSayisi[g] - (yeni is null ? 0 : 1);
            if (yeni is not null)
                YeniHastaninIlkZiyareti(k, veri, yeni, gun, gun + Saatler[eskiHastaSayisi]);

            for (int i = 0; i < eskiHastaSayisi; i++, sira++)
            {
                int hayvanNo = sira % hayvanSayisi;
                var tur = (sira / hayvanSayisi) switch { 0 => ZiyaretTuru.Ilk, 1 => ZiyaretTuru.Kontrol, _ => ZiyaretTuru.Rutin };
                // Her 5 hastadan birinin ilk gelişi randevusuz (acil).
                bool randevulu = !(tur == ZiyaretTuru.Ilk && hayvanNo % 5 == 2);
                Ziyaret(k, veri, veri.Hayvanlar[hayvanNo], hayvanNo, tur, gun + Saatler[i], randevulu);
            }
        }

        hayvanlar = veri.Hayvanlar.ToDictionary(h => h.Ad);

        // Bugün sabah tamamlanan aşı ziyareti (Bugünün akışında "Tamamlandı").
        Ziyaret(k, veri, hayvanlar["Gölge"], hayvanSayisi, ZiyaretTuru.Rutin, bugun.AddHours(9).AddMinutes(30), randevulu: true);

        return veri;
    }

    /// <summary>Sahibi ve hayvanı o gün kaydeder, ilk muayenesini ekler.</summary>
    private static void YeniHastaninIlkZiyareti(Katalog k, SonIkiHaftaVerisi veri, YeniKayit y, DateTime gun, DateTime saat)
    {
        var sahip = new Sahip { AdSoyad = y.Sahip, Telefon = y.Telefon, OlusturmaTarihi = gun };
        var hayvan = new Hayvan
        {
            Sahip = sahip, Ad = y.Ad, Tur = y.Tur, Irk = y.Irk, Cinsiyet = y.Cinsiyet, DogumTarihi = gun.AddDays(-y.YasGun), Kilo = y.Kilo,
            OlusturmaTarihi = gun,
        };
        veri.Sahipler.Add(sahip);
        veri.Hayvanlar.Add(hayvan);
        Ziyaret(k, veri, hayvan, y.VakaNo, ZiyaretTuru.Ilk, saat, randevulu: true, ozelVaka: y.OzelVaka);
    }

    /// <summary>Tek bir ziyareti (randevu + muayene + kalemler + fatura, aşıysa aşı kaydı) oluşturur.</summary>
    /// <param name="odemeOrani">Faturanın ödenen kısmı; son 2 haftanın hepsi ödenmiştir (varsayılan 1).</param>
    /// <param name="asiYap">false: rutin ziyarette aşı yapılmaz (hasta aşısını daha önce olmuş).</param>
    private static void Ziyaret(Katalog k, SonIkiHaftaVerisi veri, Hayvan hayvan, int no, ZiyaretTuru tur, DateTime saat, bool randevulu,
                                decimal odemeOrani = 1m, bool asiYap = true, Vaka? ozelVaka = null)
    {
        bool egzotik = hayvan.Tur is not (HayvanTuru.Kedi or HayvanTuru.Kopek);
        var veteriner = egzotik ? k.DrElif : k.DrAhmet;
        var vakalar = hayvan.Tur switch
        {
            HayvanTuru.Kopek => KopekVakalari,
            HayvanTuru.Kedi => KediVakalari,
            HayvanTuru.Kus => KusVakalari,
            _ => KemirgenVeTavsanVakalari,
        };
        var vaka = ozelVaka ?? vakalar[no % vakalar.Length];

        var muayene = new Muayene { Hayvan = hayvan, Veteriner = veteriner, Tarih = saat.AddMinutes(5), Kilo = hayvan.Kilo };

        // Vital değerler türüne göre normal aralıkta; kuş ve kemirgende yalnızca kilo ölçülür.
        int d = (no + saat.Day) % 5;
        (muayene.Ates, muayene.Nabiz, muayene.Solunum) = hayvan.Tur switch
        {
            HayvanTuru.Kopek => (38.4m + d * 0.1m, 84 + d * 6, 20 + d * 2),
            HayvanTuru.Kedi => (38.5m + d * 0.1m, 164 + d * 8, 26 + d * 2),
            HayvanTuru.Tavsan => (38.9m + d * 0.1m, (int?)null, (int?)null),
            _ => ((decimal?)null, (int?)null, (int?)null),
        };

        RandevuTuru randevuTuru = RandevuTuru.Muayene;
        int sure = 30;
        switch (tur)
        {
            case ZiyaretTuru.Ilk:
                muayene.Sikayet = vaka.Sikayet;
                muayene.HekimNotu = vaka.Not;
                muayene.Tani = vaka.Tani;
                muayene.Tedavi = vaka.Tedavi;
                muayene.Sonuc = "5 gün sonra kontrole çağrıldı.";
                muayene.Kalemler.AddRange(vaka.Kalemler(k));
                if (vaka.Ates is { } ates)
                    muayene.Ates = ates;
                break;

            case ZiyaretTuru.Kontrol:
                bool tamIyilesti = no % 3 != 2;
                muayene.Sikayet = vaka.KontrolAdi;
                muayene.HekimNotu = tamIyilesti
                    ? "şikayetler geçmiş, genel durum iyi, iştah normal"
                    : "şikayet azalmış ama tam geçmemiş, tedaviye 5 gün devam";
                muayene.Tani = vaka.Tani + (tamIyilesti ? " — iyileşti" : " — iyileşiyor");
                muayene.Tedavi = tamIyilesti ? "Ek tedavi gerekmedi" : "Mevcut tedaviye 5 gün devam";
                muayene.Sonuc = tamIyilesti ? "Tedavi tamamlandı." : "Telefonla takip edilecek.";
                muayene.Kalemler.Add(Kalem(k.Kontrol));
                break;

            case ZiyaretTuru.Rutin:
                var asi = !asiYap ? null : hayvan.Tur switch
                {
                    HayvanTuru.Kopek => no % 2 == 0 ? k.Kuduz : k.KarmaKopek,
                    HayvanTuru.Kedi => k.KarmaKedi,
                    HayvanTuru.Tavsan => k.Rhd,
                    _ => null,
                };
                muayene.Sikayet = asi is null ? "Genel sağlık kontrolü" : "Aşı ve rutin kontrol";
                muayene.HekimNotu = asi is null ? "genel durum iyi, kilo stabil" : $"genel durum iyi, {asi.Ad} yapıldı";
                muayene.Tani = "Sağlıklı";
                // "Kuduz aşısı uygulandı" ama "Karma aşı (kedi) uygulandı" (adında zaten "aşı" geçiyor).
                muayene.Tedavi = asi is null ? "Tedavi gerekmedi"
                    : asi.Ad.Contains("aşı") ? $"{asi.Ad} uygulandı" : $"{asi.Ad} aşısı uygulandı";
                muayene.Sonuc = asi is null ? "6 ay sonra tekrar kontrol." : "Bir yıl sonra tekrar.";
                muayene.Kalemler.Add(Kalem(k.Kontrol));
                if (asi is not null)
                {
                    muayene.Kalemler.Add(Kalem(k.AsiUygulama));
                    veri.AsiKayitlari.Add(AsiKaydiOlustur(hayvan, asi, veteriner, muayene.Tarih));
                    randevuTuru = RandevuTuru.Asi;
                    sure = 15;
                }
                break;
        }

        if (randevulu)
        {
            muayene.Randevu = new Randevu
            {
                Hayvan = hayvan, Veteriner = veteriner, Tarih = saat, SureDakika = sure, Tur = randevuTuru,
                Neden = muayene.Sikayet, Durum = RandevuDurumu.Tamamlandi,
            };
        }

        muayene.Fatura = FaturaKes(muayene, odemeOrani);
        veri.Muayeneler.Add(muayene);
    }
}
