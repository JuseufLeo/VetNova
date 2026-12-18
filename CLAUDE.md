# VetNova — Proje Rehberi (Claude Code için)

Bu dosya, VetNova projesinde çalışan Claude Code'un okuması için hazırlandı. Projenin ne olduğunu, hangi kararların verildiğini ve nasıl ilerleneceğini anlatır. Bir karar burada yazıyorsa, kullanıcı aksini söylemedikçe ona uy.

## 1. Kullanıcı ve çalışma şekli

- Kullanıcı: Yusuf Aslan (GitHub: `JuseufLeo`), yazılım mühendisliği 1. sınıf öğrencisi.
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
- GitHub deposu: https://github.com/JuseufLeo/VetNova (şimdilik **gizli**). İçinde README ve Visual Studio `.gitignore` şablonu var.
- **Uygulamayı test etme kuralları:**
  - Uygulamayı `dotnet run` ile ya da Claude'un kendi ortamından başlatma. Her zaman masaüstündeki **VetNova** kısayolunu (demo verisi için **VetNova - Demo verisini yenile** kısayolunu) Gezgin üzerinden aç: `explorer.exe "%USERPROFILE%\Desktop\VetNova.lnk"`.
  - `dotnet test` çalıştırmadan önce VetNova'yı kapat ve iki LocalDB'yi de durdur.
  - Her işin sonunda **iki LocalDB'yi de durdur**: Claude'un kendi ortamındaki (`sqllocaldb stop MSSQLLocalDB -k`) ve kullanıcının ortamındaki (aynı komutu içeren geçici bir `.bat` dosyasını `explorer.exe` ile açarak). Durdurmadan önce açık VetNova penceresini kapat.
  - Neden: Claude masaüstü uygulaması ayrı bir LocalDB kaydı (ayrı `MSSQLLocalDB` örneği) kullanır. İki örnek aynı `VetNovaDb.mdf` dosyasını açarsa biri dosyayı kilitler ve diğeri "Veritabanına bağlanılamadı" hatası verir.
- **DevExpress henüz kurulu değil.** 30 günlük deneme süresi kurulunca başlıyor. Kullanıcı kararı: DevExpress **en son**, arayüz aşamasına gelince kurulacak. O aşamaya kadar DevExpress paketi ekleme.

## 4. Mimari

Tek çözüm, 4 proje (katmanlı mimari):

```
VetNova.sln
├── VetNova.Entities   → Varlık sınıfları (Sahip, Hayvan, Muayene...). Hiçbir projeye bağımlı değil
├── VetNova.Data       → EF Core DbContext, Repository, migration'lar. Entities'e bağlı
├── VetNova.Business   → Servisler, iş kuralları, yapay zeka servisi. Data ve Entities'e bağlı
└── VetNova.UI         → WinForms + DevExpress formları. Business ve Entities'e bağlı
```

Kural: Arayüz veritabanına doğrudan erişmez, her zaman Business katmanından geçer.

Hedef çatı: `net10.0` (UI için `net10.0-windows`). EF Core 10 paketleri.

## 5. Veritabanı (10 tablo)

| Tablo | Alanlar | Not |
|---|---|---|
| Sahipler | Id, AdSoyad, Telefon, Eposta, Adres, OlusturmaTarihi | |
| Hayvanlar | Id, SahipId (FK), Ad, Tur, Irk, Cinsiyet, DogumTarihi, Kilo, MikrocipNo, Kisir, Alerjiler | Tur serbest metin/enum: Kedi, Köpek, Kuş, Tavşan, Diğer... |
| Veterinerler | Id, AdSoyad, Telefon, Eposta, Uzmanlik | |
| Randevular | Id, HayvanId (FK), VeterinerId (FK), Tarih, SureDakika, Tur, Neden, Durum | Tur: Muayene/Aşı/Operasyon. Durum: Bekliyor/Geldi/Muayenede/Tamamlandı/İptal |
| Muayeneler | Id, HayvanId (FK), VeterinerId (FK), RandevuId (FK, null olabilir), Tarih, Sikayet, Kilo, Ates, Nabiz, Solunum, HekimNotu, Tani, Tedavi, Sonuc, YzTibbiKayit, YzSahipMesaji | Projenin kalbi. Randevusuz (acil) muayene olabilir |
| MuayeneKalemleri | Id, MuayeneId (FK), HizmetId (FK), Doz, Adet, Fiyat | Muayenede yapılan işlem/verilen ilaç |
| Hizmetler | Id, Ad, Tur (İlaç/İşlem), BirimFiyat | Fiyat listesi. EF Core TPH kalıtımı: Hizmet → Ilac, Islem |
| Asilar | Id, Ad, TekrarGun | Örn. Kuduz 365 gün |
| AsiKayitlari | Id, HayvanId (FK), AsiId (FK), VeterinerId (FK), UygulamaTarihi, SonrakiTarih | "Aşısı yaklaşan" uyarıları buradan |
| Faturalar | Id, MuayeneId (FK), Tarih, Toplam, Odenen, Durum | Muayene başına en fazla 1 fatura |

