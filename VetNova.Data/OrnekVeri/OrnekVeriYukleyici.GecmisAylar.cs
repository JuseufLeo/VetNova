using VetNova.Entities;

namespace VetNova.Data.OrnekVeri;

/// <summary>
/// Örnek verinin "geçmiş aylar" bölümü: son 2 haftadan önceki 24 haftaya (yaklaşık 5,5 ay) muayene ve fatura dağıtır.
/// İstatistikler ekranındaki dönemler ve önceki dönemle karşılaştırma böylece anlamlı görünür.
///
/// - Ziyaretler yalnızca burada oluşturulan hastalara eklenir; Duman ve Mia senaryolarına, bugünün akışına ve
///   ana ekrandaki haftalık grafiğe dokunulmaz.
/// - Rastgelelik sabit tohumludur: aynı gün yüklenen veri her çalıştırmada aynıdır.
/// - Klinik Pazar kapalıdır; bir hekime aynı saatte ikinci ziyaret yazılmaz.
/// </summary>
public static partial class OrnekVeriYukleyici
{
    private const int GecmisTohumu = 2026;

    /// <summary>"Son 2 hafta" bölümü 13 gün önce başlar; geçmiş aylar ondan bir gün önce biter.</summary>
    private const int GecmisinSonGunu = 14;

    // Haftalık ziyaret sayısı, en eski haftadan yeniye: iner çıkar ama genelde hafif artar (son 2 hafta 26 ve 30).
    private static readonly int[] HaftalikZiyaretSayisi =
        { 19, 21, 20, 22, 17, 15, 16, 18, 21, 23, 22, 24, 20, 19, 21, 18, 23, 25, 24, 26, 22, 25, 23, 24 };

    private static readonly string[] GecmisKopekAdlari =
    [
        "Karabaş", "Tarzan", "Badem", "Barut", "Şila", "Baron", "Hera", "Leo", "Maya", "Thor", "Bella", "Çomar", "Luna",
        "Ares", "Cesur", "Daisy", "Efe", "Gofret", "Hektor", "İncir", "Joy", "Kontes", "Lucky", "Mocha", "Nero", "Oscar",
        "Panço", "Rex", "Simba", "Toprak", "Venüs", "Yaman", "Zeus", "Bal", "Cookie", "Dost",
    ];
    private static readonly string[] GecmisKediAdlari =
    [
        "Minnoş", "Duvak", "Gece", "Pati", "Safir", "Tekila", "Üzüm", "Vişne", "Yumak", "Zilli", "Ayran", "Boğaç", "Cingöz",
        "Dolma", "Elma", "Fesleğen", "Gümüş", "Hurma", "Sakız", "Jülyet", "Köfte", "Leblebi", "Mercimek", "Nohut", "Oreo",
        "Paçoz", "Reçel", "Susam", "Tonton", "Yulaf", "Çilek", "Şans",
    ];
    private static readonly string[] GecmisKusAdlari = ["Cıvıl", "Mavi", "Cennet", "Tüylü", "Kiraz", "Yeşim", "Çiko", "Bulutcan", "Safran"];
    private static readonly string[] GecmisTavsanAdlari = ["Havuç", "Ponpon", "Bıcır", "Yonca", "Tıpış", "Zıpzıp", "Marul"];
    private static readonly string[] GecmisKemirgenAdlari = ["Cips", "Ceviz", "Lokma", "Pıtır", "Çekirdek"];

    private static readonly string[] KopekIrklari = ["Golden Retriever", "Labrador", "Terrier", "Cocker Spaniel", "Melez", "Border Collie", "Husky"];
    private static readonly string[] KediIrklari = ["Tekir", "British Shorthair", "Scottish Fold", "Melez", "Siyam", "Van kedisi"];
    private static readonly string[] KusIrklari = ["Muhabbet kuşu", "Sultan papağanı", "Kanarya"];
    private static readonly string[] TavsanIrklari = ["Hollanda Lop", "Hollanda cüce", "Aslan baş"];
    private static readonly string[] KemirgenIrklari = ["Ginepig", "Suriye hamsteri"];

    // 20 ad ve 17 soyadı aralarında asaldır: sırayla eşleştirilince ilk 340 sahibin adı birbirinden farklı olur.
    private static readonly string[] SahipAdlari =
        ["Ali", "Aslı", "Berk", "Buse", "Cem", "Ceren", "Derya", "Ece", "Fatih", "Gizem", "Halil", "İpek", "Kaan", "Lale", "Murat", "Nur", "Onur", "Pelin", "Sinan", "Tuğba"];
    private static readonly string[] SahipSoyadlari =
        ["Akın", "Bozkurt", "Cengiz", "Duran", "Ergin", "Fidan", "Gürsoy", "Işık", "Karaca", "Kaplan", "Meriç", "Oral", "Özkan", "Sezer", "Taş", "Uçar", "Vural"];

