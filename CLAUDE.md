# VetNova — Proje Rehberi (Claude Code için)

Bu dosya, VetNova projesinde çalışan Claude Code'un okuması için hazırlandı. Projenin ne olduğunu, hangi kararların verildiğini ve nasıl ilerleneceğini anlatır. Bir karar burada yazıyorsa, kullanıcı aksini söylemedikçe ona uy.

## 1. Kullanıcı ve çalışma şekli

- Kullanıcı ürün yöneticisi rolünde. Kodu ve teknik kararları Claude yazar ve verir; kullanıcı yön verir ve onaylar.
- Her zaman **Türkçe** ve **sade dille** anlat. Teknik terim kullanırsan bir cümleyle ne olduğunu açıkla.
- **Adım adım ilerle.** Her aşamanın sonunda ne yaptığını kısaca söyle ve bir sonrakine geçmeden onay iste.
- Kullanıcı canlı demoda kodu hocaya anlatacak. Bu yüzden önemli her kararın "neden böyle" açıklamasını kısa ve sade şekilde ver.

## 2. Proje nedir?

**VetNova**: Yapay zeka destekli veteriner klinik yönetim sistemi. Her tür hayvan için (kedi, köpek, kuş, tavşan vb.) çalışır.

Ders: Nesne Tabanlı Programlama (YMH219), dönem projesi. Bireysel proje.

### Föyün zorunlu şartları
| Konu | Şart |
|---|---|
| IDE / Dil | Visual Studio + C#, Windows Forms masaüstü uygulaması |
| Arayüz | DevExpress bileşenleri (sadece standart WinForms kontrolleri yetmez) |
| Veritabanı | Access hariç herhangi biri. Seçimimiz: **SQL Server Express LocalDB** + **Entity Framework Core** |
| Sürüm kontrolü | GitHub zorunlu. Düzenli, anlamlı, zamana yayılmış commit geçmişi. Tek seferde yükleme kabul edilmez |
| README | Proje tanıtımı, kurulum/çalıştırma adımları, kullanılan teknolojiler |
| Yapay zeka | Zorunlu (+10 bonus puan) |
| Gizli bilgiler | API anahtarı, bağlantı dizesi, parola **asla** repoya yüklenmez |
| Asgari işlevler | CRUD, birbirine bağlı birden fazla tablo, düzenli DevExpress arayüzü, anlaşılır hata mesajları, (isteğe bağlı) rapor/dışa aktarma |

### Puanlama
Uygulama çalışıyor ve eksiksiz 25 · OOP ve kod kalitesi 20 · Veritabanı 15 · DevExpress arayüzü 10 · GitHub kullanımı 10 · Rapor 10 · Sunum 10 · Yapay zeka +10

### Gösterilmesi gereken OOP kavramları
Sınıflar ve nesneler, kapsülleme (property + doğrulama), kalıtım ve çok biçimlilik, interface ve/veya abstract class, koleksiyonlar (List, Dictionary) ve generic yapılar, try/catch ile hata yönetimi, katmanlı mimari (tavsiye).

## 3. Ortam

- Bilgisayar: Windows. Proje klasörü: `C:\Projeler\VetNova` (OneDrive dışında, yolda boşluk ve Türkçe karakter yok).
- Visual Studio Community 2026 (Insiders sürümü). İş yükleri kurulu: **.NET masaüstü geliştirme**, **Veri depolama ve işleme**.
- .NET 10 çalışma zamanı kurulu.
- Veritabanı: **SQL Server Express 2025 LocalDB** kurulu. Bağlantı: `(localdb)\MSSQLLocalDB`, veritabanı adı `VetNovaDb`.
- GitHub deposu: https://github.com/JuseufLeo/VetNova (**herkese açık**; anahtar veya kişisel bilgi commit'leme).
- **Uygulamayı test etme kuralları:**
  - Uygulamayı `dotnet run` ile ya da Claude'un kendi ortamından başlatma. Her zaman masaüstündeki **VetNova** kısayolunu (demo verisi için **VetNova - Demo verisini yenile** kısayolunu) Gezgin üzerinden aç: `explorer.exe "%USERPROFILE%\Desktop\VetNova.lnk"`.
  - `dotnet test` çalıştırmadan önce VetNova'yı kapat ve iki LocalDB'yi de durdur.
  - Her işin sonunda **iki LocalDB'yi de durdur**: Claude'un kendi ortamındaki (`sqllocaldb stop MSSQLLocalDB -k`) ve kullanıcının ortamındaki (aynı komutu içeren geçici bir `.bat` dosyasını `explorer.exe` ile açarak). Durdurmadan önce açık VetNova penceresini kapat.
  - Neden: Claude masaüstü uygulaması ayrı bir LocalDB kaydı (ayrı `MSSQLLocalDB` örneği) kullanır. İki örnek aynı `VetNovaDb.mdf` dosyasını açarsa biri dosyayı kilitler ve diğeri "Veritabanına bağlanılamadı" hatası verir.