İlişkiler: Sahip 1–N Hayvan · Hayvan 1–N Randevu/Muayene/AşıKaydı · Veteriner 1–N Randevu/Muayene · Randevu 0..1–0..1 Muayene · Muayene 1–N MuayeneKalemi · Hizmet 1–N MuayeneKalemi · Aşı 1–N AşıKaydı · Muayene 1–0..1 Fatura.

Gerçekçi örnek veri (seed) ekle: birkaç sahip, farklı türlerde hayvanlar (kuş ve tavşan dahil), 2 veteriner, geçmiş muayeneler. Demo senaryosu: **Duman** (Golden Retriever, sahibi Can Yıldız) bugün sol arka bacakta topallamayla geliyor; 12.05.2026'da da aynı bacakta topallama kaydı var (Karprofen 5 gün, istirahat, 1 haftada düzeldi).

## 6. Sınıf yapısı ve OOP

- `BaseEntity` (abstract): Id, OlusturmaTarihi. Tüm varlıklar bundan türer.
- `Kisi` (abstract) : BaseEntity → AdSoyad, Telefon, Eposta, abstract `GosterimAdi()`.
  - `Sahip : Kisi` → `GosterimAdi()` "Zeynep Arslan"; `List<Hayvan> Hayvanlar`
  - `Veteriner : Kisi` → `GosterimAdi()` "Dr. Ahmet Kaya"
- `Hayvan` → Kilo property'si kapsüllü (private alan + doğrulama: 0 veya negatifse istisna), `Yas()` metodu, `List<Muayene> Muayeneler`.
- `Muayene` → `List<MuayeneKalemi> Kalemler`, `ToplamTutar()`.
- `Hizmet` (abstract) → abstract `FiyatHesapla(adet)`; `Ilac` adetle çarpar, `Islem` sabit fiyat döner (çok biçimlilik).
- `IRepository<T>` (generic interface): Ekle, Guncelle, Sil, GetirId, Listele. `Repository<T>` uygular.
- `IYapayZekaServisi` (interface): `NotuDuzenleAsync(hekimNotu, gecmisMuayeneler)`, `GunOzetiAsync(...)`, `HastaOzetiAsync(...)`. Uygulamaları: `GeminiServisi`, `OllamaServisi` (gerekirse `ClaudeServisi`). Sağlayıcı tek satırla değişebilmeli.
- Servisler: `SahipServisi`, `HayvanServisi`, `RandevuServisi`, `MuayeneServisi`, `AsiServisi` (sonraki aşı tarihini `Dictionary<string,int>` ya da Asilar tablosundan hesaplar), `FaturaServisi`.
- Hata yönetimi: Servislerde try/catch. Kendi istisna sınıfı `GecersizVeriException`. Kullanıcıya her zaman anlaşılır Türkçe mesaj göster, program çökmesin.

## 7. Arayüz (DevExpress, "B" tasarımı)

Prototip: https://claude.ai/artifact/953YNctFBiz4aPvpKcMcuw ("B — SEÇİLEN TASARIM" satırındaki 4 ekran). Kullanıcı bu tasarımı seçti.

- Tema: DevExpress **WXI** skin, mor vurgu. Pencere: `FluentDesignForm`.
- Renkler: ana mor `#5B4CF5`, koyu lacivert menü/yapay zeka paneli `#1E1A3D`, mercan `#C93A26` (aşı uyarısı/operasyon), sarı `#FFC23D` (ödeme/aşı), nane `#1FC8A0` (hasta sayısı/başarı), zemin `#F2F2F7`.
- Logo: kalp + stetoskop simgesi (pati değil, uygulama her hayvan türü için).
- Ekranlar:
  1. **Ana ekran:** Solda simge modunda koyu `AccordionControl`. Üstte `TileControl` kartları: büyük mor "Sıradaki hasta" kartı + Aşısı yaklaşan / Bekleyen ödeme / Kayıtlı hasta. "Bugünün akışı" `GridControl`. Sağda koyu "Günün özeti" yapay zeka paneli ve haftalık hasta sayısı `ChartControl`.
  2. **Hasta kartı:** Profil kartı (alerji ve aşı uyarıları), sahip bilgileri, yapay zeka "Hasta özeti", sekmeli tablo (Muayene geçmişi / Aşılar / Faturalar).
  3. **Randevu takvimi:** `SchedulerControl` haftalık görünüm, türlere göre renkli randevular, hekim filtresi.
  4. **Muayene:** Vital değer kutuları, şikayet, hekim notu (`MemoEdit`), **Önceki ziyaretler** kartları (tarih, şikayet, tanı, tedavi, sonuç, hekim, ücret), işlem/ilaç tablosu, toplam. Sağda koyu yapay zeka paneli: "Tıbbi kayıt" / "Sahibe mesaj" sekmeleri, uyarılar (alerji çakışması, **tekrarlayan şikayet**), "Onayla ve kayda ekle" butonu.