    private static readonly TimeSpan[] GecmisSaatler =
    [
        new(9, 0, 0), new(9, 45, 0), new(10, 30, 0), new(11, 15, 0), new(13, 0, 0), new(13, 45, 0), new(14, 30, 0), new(15, 15, 0), new(16, 0, 0),
    ];

    /// <summary>Geçmiş aylardaki bir hastanın son durumu (sıradaki ziyaretinin ne olacağını belirler).</summary>
    private sealed class GecmisHasta
    {
        public required Hayvan Hayvan { get; init; }
        public int VakaNo { get; set; }
        public DateTime SonZiyaret { get; set; }
        public DateTime? KontrolGunu { get; set; }
        public bool Asilandi { get; set; }
    }

    /// <param name="mevcutlar">Elle yazılmış eski muayeneler; yakın saatlerine ikinci kayıt konmaz.</param>
    private static SonIkiHaftaVerisi GecmisAylariOlustur(Katalog k, DateTime bugun, IReadOnlyCollection<Muayene> mevcutlar)
    {
        var rnd = new Random(GecmisTohumu);
        var veri = new SonIkiHaftaVerisi();
        var ilkGun = bugun.AddDays(-GecmisinSonGunu - HaftalikZiyaretSayisi.Length * 7 + 1);

        var yeniler = new Queue<Hayvan>(GecmisHastalariniOlustur(rnd));
        int toplamZiyaret = HaftalikZiyaretSayisi.Sum();
        var hastalar = new List<GecmisHasta>();
        int vakaNo = 0, ziyaretNo = 0;

        for (int hafta = 0; hafta < HaftalikZiyaretSayisi.Length; hafta++)
        {
            // Haftanın ziyaretleri açık günlere (Pazar hariç) eşit dağıtılır; artan birkaçı rastgele günlere düşer.
            var gunler = Enumerable.Range(0, 7).Select(i => ilkGun.AddDays(hafta * 7 + i)).Where(g => g.DayOfWeek != DayOfWeek.Sunday).ToList();
            var gunluk = gunler.ToDictionary(g => g, _ => HaftalikZiyaretSayisi[hafta] / gunler.Count);
            foreach (var g in gunler.OrderBy(_ => rnd.Next()).Take(HaftalikZiyaretSayisi[hafta] % gunler.Count))
                gunluk[g]++;

            foreach (var gun in gunler)
            {
                var saatler = GecmisSaatler
                    .Where(s => !mevcutlar.Any(m => Math.Abs((m.Tarih - (gun + s)).TotalMinutes) < 45))
                    .OrderBy(_ => rnd.Next()).Take(gunluk[gun]).Order().ToList();
                foreach (var saat in saatler)
                {
                    var tur = ZiyaretTuru.Ilk;
                    // Sıra: kontrol günü gelen hasta, listeye yeni katılan hasta (aylara yayılır), bir süredir gelmeyen hasta.
                    var gelmeyenler = hastalar.Where(h => h.KontrolGunu is null && h.SonZiyaret < gun.AddDays(-12)).ToList();
                    bool yeniHasta = yeniler.Count > 0
                        && (gelmeyenler.Count == 0 || rnd.Next(toplamZiyaret - ziyaretNo) * 10 < yeniler.Count * 16);
                    var hasta = hastalar.Where(h => h.KontrolGunu <= gun && h.SonZiyaret < gun).MinBy(h => h.KontrolGunu);
                    if (hasta is not null)
                    {
                        tur = ZiyaretTuru.Kontrol;
                    }
                    else if (yeniHasta)
                    {
                        hasta = new GecmisHasta { Hayvan = yeniler.Dequeue() };
                        hastalar.Add(hasta);
                        // İlk haftalarda gelenlerin çoğu kliniğin eski hastası, sonra katılanların çoğu yeni kayıttır.
                        TarihleriAyarla(hasta.Hayvan, gun, yeniKayit: rnd.Next(100) < (hafta < 6 ? 20 : 90), rnd);
                        veri.Hayvanlar.Add(hasta.Hayvan);
                        if (!veri.Sahipler.Contains(hasta.Hayvan.Sahip))
                            veri.Sahipler.Add(hasta.Hayvan.Sahip);
                    }
                    else
                    {
                        var adaylar = gelmeyenler.Count > 0 ? gelmeyenler : hastalar.Where(h => h.SonZiyaret < gun).ToList();
                        hasta = adaylar[rnd.Next(adaylar.Count)];
                    }

                    if (tur != ZiyaretTuru.Kontrol)
                    {
                        hasta.VakaNo = vakaNo++;
                        if (rnd.Next(100) < 38)
                            tur = ZiyaretTuru.Rutin;
                    }

                    // Eski faturaların hemen hepsi ödenmiştir; son iki aydan birkaçı kısmen ya da hiç ödenmemiştir.
                    int zar = rnd.Next(100);
                    bool yakin = gun > bugun.AddDays(-60);
                    decimal odeme = yakin ? (zar < 4 ? 0m : zar < 9 ? 0.5m : 1m) : (zar < 1 ? 0.5m : 1m);
                    Ziyaret(k, veri, hasta.Hayvan, hasta.VakaNo, tur, gun + saat, randevulu: rnd.Next(100) >= 15,
                            odemeOrani: odeme, asiYap: !hasta.Asilandi);

                    hasta.Asilandi |= tur == ZiyaretTuru.Rutin;
                    hasta.SonZiyaret = gun;
                    hasta.KontrolGunu = tur == ZiyaretTuru.Ilk && rnd.Next(100) < 60 ? gun.AddDays(5 + rnd.Next(3)) : null;
                    ziyaretNo++;
                }
            }
        }
        return veri;
    }