- **DevExpress 26.1.7 kurulu** (deneme sürümü, 30 gün; paketler 16.12.2026'da eklendi). Paketler yalnızca `VetNova.UI` projesinde, NuGet'ten iner. Deneme sürümü olduğu için açılışta deneme penceresi, PDF'in altında kırmızı deneme yazısı çıkabilir; bunlar hata değildir.
- **Ayar dosyası:** `VetNova.UI/appsettings.Local.json` (örneği `appsettings.example.json`). Bağlantı dizesi, klinik bilgisi ve yapay zeka ayarları buradadır. Dosya yoksa uygulama açılışta ne yapılacağını söyleyip kapanır.
- **Demo verisi:** `DemoYenile.bat` Release derler ve veritabanını silip bugüne göre yeniden kurar (önce onay sorar). Demo günü adımları: `docs/demo-gunu.md`.
- **Kurulum dosyası:** `kurulum/SetupOlustur.ps1` uygulamayı .NET'i içinde yayınlar, `AnahtarTara.ps1` ile anahtar arar ve `VetNova.iss` (Inno Setup) ile `kurulum/cikti/VetNova-Setup-1.0.0.exe` üretir. `setup.exe` GitHub'a (Releases dahil) yüklenmez.
  - Kurulan sürümün ayarı `kurulum/appsettings.Kurulum.json`'dur: anahtarsız, ayrı veritabanı (`%LOCALAPPDATA%\VetNova\Veritabani\VetNovaKurulu.mdf`). Aynı bilgisayarda iki sürüm varsa yalnızca `gunun-ozeti.json` ve hata günlüğü ortaktır.
  - DevExpress deneme lisansı yeniden dağıtımı yasaklar (derlemedeki DX1000 uyarısı).
- Kullanıcıya gösterilen hataların teknik ayrıntısı `%LOCALAPPDATA%\VetNova\hata-gunlugu.txt` dosyasına yazılır.

## 4. Mimari

Tek çözüm, 5 proje (4 katman + testler):

```
VetNova.sln
├── VetNova.Entities   → Varlık sınıfları (Sahip, Hayvan, Muayene...). Hiçbir projeye bağımlı değil
├── VetNova.Data       → EF Core DbContext, Repository, migration'lar, örnek veri. Entities'e bağlı
├── VetNova.Business   → Servisler, iş kuralları, akıllı arama, yapay zeka. Data ve Entities'e bağlı
├── VetNova.UI         → WinForms + DevExpress ekranları, formlar, PDF raporu. Business ve Entities'e bağlı
└── VetNova.Tests      → xUnit testleri. Dört projeye de bağlı
```

Kural: Arayüz veritabanına doğrudan erişmez, her zaman Business katmanından geçer.

Hedef çatı: `net10.0` (UI ve Tests için `net10.0-windows`). EF Core 10 paketleri.

Testler gerçek yapay zekaya bağlanmaz (`SahteYapayZeka`) ve ayrı test veritabanları kullanır. "Bugün"e bağlı metotlar tarihi parametre olarak alır; yeni kural yazarken de böyle yap ki test edilebilsin.

## 5. Veritabanı (11 ana tablo + 1 bağlantı tablosu)

Her ana tabloda `Id` ve `OlusturmaTarihi` vardır (`BaseEntity`).

| Tablo | Diğer alanlar | Not |
|---|---|---|
| Sahipler | AdSoyad, Telefon, Eposta, Adres | |
| Hayvanlar | SahipId (FK), Ad, Tur, Irk, Cinsiyet, DogumTarihi, Kilo, MikrocipNo, Kisir, Alerjiler | Tur enum: Kedi, Köpek, Kuş, Tavşan, Kemirgen, Sürüngen, Balık, Diğer. Sayısal değerleri değiştirme |
| Veterinerler | AdSoyad, Telefon, Eposta, Uzmanlik | |
| Randevular | HayvanId (FK), VeterinerId (FK), Tarih, SureDakika, Tur, Neden, Durum | Tur: Muayene/Aşı/Operasyon. Durum: Bekliyor/Geldi/Muayenede/Tamamlandı/İptal |
| Muayeneler | HayvanId (FK), VeterinerId (FK), RandevuId (FK, null olabilir), Tarih, Sikayet, Kilo, Ates, Nabiz, Solunum, HekimNotu, Tani, Tedavi, Sonuc, YzTibbiKayit, YzSahipMesaji | Projenin kalbi. Randevusuz (acil) muayene olabilir |
| MuayeneKalemleri | MuayeneId (FK), HizmetId (FK), Doz, Adet, Fiyat | Muayenede yapılan işlem/verilen ilaç |
| Hizmetler | Ad, Tur (İlaç/İşlem), BirimFiyat | Fiyat listesi. EF Core TPH kalıtımı: Hizmet → Ilac, Islem |
| Asilar | Ad, TekrarGun, ParazitUygulamasi | Örn. Kuduz 365 gün. Parazit uygulaması mesajlarda "aşı" değil "uygulama" diye geçer |
| AsiKayitlari | HayvanId (FK), AsiId (FK), VeterinerId (FK), UygulamaTarihi, SonrakiTarih | Geciken/yaklaşan aşılar buradan |
| Faturalar | MuayeneId (FK), Tarih, Toplam, Odenen, Durum | Muayene başına en fazla 1 fatura. Fatura no `VN-yıl-000123` biçiminde Id'den üretilir, saklanmaz |
| Hatirlatmalar | SahipId (FK), HazirlanmaTarihi, Metin, YapayZekaIleHazirlandi | Onaylanan aşı hatırlatma metinleri |
| HatirlatmaAsiKayitlari | HatirlatmaId (FK), AsiKaydiId (FK) | Bağlantı tablosu (N–N), ayrı sınıfı yok |

İlişkiler: Sahip 1–N Hayvan · Sahip 1–N Hatırlatma · Hayvan 1–N Randevu/Muayene/AşıKaydı · Veteriner 1–N Randevu/Muayene/AşıKaydı · Randevu 0..1–0..1 Muayene · Muayene 1–N MuayeneKalemi · Hizmet 1–N MuayeneKalemi · Aşı 1–N AşıKaydı · Muayene 1–0..1 Fatura · Hatırlatma N–N AşıKaydı.

- Şema değişikliği her zaman yeni bir migration ile yapılır; uygulama açılışta eksik migration'ları uygular. Eski migration'ları değiştirme.
- Fatura numaraları atlamasın diye `IDENTITY_CACHE` bir migration ile kapatıldı.

Örnek veri (`OrnekVeriYukleyici`) veritabanı boşsa yüklenir ve tarihlerin çoğu bugüne göre hesaplanır: 2 hekim, farklı türlerde hastalar, geçmiş aylar, son 2 hafta ve önümüzdeki 2 hafta. Kişiler hayalidir. Demo senaryosu: **Duman** (Golden Retriever, sahibi Can Yıldız) bugün sol arka bacakta topallamayla geliyor; 12.05.2026'da da aynı bacakta topallama kaydı var (Karprofen 5 gün, istirahat, 1 haftada düzeldi). Yeni örnek veri eklerken bu senaryoyu bozma.

## 6. Sınıf yapısı ve OOP

- `BaseEntity` (abstract): Id, OlusturmaTarihi. Tüm varlıklar bundan türer.
- `Kisi` (abstract) : BaseEntity → AdSoyad, Telefon, Eposta, abstract `GosterimAdi()`.
  - `Sahip : Kisi` → `GosterimAdi()` "Zeynep Arslan"; `List<Hayvan> Hayvanlar`
  - `Veteriner : Kisi` → `GosterimAdi()` "Dr. Ahmet Kaya"
- `Hayvan` → Kilo property'si kapsüllü (private alan + doğrulama: 0 veya negatifse istisna), `Yas()` metodu, `List<Muayene> Muayeneler`.
- `Muayene` → `List<MuayeneKalemi> Kalemler`, `ToplamTutar()`.
- `Fatura` → `Odenen` dışarıdan değiştirilemez, yalnızca `OdemeAl(tutar)` ile artar; `Durum` ödenene göre kendiliğinden belirlenir.
- `Hizmet` (abstract) → abstract `FiyatHesapla(adet)`; `Ilac` adetle çarpar, `Islem` sabit fiyat döner (çok biçimlilik).
- `IRepository<T>` (generic interface): Ekle, Guncelle, Sil, GetirId, Listele, VarMi. `Repository<T>` uygular.
- `ServisTemeli` (abstract): her işlem için kısa ömürlü bağlantı açar, teknik hataları Türkçe mesaja çevirir. `BaseServis<T>` (generic, abstract) : ServisTemeli → ortak CRUD; alt sınıflar yalnızca kendi kurallarını ekler.
  - `BaseServis<T>`'den türeyenler: `SahipServisi`, `HayvanServisi`, `VeterinerServisi`, `HizmetServisi`, `RandevuServisi`, `MuayeneServisi`, `AsiServisi`, `FaturaServisi`.
  - Doğrudan `ServisTemeli`'nden türeyenler: `OzetServisi` (ana ekran), `IstatistikServisi`, `AsiHatirlatmaServisi`, `AramaServisi` (yalnızca okur).
- **Ortak kurallar tek yerde** (`VetNova.Business/Kurallar`); ekranda veya başka serviste yeniden yazma:
  - `AsiDurumKurali`: Gecikti / Yaklaşıyor (30 gün içinde) / Güncel. Her hayvan + aşı çifti için yalnızca en son kayıt sayılır.
  - `DonemKurali`: istatistik dönemleri ve karşılaştırılan önceki dönem. Dönem başlangıcı Faturalar ekranının filtresiyle aynıdır.
  - `AcilMuayeneKurali`: tanısı yazılan ya da faturası kesilen randevusuz muayene bitmiş sayılır, bekleyenler listesinden düşer.
  - `RandevuDurumKurallari` (izinli durum geçişleri, `Dictionary`), `TakvimOneriKurali`, `VitalKurallari`, `IletisimKurallari`.
- `IYapayZekaServisi` (interface): `NotuDuzenleAsync`, `HastaOzetiAsync`, `GunOzetiAsync`, `AsiHatirlatmasiAsync`, `AramaSuzgeciAsync`. Uygulamaları: `OllamaServisi`, `GeminiServisi` ve ikisini saran `YedekliYapayZekaServisi`. Sağlayıcı, ayar dosyasında tek satırla değişir (`YapayZekaFabrikasi`). Ekranlar `YapayZekaAsistani` üzerinden çalışır.
- Hata yönetimi: `GecersizVeriException` (kullanıcının düzeltebileceği hata, sarı uyarı) ve `IslemHatasiException` (teknik hata); çeviriyi `HataCevirici` yapar. `KayitSinirlari` çok uzun yazıyı ve çok büyük sayıyı kaydetmeden önce yakalar. Kullanıcıya her zaman anlaşılır Türkçe mesaj göster, program çökmesin.

## 7. Arayüz (DevExpress, "B" tasarımı)

Prototip: https://claude.ai/artifact/953YNctFBiz4aPvpKcMcuw ("B — SEÇİLEN TASARIM" satırındaki 4 ekran). Kullanıcı bu tasarımı seçti. Görselleri `docs/tasarim`, uygulamanın bugünkü ekran görüntüleri `docs/ekranlar` klasöründe.

- Tema: DevExpress **WXI** skin, mor vurgu. Ana pencere `XtraForm`: başlık çubuğunu Windows çizer, böylece laciverte boyanabilir (`FluentDesignForm` buna izin vermediği için bırakıldı).
- Renkler `VetNova.UI/Tema/Tema.cs` içinde tek yerde: ana mor `#5B4CF5`, koyu lacivert menü/yapay zeka paneli `#1E1A3D`, mercan `#C93A26` (aşı uyarısı/operasyon), sarı `#FFC23D` (ödeme/aşı), nane `#1FC8A0` (hasta sayısı/başarı), zemin `#F2F2F7`.
- Logo: kalp + stetoskop simgesi (pati değil, uygulama her hayvan türü için).
- Ekranlar `EkranTemeli`'nden türer, geçişi `EkranYoneticisi` yönetir: her ekran bir kez oluşturulur, gösterildikçe verisi yenilenir. Veri ve yapay zeka istekleri arayüzü dondurmamalı; geç gelen eski sonuç gösterilmemeli.
- 1280x720 gibi küçük pencerede yazı ve tutarlar kesilmemeli.

Sol menüdeki 8 ekran (koyu `AccordionControl`, simge modunda):
1. **Ana ekran:** Büyük mor "Sıradaki hasta" kartı + Aşısı yaklaşan / Bekleyen ödeme / Kayıtlı hasta kartları, "Bugünün akışı" tablosu, sağda koyu "Günün özeti" yapay zeka paneli ve haftalık hasta grafiği.
2. **Hastalar:** Hasta ve sahip listeleri; hızlı arama ve **akıllı arama** (cümle yazıp Enter ya da ✦). Anlaşılan ölçütler tek tek kaldırılabilen etiketler olarak görünür. Satırdan **hasta kartı** açılır: profil, uyarılar, sahip bilgileri, yapay zeka hasta özeti, ziyaret/aşı/fatura sekmeleri.
3. **Takvim:** `SchedulerControl`; gün/hafta/ay, türlere göre renk, hekim filtresi, sürükleyerek taşıma, kural tabanlı öneri ve boş saatler. Aynı saatte ne hekimin ne de hastanın ikinci randevusu olabilir.
4. **Muayene:** Açık muayene yokken **Bekleyen hastalar** listesi (bugünün açık randevuları ve bitmemiş acil muayeneler); satıra basınca muayene açılır. Muayeneden listeye "← Bekleyen hastalar" düğmesiyle, menüdeki Muayene simgesine tekrar basarak ve muayene tamamlanınca dönülür; geçersiz değer ya da onaysız taslak varsa önce sorulur. Açık muayenede: vital kutuları, şikayet, hekim notu, önceki ziyaret kartları, işlem/ilaç tablosu, "Fatura kes". Yazılanlar kendiliğinden kaydedilir. Sağda koyu yapay zeka paneli: "Tıbbi kayıt" / "Sahibe mesaj", uyarılar (alerji çakışması, **tekrarlayan şikayet**), "Onayla ve kayda ekle".
5. **Aşılar ve hatırlatmalar:** Geciken / yaklaşan / güncel sayıları, süzülebilen liste, yeni aşı kaydı, sağda hatırlatma paneli: hazırla, düzenle, onayla, kopyala. **Uygulama mesaj göndermez**; bu yüzden ekranda "gönderildi" değil "hazırlandı" yazılır.
6. **Faturalar:** Tarih/durum filtresi, arama, ayrıntı, kısmi ödeme alma, PDF (`FaturaRaporu`, XtraReports). Fatura burada değil, Muayene ekranında kesilir.
7. **İstatistikler:** Bu ay / Son 3 ay / Bu yıl. Önceki dönemle karşılaştırmalı 4 kart (kesilen, ödenen, muayene, yeni hasta) ve 4 grafik (kesilen/ödenen, türe göre hasta, en sık işlemler, hekime göre muayene). Tutarlar Faturalar ekranıyla aynı olmalı.
8. **Klinik tanımları:** Hizmetler (ilaç/işlem ve fiyat) ile Veterinerler listeleri; ekleme, düzenleme, silme. Yeni bölüm `ITanimGorunumu` uygulayan bir görünümle eklenir.

Kayıt formları `KayitFormu`'ndan türer: Sahip, Hayvan, Veteriner, Hizmet, Randevu, Aşı kaydı. Hatalı girişte anlaşılır uyarı verilir; bağlı kaydı olan silinemez ve nedeni söylenir.

## 8. Yapay zeka

- Ana özellik: Hekimin kısa, dağınık notunu (1) düzgün tıbbi kayda (Anamnez, Bulgular, Ön tanı, Tedavi, Plan) ve (2) sahibe gidecek sade bir mesaja çevirir. Hastanın **geçmiş muayenelerini de** okur ve tekrarlayan şikayetleri uyarı olarak belirtir.
- Diğer özellikler: ana ekranda günün özeti, hasta kartında hasta özeti, aşı hatırlatma metni, akıllı arama.
- Alerji–ilaç çakışması ve tekrarlayan şikayet uyarılarının temeli yapay zeka değil, kod kurallarıdır (`KlinikUyarilar`); yapay zeka kapalıyken de çalışır.
- Yapay zeka çıktısı **hekim onayı olmadan kaydedilmez**. Hatırlatma metni de kullanıcı onaylamadan kaydedilmez.
- **Akıllı arama kuralları** (`VetNova.Business/Arama`): Yapay zeka SQL yazmaz; cümleyi yalnızca sınırlı ölçütlere çevirir (tür, şikayet, tarih, aşı durumu, ödeme). `AramaDogrulayici` cümlede karşılığı olmayan ölçütü reddeder, tarihi her zaman kod hesaplar, sorguyu `AramaServisi` yapar. Yapay zeka cevap vermezse kelime araması yapılır ve ekranda söylenir.
- **Yedek kuralı** (`YedekliYapayZekaServisi`): önce Ollama en fazla 20 sn, olmazsa Gemini en fazla 15 sn, o da olmazsa hazır özet/şablon/uyarı. Kullanıcı iptal ederse yedeğe geçilmez. Ollama zaman aşımına uğrar veya kapalıysa sonraki 60 sn istekler doğrudan Gemini'ye gider. Isıtmaya 20 sn sınırı uygulanmaz; 20 sn'de kesilen istek model yüklemesini yarıda bırakmasın diye arka planda ısıtma başlatılır. Yedek `appsettings.Local.json` içindeki `YedekAcik` ile açılıp kapatılır. Ekranda cevabın kaynağı küçük yazıyla görünür ("Yerel yapay zeka" / "Gemini (yedek)"). Ollama modeli 3 saat bellekte tutulur.
- **Gizlilik kuralı** (`KisiselBilgiMaskesi`): sahibin adı, telefonu, e-postası, adresi ve mikroçip numarası hiçbir sağlayıcıya (Gemini dahil) gitmez. İstemler bunları eklemez; hekimin serbest yazdığı metinlerde geçerse gönderimden önce maskelenir. Gemini anahtarı ekrana, günlüğe veya hata mesajına yazılmaz.
  - Akıllı aramada (`AramaCumlesi`) kayıtlı sahip ve hasta adları ile telefon, mikroçip ve e-posta cümleden bilgisayarda ayrılır, hiçbir sağlayıcıya gitmez. Kayıtlı olmayan bir ad olabilecek, tanınmayan kelime içeren cümle Gemini'ye hiç gönderilmez.
- Sağlayıcılar: asıl **Ollama** (`gemma4:e4b`, bilgisayarda çalışır), yedek **Gemini** (`gemini-3.5-flash-lite`, ücretsiz katman). Ayarlar `appsettings.Local.json` içindeki `YapayZeka` bölümünde.
- API anahtarı yalnızca `.gitignore`'da olan `appsettings.Local.json` içinde tutulur. Repoda sadece anahtarsız `appsettings.example.json` bulunur. İnternet yoksa veya anahtar hatalıysa uygulama çökmez, anlaşılır mesaj verir.

## 9. Git ve commit kuralları

- Commit'ler **küçük ve anlamlı** olsun, Türkçe mesajla: örn. `Hayvan sınıfına kilo doğrulaması eklendi`.
- Her mantıklı adımdan sonra commit at. Bir oturumda her şeyi yapıp tek commit'te gönderme.
- Push etmeden önce kullanıcıya ne gönderileceğini söyle.
- Commit'lerin birkaç güne yayılması gerekiyor (föy şartı). İş bitti diye kalan aşamaları aynı gün yığma; kullanıcıyla aşama aşama ilerle.
- `.gitignore` şunları dışarıda tutar, kaldırma: `appsettings.Local.json`, `*.user`, `secrets.json`, LocalDB `.mdf/.ldf` dosyaları.

## 10. Yol haritası

Her işin sonunda: derleniyor mu, çalışıyor mu kontrol et, commit at, kullanıcıya sade bir özet ver ve onay iste.

Tamamlananlar (20.12.2026):
0. İskelet
1. Varlıklar
2. Veri erişimi
3. İş mantığı
4. Yapay zeka (Ollama + Gemini yedeği)
5. DevExpress arayüzü (8 ekran ve kayıt formları)
6. Rapor ve cilalama (PDF fatura, hata mesajları, README)

Kalan:

7. **Teslim hazırlığı:** Yazılı rapor (föydeki 8 başlık; yapay zeka kullanımını belirt; ekran görüntüleri `docs/ekranlar` içinde), sunum/demo senaryosu, depoyu public yapma veya hocayı ortak çalışan olarak ekleme.

Özellik veya ekran değişirse README'yi ve bu dosyayı da güncelle.