- CRUD formları: Sahip, Hayvan, Veteriner, Hizmet, Aşı ekleme/düzenleme/silme. Hatalı girişte anlaşılır uyarı.
- Rapor: XtraReports ile muayene/fatura PDF çıktısı (isteğe bağlı ama hedefleniyor).

## 8. Yapay zeka

- Ana özellik: Hekimin kısa, dağınık notunu (1) düzgün tıbbi kayda (Anamnez, Bulgular, Ön tanı, Tedavi, Plan) ve (2) sahibe gidecek sade bir mesaja çevirir. Hastanın **geçmiş muayenelerini de** okur ve tekrarlayan şikayetleri uyarı olarak belirtir.
- Ek: Ana ekranda günün özeti, hasta kartında hasta özeti, alerji–ilaç çakışma kontrolü.
- Yapay zeka çıktısı **hekim onayı olmadan kaydedilmez**.
- **Yedek kuralı** (`YedekliYapayZekaServisi`): önce Ollama en fazla 20 sn, olmazsa Gemini en fazla 15 sn, o da olmazsa hazır özet/şablon/uyarı. Kullanıcı iptal ederse yedeğe geçilmez. Ollama zaman aşımına uğrar veya kapalıysa sonraki 60 sn istekler doğrudan Gemini'ye gider. Isıtmaya 20 sn sınırı uygulanmaz; 20 sn'de kesilen istek model yüklemesini yarıda bırakmasın diye arka planda ısıtma başlatılır. Yedek `appsettings.Local.json` içindeki `YedekAcik` ile açılıp kapatılır. Ekranda cevabın kaynağı küçük yazıyla görünür ("Yerel yapay zeka" / "Gemini (yedek)"). Ollama modeli 3 saat bellekte tutulur.
- **Gizlilik kuralı** (`KisiselBilgiMaskesi`): sahibin adı, telefonu, e-postası, adresi ve mikroçip numarası hiçbir sağlayıcıya (Gemini dahil) gitmez. İstemler bunları eklemez; hekimin serbest yazdığı metinlerde geçerse gönderimden önce maskelenir. Gemini anahtarı ekrana, günlüğe veya hata mesajına yazılmaz.
- Sağlayıcı seçimi: kodlamaya gelince güncel ücretsiz kullanım koşullarına bakıp kullanıcıyla birlikte karar ver.
- API anahtarı: `dotnet user-secrets` ya da `.gitignore`'da olan `appsettings.Local.json` içinde tutulur. Repoda sadece anahtarsız `appsettings.example.json` bulunur. İnternet yoksa veya anahtar hatalıysa uygulama çökmez, anlaşılır mesaj verir.

## 9. Git ve commit kuralları

- Commit'ler **küçük ve anlamlı** olsun, Türkçe mesajla: örn. `Hayvan sınıfına kilo doğrulaması eklendi`.
- Her mantıklı adımdan sonra commit at. Bir oturumda her şeyi yapıp tek commit'te gönderme.
- Push etmeden önce kullanıcıya ne gönderileceğini söyle.
- Commit'lerin birkaç güne yayılması gerekiyor (föy şartı). İş bitti diye kalan aşamaları aynı gün yığma; kullanıcıyla aşama aşama ilerle.
- `.gitignore`'a ekle: `appsettings.Local.json`, `*.user`, `secrets.json`, LocalDB `.mdf/.ldf` dosyaları.
- Git kullanıcı adı: Yusuf Aslan.

## 10. Yol haritası

Her aşamanın sonunda: derleniyor mu, çalışıyor mu kontrol et, commit at, kullanıcıya sade bir özet ver ve onay iste.

0. **İskelet:** Depoyu `C:\Projeler\VetNova`'ya klonla. Çözümü ve 4 projeyi oluştur, proje referanslarını bağla. `.gitignore`'u güncelle. Commit.
1. **Varlıklar:** Entities katmanındaki tüm sınıflar ve OOP yapısı. Commit'ler.
2. **Veri erişimi:** DbContext, ilişkiler, `IRepository<T>`, ilk migration, LocalDB'de veritabanını oluştur, örnek veri. Commit'ler.
3. **İş mantığı:** Servisler, doğrulamalar, istisnalar. Commit'ler.
4. **Yapay zeka:** `IYapayZekaServisi` ve en az bir sağlayıcı. Basit bir test ile dene. Commit'ler.
5. **DevExpress arayüzü:** Bu aşamada kullanıcıya DevExpress deneme sürümünü kurdur (https://www.devexpress.com/products/try/). Sonra 4 ana ekran + CRUD formları. Commit'ler.
6. **Rapor ve cilalama:** PDF çıktısı, hata mesajları, README'nin doldurulması (tanıtım, ekran görüntüleri, kurulum adımları, teknolojiler).
7. **Teslim hazırlığı:** Yazılı rapor taslağı (föydeki 8 başlık; yapay zeka kullanımını belirt), sunum/demo senaryosu, depoyu public yapma veya hocayı ortak çalışan olarak ekleme.