    /// <summary>
    /// Yeni kayıt, ilk muayenesinin günü kaydedilir; eski hasta aylar önce kayıtlıdır. Böylece kayıt tarihi hiçbir zaman
    /// ilk muayeneden, doğum tarihi kayıttan, sahibin kaydı da hayvanınkinden sonra olmaz.
    /// </summary>
    private static void TarihleriAyarla(Hayvan hayvan, DateTime ilkZiyaret, bool yeniKayit, Random rnd)
    {
        hayvan.OlusturmaTarihi = yeniKayit ? ilkZiyaret : ilkZiyaret.AddDays(-rnd.Next(200, 700));
        hayvan.DogumTarihi = hayvan.OlusturmaTarihi.AddDays(-rnd.Next(90, 2500));
        if (hayvan.Sahip.OlusturmaTarihi > hayvan.OlusturmaTarihi)
            hayvan.Sahip.OlusturmaTarihi = hayvan.OlusturmaTarihi;
    }

    /// <summary>Hastaları ve sahiplerini karışık sırayla oluşturur (tarihleri ilk ziyarette belli olur). Bazı sahiplerin iki hayvanı vardır.</summary>
    private static List<Hayvan> GecmisHastalariniOlustur(Random rnd)
    {
        var tanimlar = new List<(string Ad, HayvanTuru Tur, string Irk, decimal Kilo)>();
        void Ekle(string[] adlar, HayvanTuru tur, string[] irklar, int enAzGram, int enCokGram)
            => tanimlar.AddRange(adlar.Select((ad, i) => (ad, tur, irklar[i % irklar.Length], rnd.Next(enAzGram, enCokGram) / 1000m)));

        Ekle(GecmisKopekAdlari, HayvanTuru.Kopek, KopekIrklari, 9000, 34000);
        Ekle(GecmisKediAdlari, HayvanTuru.Kedi, KediIrklari, 3000, 6000);
        Ekle(GecmisKusAdlari, HayvanTuru.Kus, KusIrklari, 30, 95);
        Ekle(GecmisTavsanAdlari, HayvanTuru.Tavsan, TavsanIrklari, 1100, 2200);
        Ekle(GecmisKemirgenAdlari, HayvanTuru.Kemirgen, KemirgenIrklari, 130, 1000);

        var sonuc = new List<Hayvan>();
        Sahip? sahip = null;
        int sahipNo = 0;
        foreach (var (ad, tur, irk, kilo) in tanimlar.OrderBy(_ => rnd.Next()).ToList())
        {
            if (sahip is null || sonuc.Count % 6 != 5) // Her 6. hayvan bir öncekiyle aynı sahibindir
            {
                sahip = new Sahip
                {
                    AdSoyad = $"{SahipAdlari[sahipNo % SahipAdlari.Length]} {SahipSoyadlari[sahipNo % SahipSoyadlari.Length]}",
                    Telefon = $"0555 000 {40 + sahipNo / 100} {sahipNo % 100:D2}",
                    OlusturmaTarihi = DateTime.MaxValue, // İlk hastasının kayıt tarihine çekilir
                };
                sahipNo++;
            }
            sonuc.Add(new Hayvan
            {
                Sahip = sahip, Ad = ad, Tur = tur, Irk = irk, Kilo = kilo,
                Cinsiyet = rnd.Next(2) == 0 ? Cinsiyet.Disi : Cinsiyet.Erkek, Kisir = rnd.Next(2) == 0,
            });
        }
        return sonuc;
    }
}
