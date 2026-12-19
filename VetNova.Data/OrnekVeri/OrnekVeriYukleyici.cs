using VetNova.Entities;

namespace VetNova.Data.OrnekVeri;

/// <summary>
/// Veritabanı boşsa gerçekçi örnek veri ekler (demo ve test için).
/// Tarihlerin çoğu "bugüne göre" hesaplanır; böylece demo hangi gün yapılırsa yapılsın
/// "Bugünün akışı" ve "Aşısı yaklaşan" ekranları dolu görünür.
/// Kişi bilgileri hayalidir (telefonlar 0555 000..., e-postalar example.com).
/// </summary>
public static partial class OrnekVeriYukleyici
{
    /// <summary>Veri eklendiyse true, veritabanı zaten doluysa false döner.</summary>
    /// <param name="bugunTarihi">Testler "bugün"ü sabitleyebilsin diye (ör. sunum günü); verilmezse gerçek bugün.</param>
    public static bool Yukle(VetNovaDbContext db, DateTime? bugunTarihi = null)
    {
        if (db.Sahipler.Any())
            return false;

        var bugun = (bugunTarihi ?? DateTime.Today).Date;
        using var sabitGun = bugunTarihi is { } gun ? Dogrula.BugunuSabitle(gun) : null;

        // Kayıt tarihleri geçmiş aylara dağıtılır: demo hastalarının çoğu eski, en yenileri Tosbi ve Fındık.
        // Yeni kayıtlar ayın ilk günlerinde de bu ayın içinde kalsın diye gün sayısı ayın gününe göre sınırlanır.
        DateTime AyOnce(int ay) => bugun.AddMonths(-ay);
        DateTime BuAy(int gunOnce) => bugun.AddDays(-Math.Min(gunOnce, bugun.Day - 1));

        // ---------- Veterinerler ----------
        var drAhmet = new Veteriner { AdSoyad = "Ahmet Kaya", Telefon = "0555 000 10 01", Eposta = "ahmet.kaya@vetnova.example.com", Uzmanlik = "Kedi ve köpek, ortopedi", OlusturmaTarihi = AyOnce(30) };
        var drElif = new Veteriner { AdSoyad = "Elif Demir", Telefon = "0555 000 10 02", Eposta = "elif.demir@vetnova.example.com", Uzmanlik = "Egzotik hayvanlar (kuş, kemirgen, sürüngen)", OlusturmaTarihi = AyOnce(24) };

        // ---------- Sahipler ----------
        var can = new Sahip { AdSoyad = "Can Yıldız", Telefon = "0555 000 20 01", Eposta = "can.yildiz@example.com", Adres = "Lale Sok. No: 5", OlusturmaTarihi = AyOnce(20) };
        var zeynep = new Sahip { AdSoyad = "Zeynep Arslan", Telefon = "0555 000 20 02", Eposta = "zeynep.arslan@example.com", Adres = "Menekşe Cad. No: 12/3", OlusturmaTarihi = AyOnce(14) };
        var mehmet = new Sahip { AdSoyad = "Mehmet Öztürk", Telefon = "0555 000 20 03", Adres = "Papatya Sok. No: 8", OlusturmaTarihi = AyOnce(6) };
        var ayse = new Sahip { AdSoyad = "Ayşe Kılıç", Telefon = "0555 000 20 04", Eposta = "ayse.kilic@example.com", OlusturmaTarihi = bugun.AddDays(-10) };
        var burak = new Sahip { AdSoyad = "Burak Şahin", Telefon = "0555 000 20 05", Eposta = "burak.sahin@example.com", Adres = "Gül Sok. No: 21", OlusturmaTarihi = AyOnce(12) };

        // ---------- Hayvanlar (farklı türler) ----------
        var duman = new Hayvan { Sahip = can, Ad = "Duman", Tur = HayvanTuru.Kopek, Irk = "Golden Retriever", Cinsiyet = Cinsiyet.Erkek, DogumTarihi = new DateTime(2021, 3, 14), Kilo = 32.4m, MikrocipNo = "900123456789001", Kisir = true, OlusturmaTarihi = AyOnce(20) };
        var mia = new Hayvan { Sahip = zeynep, Ad = "Mia", Tur = HayvanTuru.Kedi, Irk = "British Shorthair", Cinsiyet = Cinsiyet.Disi, DogumTarihi = new DateTime(2020, 8, 2), Kilo = 4.2m, MikrocipNo = "900123456789002", Kisir = true, Alerjiler = "Penisilin", OlusturmaTarihi = AyOnce(14) };
        var limon = new Hayvan { Sahip = zeynep, Ad = "Limon", Tur = HayvanTuru.Kus, Irk = "Muhabbet kuşu", Cinsiyet = Cinsiyet.Bilinmiyor, DogumTarihi = new DateTime(2024, 4, 10), Kilo = 0.035m, OlusturmaTarihi = AyOnce(8) };
        var pamuk = new Hayvan { Sahip = mehmet, Ad = "Pamuk", Tur = HayvanTuru.Tavsan, Irk = "Hollanda Lop", Cinsiyet = Cinsiyet.Disi, DogumTarihi = new DateTime(2025, 1, 20), Kilo = 1.8m, OlusturmaTarihi = AyOnce(6) };
        var findik = new Hayvan { Sahip = mehmet, Ad = "Fındık", Tur = HayvanTuru.Kemirgen, Irk = "Suriye hamsteri", Cinsiyet = Cinsiyet.Erkek, DogumTarihi = new DateTime(2025, 6, 1), Kilo = 0.12m, OlusturmaTarihi = BuAy(3) };
        var tosbi = new Hayvan { Sahip = ayse, Ad = "Tosbi", Tur = HayvanTuru.Surungen, Irk = "Kırmızı yanaklı su kaplumbağası", Cinsiyet = Cinsiyet.Bilinmiyor, Kilo = 0.65m, OlusturmaTarihi = bugun.AddDays(-10) };
        var karamel = new Hayvan { Sahip = burak, Ad = "Karamel", Tur = HayvanTuru.Kedi, Irk = "Tekir", Cinsiyet = Cinsiyet.Erkek, DogumTarihi = new DateTime(2023, 5, 5), Kilo = 5.1m, OlusturmaTarihi = AyOnce(9) };
        var boncuk = new Hayvan { Sahip = burak, Ad = "Boncuk", Tur = HayvanTuru.Kopek, Irk = "Pomeranian", Cinsiyet = Cinsiyet.Disi, DogumTarihi = new DateTime(2022, 9, 9), Kilo = 3.0m, MikrocipNo = "900123456789008", Kisir = true, OlusturmaTarihi = AyOnce(12) };

        // ---------- Fiyat listesi (İşlem: sabit ücret, İlaç: adet başı) ----------
        var genelMuayene = new Islem { Ad = "Genel muayene", BirimFiyat = 750 };
        var kontrol = new Islem { Ad = "Kontrol muayenesi", BirimFiyat = 400 };
        var asiUygulama = new Islem { Ad = "Aşı uygulama", BirimFiyat = 300 };
        var rontgen = new Islem { Ad = "Röntgen", BirimFiyat = 1200 };
        var kanTahlili = new Islem { Ad = "Kan tahlili", BirimFiyat = 950 };
        var gagaKesimi = new Islem { Ad = "Tırnak / gaga kesimi", BirimFiyat = 250 };
        var pansuman = new Islem { Ad = "Pansuman", BirimFiyat = 350 };
        var kisirlastirma = new Islem { Ad = "Kısırlaştırma operasyonu", BirimFiyat = 6000 };
        var disTorpuleme = new Islem { Ad = "Diş törpüleme (kemirgen/tavşan)", BirimFiyat = 400 };

        var karprofen = new Ilac { Ad = "Karprofen 50 mg tablet", BirimFiyat = 45 };
        var meloksikam = new Ilac { Ad = "Meloksikam süspansiyon", BirimFiyat = 220 };
        // Penisilin grubu antibiyotik: Mia'nın penisilin alerjisiyle çakışma uyarısını göstermek için.
        var amoksisilin = new Ilac { Ad = "Amoksisilin-klavulanat 250 mg tablet", BirimFiyat = 30 };
        var probiyotik = new Ilac { Ad = "Probiyotik macun", BirimFiyat = 180 };
        var aVitamini = new Ilac { Ad = "A vitamini enjeksiyonu", BirimFiyat = 200 };
        var icParazitTablet = new Ilac { Ad = "İç parazit tableti", BirimFiyat = 180 };
        var kulakDamlasi = new Ilac { Ad = "Kulak damlası", BirimFiyat = 260 };
        var gozDamlasi = new Ilac { Ad = "Göz damlası", BirimFiyat = 190 };
        var disParazitDamlasi = new Ilac { Ad = "Dış parazit damlası", BirimFiyat = 340 };

        // ---------- Aşı tanımları ----------
        var kuduz = new Asi { Ad = "Kuduz", TekrarGun = 365 };
        var karmaKopek = new Asi { Ad = "Karma aşı (köpek)", TekrarGun = 365 };
        var karmaKedi = new Asi { Ad = "Karma aşı (kedi)", TekrarGun = 365 };
        var losemi = new Asi { Ad = "Lösemi (FeLV)", TekrarGun = 365 };
        var bronsin = new Asi { Ad = "Bronşin (KC)", TekrarGun = 180 };
        var icParazit = new Asi { Ad = "İç parazit uygulaması", TekrarGun = 90, ParazitUygulamasi = true }; // Aşı değil, ilaç uygulaması
        var rhd = new Asi { Ad = "RHD (tavşan)", TekrarGun = 365 };

        // ---------- Geçmiş randevular ve muayeneler ----------

        // DEMO SENARYOSU: Duman 12.05.2026'da aynı bacakta topallamayla gelmiş, 1 haftada düzelmiş.
        var dumanEskiRandevu = new Randevu { Hayvan = duman, Veteriner = drAhmet, Tarih = new DateTime(2026, 5, 12, 9, 30, 0), Tur = RandevuTuru.Muayene, Neden = "Sol arka bacakta topallama", Durum = RandevuDurumu.Tamamlandi };
        var dumanEskiMuayene = new Muayene
        {
            Hayvan = duman, Veteriner = drAhmet, Randevu = dumanEskiRandevu, Tarih = new DateTime(2026, 5, 12, 9, 40, 0),
            Sikayet = "Sol arka bacakta topallama",
            Kilo = 31.8m, Ates = 38.6m, Nabiz = 92, Solunum = 24,
            HekimNotu = "sol arka topallık 2 gündür, parkta koşarken başlamış. palpasyonda diz çevresi hassas, ateş yok. rtg: kırık yok. karprofen 2x1 5g, 1 hf istirahat",
            Tani = "Sol arka bacakta yumuşak doku zorlanması",
            Tedavi = "Karprofen 50 mg 2x1, 5 gün; 1 hafta istirahat, tasmalı kısa yürüyüşler",
            Sonuc = "1 hafta içinde tamamen düzeldi.",
            Kalemler = { Kalem(genelMuayene), Kalem(rontgen), Kalem(karprofen, 10, "2x1, 5 gün") },
        };
        dumanEskiMuayene.Fatura = FaturaKes(dumanEskiMuayene, odemeOrani: 1m);

        var miaRandevu = new Randevu { Hayvan = mia, Veteriner = drAhmet, Tarih = bugun.AddDays(-40).AddHours(14), Tur = RandevuTuru.Muayene, Neden = "İştahsızlık ve kusma", Durum = RandevuDurumu.Tamamlandi };
        var miaMuayene = new Muayene
        {
            Hayvan = mia, Veteriner = drAhmet, Randevu = miaRandevu, Tarih = bugun.AddDays(-40).AddHours(14).AddMinutes(10),
            Sikayet = "2 gündür iştahsızlık, 3 kez kusma",
            Kilo = 4.0m, Ates = 39.1m, Nabiz = 180, Solunum = 30,
            HekimNotu = "2 gün iştahsız, kusma x3, karın palpasyonu hafif hassas, kan tahlili alındı, penisilin alerjisi var dikkat! probiyotik + diyet mama",
            Tani = "Akut gastrit",
            Tedavi = "Probiyotik macun 1x1, 7 gün; hassas mide diyet maması",
            Sonuc = "Kontrole çağrıldı.",
            Kalemler = { Kalem(genelMuayene), Kalem(kanTahlili), Kalem(probiyotik, 1, "1x1, 7 gün") },
        };
        miaMuayene.Fatura = FaturaKes(miaMuayene, odemeOrani: 0.5m); // Kısmen ödendi: "Bekleyen ödeme" kartı için.

        // DEMO: Mia'nın daha eski iki ziyareti. Biri yine kusma/mide şikayeti: bugünkü muayenede
        // "tekrarlayan şikayet" uyarısı (40 gün ve ~5 ay önce) kesin çıksın.
        var miaKusmaRandevu = new Randevu { Hayvan = mia, Veteriner = drAhmet, Tarih = bugun.AddDays(-150).AddHours(10), Tur = RandevuTuru.Muayene, Neden = "Kusma ve mide hassasiyeti", Durum = RandevuDurumu.Tamamlandi };
        var miaKusmaMuayene = new Muayene
        {
            Hayvan = mia, Veteriner = drAhmet, Randevu = miaKusmaRandevu, Tarih = bugun.AddDays(-150).AddHours(10).AddMinutes(5),
            Sikayet = "Kusma ve mide hassasiyeti",
            Kilo = 4.3m, Ates = 38.7m, Nabiz = 170, Solunum = 28,
            HekimNotu = "son 1 hafta 4-5 kez kusma, mama sonrası. karın palpasyonda mide bölgesi hafif hassas. ateş yok. mama değişimi önerildi",
            Tani = "Hafif gastrit (beslenme kaynaklı)",
            Tedavi = "Probiyotik macun 1x1, 5 gün; az ve sık besleme, hassas mide maması",
            Sonuc = "10 günde düzeldi.",
            Kalemler = { Kalem(genelMuayene), Kalem(probiyotik, 1, "1x1, 5 gün") },
        };
        miaKusmaMuayene.Fatura = FaturaKes(miaKusmaMuayene, odemeOrani: 1m);

        var miaKontrolRandevu = new Randevu { Hayvan = mia, Veteriner = drAhmet, Tarih = bugun.AddDays(-260).AddHours(15), Tur = RandevuTuru.Muayene, Neden = "Yıllık genel kontrol", Durum = RandevuDurumu.Tamamlandi };
        var miaKontrolMuayene = new Muayene
        {
            Hayvan = mia, Veteriner = drAhmet, Randevu = miaKontrolRandevu, Tarih = bugun.AddDays(-260).AddHours(15).AddMinutes(5),
            Sikayet = "Yıllık genel kontrol",
            Kilo = 4.4m, Ates = 38.5m, Nabiz = 168, Solunum = 26,
            HekimNotu = "genel durum iyi, dişlerde hafif taş, kalp-akciğer normal. kilo ideal",
            Tani = "Sağlıklı",
            Tedavi = "Tedavi gerekmedi; diş bakımı önerildi",
            Sonuc = "6 ay sonra kontrol.",
            Kalemler = { Kalem(kontrol) },
        };
        miaKontrolMuayene.Fatura = FaturaKes(miaKontrolMuayene, odemeOrani: 1m);

        var pamukRandevu = new Randevu { Hayvan = pamuk, Veteriner = drElif, Tarih = bugun.AddDays(-60).AddHours(11), Tur = RandevuTuru.Asi, Neden = "RHD aşısı ve genel kontrol", Durum = RandevuDurumu.Tamamlandi };
        var pamukMuayene = new Muayene
        {
            Hayvan = pamuk, Veteriner = drElif, Randevu = pamukRandevu, Tarih = bugun.AddDays(-60).AddHours(11).AddMinutes(5),
            Sikayet = "Aşı ve rutin kontrol",
            Kilo = 1.7m, Ates = 39.0m,
            HekimNotu = "genel durum iyi, dişler normal, RHD yapıldı",
            Tani = "Sağlıklı", Tedavi = "RHD aşısı uygulandı", Sonuc = "Bir yıl sonra tekrar.",
            Kalemler = { Kalem(kontrol), Kalem(asiUygulama) },
        };
        pamukMuayene.Fatura = FaturaKes(pamukMuayene, odemeOrani: 1m);

        // Randevusuz (acil) muayeneler: RandevuId boş.
        var limonMuayene = new Muayene
        {
            Hayvan = limon, Veteriner = drElif, Tarih = bugun.AddDays(-20).AddHours(16),
            Sikayet = "Gaga uzamış, yem yemekte zorlanıyor",
            Kilo = 0.034m,
            HekimNotu = "üst gaga uzamış, törpülendi, kafes için mineral taşı önerildi",
            Tani = "Gaga uzaması", Tedavi = "Gaga törpüleme", Sonuc = "Rahat yemeye başladı.",
            Kalemler = { Kalem(genelMuayene), Kalem(gagaKesimi) },
        };
        limonMuayene.Fatura = FaturaKes(limonMuayene, odemeOrani: 0m); // Ödenmedi.

        var tosbiMuayene = new Muayene
        {
            Hayvan = tosbi, Veteriner = drElif, Tarih = bugun.AddDays(-10).AddHours(15),
            Sikayet = "Gözlerde şişlik, 1 haftadır yem yemiyor",
            Kilo = 0.63m, // Sürüngen: ateş ölçülmedi, alan boş bırakıldı.
            HekimNotu = "iki gözde ödem, iştahsız, beslenme sadece kuru yem, UVB lamba yok. A vit enj yapıldı, lamba önerildi",
            Tani = "A vitamini eksikliği şüphesi",
            Tedavi = "A vitamini enjeksiyonu; UVB lamba ve çeşitli beslenme önerildi",
            Kalemler = { Kalem(genelMuayene), Kalem(aVitamini) },
        };
        tosbiMuayene.Fatura = FaturaKes(tosbiMuayene, odemeOrani: 0m);

        // ---------- Son 2 hafta: ek hastalar ve günde 3-6 muayene (ayrı dosyada) ----------
        var katalog = new Katalog(drAhmet, drElif, genelMuayene, kontrol, asiUygulama, kanTahlili, pansuman, gagaKesimi, disTorpuleme,
                                  meloksikam, probiyotik, kulakDamlasi, gozDamlasi, disParazitDamlasi, kuduz, karmaKopek, karmaKedi, rhd);
        var sonIkiHafta = SonIkiHaftayiOlustur(katalog, bugun, out var ekHayvanlar);

        // ---------- Ondan önceki 24 hafta: istatistikler için geçmiş muayene ve faturalar (ayrı dosyada) ----------
        var gecmisAylar = GecmisAylariOlustur(katalog, bugun,
            [dumanEskiMuayene, miaMuayene, miaKusmaMuayene, miaKontrolMuayene, pamukMuayene, limonMuayene]);

        // ---------- Bugünün akışı (8 randevu: 2 tamamlandı, 1 muayenede, 1 geldi, 3 bekliyor, 1 iptal) ----------
        // 09:30 Gölge'nin tamamlanan aşı ziyareti SonIkiHaftayiOlustur içinde eklenir.
        var boncukRandevu = new Randevu { Hayvan = boncuk, Veteriner = drAhmet, Tarih = bugun.AddHours(9), Tur = RandevuTuru.Muayene, Neden = "Kulak kaşıntısı kontrolü", Durum = RandevuDurumu.Tamamlandi };
        var boncukMuayene = new Muayene
        {
            Hayvan = boncuk, Veteriner = drAhmet, Randevu = boncukRandevu, Tarih = bugun.AddHours(9).AddMinutes(5),
            Sikayet = "Kulak kaşıntısı kontrolü",
            Kilo = 3.0m, Ates = 38.7m, Nabiz = 110, Solunum = 26,
            HekimNotu = "kulaklar temiz, kızarıklık geçmiş",
            Tani = "Otitis externa — iyileşmiş", Sonuc = "Tedavi tamamlandı.",
            Kalemler = { Kalem(kontrol) },
        };
        boncukMuayene.Fatura = FaturaKes(boncukMuayene, odemeOrani: 1m);

        var randevular = new List<Randevu>
        {
            // DEMO: Duman bugün yine sol arka bacakta topallamayla geldi (sıradaki hasta).
            new() { Hayvan = duman, Veteriner = drAhmet, Tarih = bugun.AddHours(10).AddMinutes(30), Tur = RandevuTuru.Muayene, Neden = "Sol arka bacakta topallama", Durum = RandevuDurumu.Geldi },
            new() { Hayvan = ekHayvanlar["Kuki"], Veteriner = drElif, Tarih = bugun.AddHours(10), Tur = RandevuTuru.Muayene, Neden = "Kanat altında şişlik", Durum = RandevuDurumu.Muayenede },
            new() { Hayvan = mia, Veteriner = drAhmet, Tarih = bugun.AddHours(11).AddMinutes(30), Tur = RandevuTuru.Muayene, Neden = "Yine kusuyor, gastrit kontrolü" },
            new() { Hayvan = ekHayvanlar["Zorro"], Veteriner = drAhmet, Tarih = bugun.AddHours(13), Tur = RandevuTuru.Muayene, Neden = "Kulak kontrolü", Durum = RandevuDurumu.Iptal },
            new() { Hayvan = findik, Veteriner = drElif, Tarih = bugun.AddHours(14), Tur = RandevuTuru.Muayene, Neden = "Tüy dökülmesi" },
            new() { Hayvan = karamel, Veteriner = drAhmet, Tarih = bugun.AddHours(15).AddMinutes(30), SureDakika = 90, Tur = RandevuTuru.Operasyon, Neden = "Kısırlaştırma" },

            // Önümüzdeki günler (takvim ekranı için)
            new() { Hayvan = tosbi, Veteriner = drElif, Tarih = bugun.AddDays(1).AddHours(10), Tur = RandevuTuru.Muayene, Neden = "Göz şişliği kontrolü" },
            new() { Hayvan = duman, Veteriner = drAhmet, Tarih = bugun.AddDays(2).AddHours(11), SureDakika = 15, Tur = RandevuTuru.Asi, Neden = "Kuduz aşısı" },
            new() { Hayvan = limon, Veteriner = drElif, Tarih = bugun.AddDays(3).AddHours(14).AddMinutes(30), Tur = RandevuTuru.Muayene, Neden = "Gaga kontrolü" },
            new() { Hayvan = boncuk, Veteriner = drAhmet, Tarih = bugun.AddDays(4).AddHours(9).AddMinutes(30), SureDakika = 15, Tur = RandevuTuru.Asi, Neden = "Kuduz aşısı" },

            // Dün iptal edilmiş bir randevu
            new() { Hayvan = findik, Veteriner = drElif, Tarih = bugun.AddDays(-1).AddHours(13), Tur = RandevuTuru.Muayene, Neden = "Tırnak kesimi", Durum = RandevuDurumu.Iptal },
        };

        // Önümüzdeki 14 gün: günde 3-5 randevu (ayrı dosyada). Demo hayvanları (Duman, Mia, Boncuk) karışmasın diye havuz dışında.
        var gelecekHavuzu = new List<Hayvan> { limon, pamuk, findik, tosbi, karamel };
        gelecekHavuzu.AddRange(sonIkiHafta.Hayvanlar.Where(h => h.OlusturmaTarihi < bugun.AddDays(-14))); // Yeni kayıtlar hariç
        var gelecekler = randevular.Where(r => r.Tarih.Date > bugun).ToList();
        randevular.AddRange(GelecekIkiHaftayiOlustur(gelecekHavuzu, drAhmet, drElif, bugun, gelecekler));

        // ---------- Aşı kayıtları (toplam 5 gecikmiş, 8 yaklaşan; demo hastaları dışındakiler ayrı hasta ve sahiplerde) ----------
        var asiKayitlari = new List<AsiKaydi>
        {
            AsiKaydiOlustur(duman, kuduz, drAhmet, bugun.AddDays(-350)),       // 15 gün sonra: yaklaşıyor
            AsiKaydiOlustur(duman, karmaKopek, drAhmet, bugun.AddDays(-200)),
            AsiKaydiOlustur(mia, karmaKedi, drAhmet, bugun.AddDays(-370)),     // 5 gün geçti: gecikmiş
            AsiKaydiOlustur(mia, icParazit, drAhmet, bugun.AddDays(-80)),      // 10 gün sonra: yaklaşıyor
            AsiKaydiOlustur(karamel, kuduz, drAhmet, bugun.AddDays(-30)),
            AsiKaydiOlustur(boncuk, kuduz, drAhmet, bugun.AddDays(-340)),      // 25 gün sonra: yaklaşıyor
            AsiKaydiOlustur(boncuk, bronsin, drAhmet, bugun.AddDays(-100)),
            AsiKaydiOlustur(pamuk, rhd, drElif, pamukMuayene.Tarih),

            // Gecikmiş (Mia ile birlikte 5). Uygulama günü, hastanın klinikteki kayıt tarihinden sonradır.
            AsiKaydiOlustur(ekHayvanlar["Max"], kuduz, drAhmet, bugun.AddDays(-395)),        // 30 gün geçti
            AsiKaydiOlustur(ekHayvanlar["Bulut"], karmaKedi, drAhmet, bugun.AddDays(-383)),  // 18 gün geçti
            AsiKaydiOlustur(ekHayvanlar["Çakıl"], bronsin, drAhmet, bugun.AddDays(-188)),    // 8 gün geçti
            AsiKaydiOlustur(ekHayvanlar["Tarçın"], icParazit, drAhmet, bugun.AddDays(-93)),  // 3 gün geçti

            // Yaklaşan (Duman, Mia ve Boncuk ile birlikte 8)
            AsiKaydiOlustur(ekHayvanlar["Pofuduk"], icParazit, drElif, bugun.AddDays(-86)),  // 4 gün sonra
            AsiKaydiOlustur(ekHayvanlar["Rocky"], kuduz, drAhmet, bugun.AddDays(-358)),      // 7 gün sonra
            AsiKaydiOlustur(ekHayvanlar["Prenses"], karmaKedi, drAhmet, bugun.AddDays(-352)), // 13 gün sonra
            AsiKaydiOlustur(ekHayvanlar["Odin"], karmaKopek, drAhmet, bugun.AddDays(-345)),  // 20 gün sonra
            AsiKaydiOlustur(ekHayvanlar["Fıstık"], kuduz, drAhmet, bugun.AddDays(-337)),     // 28 gün sonra
        };

        // ---------- Kaydet ----------
        db.Veterinerler.AddRange(drAhmet, drElif);
        db.Sahipler.AddRange(can, zeynep, mehmet, ayse, burak);
        db.Sahipler.AddRange(sonIkiHafta.Sahipler);
        db.Sahipler.AddRange(gecmisAylar.Sahipler);
        db.Hayvanlar.AddRange(duman, mia, limon, pamuk, findik, tosbi, karamel, boncuk);
        db.Hayvanlar.AddRange(sonIkiHafta.Hayvanlar);
        db.Hayvanlar.AddRange(gecmisAylar.Hayvanlar);
        db.Hizmetler.AddRange(genelMuayene, kontrol, asiUygulama, rontgen, kanTahlili, gagaKesimi, pansuman, kisirlastirma, disTorpuleme,
                              karprofen, meloksikam, amoksisilin, probiyotik, aVitamini, icParazitTablet, kulakDamlasi, gozDamlasi, disParazitDamlasi);
        db.Asilar.AddRange(kuduz, karmaKopek, karmaKedi, losemi, bronsin, icParazit, rhd);
        Muayene[] elleYazilanlar = [dumanEskiMuayene, miaMuayene, miaKusmaMuayene, miaKontrolMuayene, pamukMuayene, limonMuayene, tosbiMuayene, boncukMuayene];
        List<Muayene> muayeneler = [.. elleYazilanlar, .. sonIkiHafta.Muayeneler, .. gecmisAylar.Muayeneler];
        // Fatura numarası veritabanına ekleniş sırasıyla verilir. Faturalar bu yüzden muayenelerden ayrılır ve en sonda,
        // kesim tarihine göre eskiden yeniye eklenir; yoksa bugünkü fatura aylar öncekinden küçük numara alabilir.
        // (Birlikte eklenince EF Core randevusuz muayeneleri ve onların faturalarını öne alıyor, sıra bozuluyor.)
        var faturalar = muayeneler.Select(m => m.Fatura!).OrderBy(f => f.Tarih).ToList();
        muayeneler.ForEach(m => m.Fatura = null);
        db.Muayeneler.AddRange(muayeneler);
        db.Randevular.AddRange(randevular);
        db.AsiKayitlari.AddRange(asiKayitlari);
        db.AsiKayitlari.AddRange(sonIkiHafta.AsiKayitlari);
        db.AsiKayitlari.AddRange(gecmisAylar.AsiKayitlari);

        // Boncuk'un yaklaşan kuduz aşısı için 2 gün önce hatırlatma hazırlanmış (hatırlatma geçmişi örneği).
        db.Hatirlatmalar.Add(new Hatirlatma
        {
            Sahip = burak,
            HazirlanmaTarihi = bugun.AddDays(-2).AddHours(10),
            YapayZekaIleHazirlandi = false,
            Metin = "Sayın Burak Şahin,\n\nBoncuk'un kuduz aşısının zamanı yaklaşıyor. Uygun olduğunuz bir gün için " +
                    "kliniğimizden randevu almanızı rica ederiz.\n\nSağlıklı günler dileriz,\nVetNova Veteriner Kliniği",
            AsiKayitlari = { asiKayitlari.First(a => a.Hayvan == boncuk && a.Asi == kuduz) },
        });

        // İki kayıt tek işlemde (transaction): yarıda kalırsa hiçbiri kalmaz, sonraki açılışta baştan denenir.
        using var islem = db.Database.BeginTransaction();
        db.SaveChanges();
        db.Faturalar.AddRange(faturalar);
        db.SaveChanges();
        islem.Commit();
        return true;
    }

