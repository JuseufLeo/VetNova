using VetNova.Business;
using VetNova.Entities;

namespace VetNova.Tests;

/// <summary>
/// İnternete çıkmayan sahte sağlayıcı: hazır bir cevap döndürür ve gönderilen istemi saklar.
/// Böylece istem içeriği (ör. kişisel bilgi gidiyor mu?) ve cevap okuma internet olmadan test edilir.
/// </summary>
internal class SahteYapayZeka : YapayZekaServisiTemeli
{
    private readonly Func<string> _cevap;

    public SahteYapayZeka(string cevap) : this(() => cevap) { }
    public SahteYapayZeka(Func<string> cevap) { _cevap = cevap; }

    public int CagriSayisi { get; private set; }
    public string SonSistemMesaji { get; private set; } = string.Empty;
    public string SonKullaniciMesaji { get; private set; } = string.Empty;

    public override string SaglayiciAdi => "Sahte";
    public override bool BuBilgisayarda => true;
    protected override string UlasilamadiMesaji => "Sahte sağlayıcıya ulaşılamadı.";

    protected override Task<string> TamamlaAsync(string sistemMesaji, string kullaniciMesaji, bool jsonIste, CancellationToken iptal)
    {
        CagriSayisi++;
        SonSistemMesaji = sistemMesaji;
        SonKullaniciMesaji = kullaniciMesaji;
        return Task.FromResult(_cevap());
    }
}

/// <summary>Testlerde kullanılan Duman ve Mia senaryoları (veritabanı gerekmez).</summary>
internal static class Senaryolar
{
    public const string GecerliCevap = """
        {"tibbiKayit":"Anamnez: 3 gündür topallama.\nBulgular: Diz hassas.\nÖn tanı: Zorlanma.\nTedavi: İstirahat.\nPlan: Kontrol.",
         "sahipMesaji":"Sayın {SAHIP_ADI}, Duman'ın bacağı biraz zorlanmış. {HEKIM_ADI}",
         "uyarilar":["Röntgen düşünülebilir."]}
        """;

    public static readonly Veteriner DrAhmet = new() { AdSoyad = "Ahmet Kaya" };

    public static (Muayene Bugun, List<Muayene> Gecmis) Duman()
    {
        var sahip = new Sahip { AdSoyad = "Can Yıldız", Telefon = "0555 000 20 01", Eposta = "can.yildiz@example.com", Adres = "Lale Sok. No: 5" };
        var duman = new Hayvan
        {
            Id = 1, Sahip = sahip, Ad = "Duman", Tur = HayvanTuru.Kopek, Irk = "Golden Retriever", Cinsiyet = Cinsiyet.Erkek,
            DogumTarihi = new DateTime(2021, 3, 14), Kilo = 32.4m, MikrocipNo = "900123456789001", Kisir = true,
        };
        var eski = new Muayene
        {
            Id = 10, Hayvan = duman, Veteriner = DrAhmet, Tarih = new DateTime(2026, 5, 12, 9, 40, 0),
            Sikayet = "Sol arka bacakta topallama", Tani = "Sol arka bacakta yumuşak doku zorlanması",
            Tedavi = "Karprofen 50 mg 2x1, 5 gün; 1 hafta istirahat", Sonuc = "1 hafta içinde tamamen düzeldi.",
        };
        var bugun = new Muayene
        {
            Id = 20, Hayvan = duman, Veteriner = DrAhmet, Tarih = new DateTime(2026, 11, 29, 10, 40, 0),
            Sikayet = "Sol arka bacakta topallama", HekimNotu = "3 gündür sol arka topallıyor, diz hassas, ateş yok",
            Kilo = 32.4m, Ates = 38.7m,
        };
        return (bugun, [eski]);
    }

    public static Muayene Mia(string hekimNotu, string ilacAdi)
    {
        var mia = new Hayvan { Id = 2, Sahip = new Sahip { AdSoyad = "Zeynep Arslan" }, Ad = "Mia", Tur = HayvanTuru.Kedi, Alerjiler = "Penisilin" };
        var muayene = new Muayene { Id = 30, Hayvan = mia, Veteriner = DrAhmet, Tarih = DateTime.Now, Sikayet = "Kontrol", HekimNotu = hekimNotu };
        muayene.Kalemler.Add(new MuayeneKalemi { Hizmet = new Ilac { Ad = ilacAdi, BirimFiyat = 30 }, Adet = 1 });
        return muayene;
    }
}