    /// <summary>Kalemin fiyatını hizmetin kendi kuralıyla (İlaç: adetle çarpar, İşlem: sabit) hesaplar.</summary>
    private static MuayeneKalemi Kalem(Hizmet hizmet, int adet = 1, string? doz = null)
    {
        var kalem = new MuayeneKalemi { Hizmet = hizmet, Adet = adet, Doz = doz };
        kalem.FiyatiHesapla();
        return kalem;
    }

    /// <summary>Muayene için fatura keser; odemeOrani 1 = tamamı, 0,5 = yarısı, 0 = hiç ödenmedi.</summary>
    private static Fatura FaturaKes(Muayene muayene, decimal odemeOrani)
    {
        var fatura = new Fatura { Muayene = muayene, Tarih = muayene.Tarih, Toplam = muayene.ToplamTutar() };
        var odeme = Math.Round(fatura.Toplam * odemeOrani, 2);
        if (odeme > 0)
            fatura.OdemeAl(odeme);
        return fatura;
    }

    private static AsiKaydi AsiKaydiOlustur(Hayvan hayvan, Asi asi, Veteriner veteriner, DateTime uygulamaTarihi)
    {
        var kayit = new AsiKaydi { Hayvan = hayvan, Asi = asi, Veteriner = veteriner, UygulamaTarihi = uygulamaTarihi };
        kayit.SonrakiTarihiHesapla();
        return kayit;
    }
}
