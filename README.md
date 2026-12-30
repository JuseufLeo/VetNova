<p align="center">
  <img src="docs/logo.png" alt="VetNova logosu" width="110">
</p>

<h1 align="center">VetNova</h1>

<p align="center">Her tür hayvan için, yapay zeka destekli veteriner klinik yönetim sistemi (Windows masaüstü uygulaması).</p>

<p align="center"><sub>Fırat Üniversitesi · Yazılım Mühendisliği · Nesne Tabanlı Programlama (YMH219) dönem projesi<br>Geliştiren: Yusuf Aslan</sub></p>

![Ana ekran](docs/ekranlar/1-ana-ekran.png)

## Proje Raporu

Projenin tanıtımı, UML ve ER diyagramları, ekranları ve kurulum adımları raporda ayrıntılı olarak anlatılır.

[Proje raporunu indir (Word)](docs/VetNova-Proje-Raporu.docx)

## Öne çıkan özellikler

- **Ana ekran:** sıradaki hasta, bugünün akışı, yaklaşan aşılar, bekleyen ödemeler ve günün özeti.
- **Akıllı arama:** "geçen ay kusma şikayetiyle gelen kediler" gibi bir cümleyle hasta bulma.
- **Randevu takvimi:** gün, hafta ve ay görünümü, sürükleyerek taşıma, çakışma kontrolü, boş saat önerisi.
- **Muayene:** bugünün bekleyen hastaları listesi, önceki ziyaretler, alerji ve tekrarlayan şikayet uyarıları, kısa nottan düzenli tıbbi kayıt.
- **Faturalar:** muayeneden fatura kesme, kısmi ödeme, PDF çıktısı.
- **Aşılar:** geciken ve yaklaşan aşılar, sahibe hatırlatma metni hazırlama (uygulama mesaj göndermez).
- **İstatistikler:** bu ay, son 3 ay ve bu yıl için fatura, hasta ve işlem grafikleri.
- **Kayıt yönetimi:** sahip, hasta, hekim, ilaç ve işlem ekleme, düzenleme, silme.

| | |
|---|---|
| **Akıllı arama** ![Akıllı arama](docs/ekranlar/2-akilli-arama.png) | **Randevu takvimi** ![Randevu takvimi](docs/ekranlar/3-takvim.png) |
| **Muayene** ![Muayene ve yapay zeka asistanı](docs/ekranlar/4-muayene.png) | **Aşılar ve hatırlatmalar** ![Aşılar](docs/ekranlar/7-asilar.png) |
| **Faturalar** ![Faturalar](docs/ekranlar/5-faturalar.png) | **İstatistikler** ![İstatistikler](docs/ekranlar/8-istatistikler.png) |

Örnek PDF çıktısı: [Fatura PDF'i](docs/ekranlar/6-fatura-pdf.png)

## Kullanılan teknolojiler

| Teknoloji | Sürüm | Ne için |
|---|---|---|
| C# / .NET, Windows Forms | 10 | Uygulama |
| DevExpress WinForms ve Reporting | 26.1.7 | Arayüz, takvim, grafik, PDF |
| Entity Framework Core (SQL Server) | 10.0.15 | Veritabanı erişimi |
| SQL Server Express LocalDB | 2025 | Veritabanı |
| Ollama, `gemma4:e4b` modeli | – | Bilgisayarda çalışan yapay zeka |
| Google Gemini, `gemini-3.5-flash-lite` modeli | – | Yedek yapay zeka (isteğe bağlı) |
| xUnit | 2.9.3 | Otomatik testler |

## Katmanlı mimari

Arayüz veritabanına doğrudan erişmez, her işlem iş katmanından geçer.

```mermaid
flowchart TD
    UI["VetNova.UI<br/>Ekranlar, formlar, PDF raporu"] --> Business["VetNova.Business<br/>Servisler, kurallar, yapay zeka"]
    Business --> Data["VetNova.Data<br/>DbContext, Repository, migration"]
    Data --> DB[("SQL Server LocalDB")]
    Business --> AI["Ollama / Gemini"]
    UI --> Entities["VetNova.Entities<br/>Varlık sınıfları"]
    Business --> Entities
    Data --> Entities
```

Beşinci proje olan `VetNova.Tests`, bu katmanların testlerini içerir.

## Veritabanı

11 ana tablo ve bir bağlantı tablosu (`HatirlatmaAsiKayitlari`) vardır. Ayrıntılı şemada yalnızca önemli alanlar gösterilmiştir; her ana tabloda ayrıca `OlusturmaTarihi` bulunur.

```mermaid
erDiagram
    Sahipler ||--o{ Hayvanlar : "sahibidir"
    Sahipler ||--o{ Hatirlatmalar : "için hazırlanır"
    Hayvanlar ||--o{ Randevular : "alır"
    Hayvanlar ||--o{ Muayeneler : "geçirir"
    Hayvanlar ||--o{ AsiKayitlari : "olur"
    Veterinerler ||--o{ Randevular : "bakar"
    Veterinerler ||--o{ Muayeneler : "yapar"
    Veterinerler ||--o{ AsiKayitlari : "uygular"
    Randevular |o--o| Muayeneler : "dönüşür"
    Muayeneler ||--o{ MuayeneKalemleri : "içerir"
    Hizmetler ||--o{ MuayeneKalemleri : "kullanılır"
    Muayeneler ||--o| Faturalar : "faturalanır"
    Asilar ||--o{ AsiKayitlari : "tanımlar"
    Hatirlatmalar ||--o{ HatirlatmaAsiKayitlari : "kapsar"
    AsiKayitlari ||--o{ HatirlatmaAsiKayitlari : "yer alır"
```

<details>
<summary><b>Alanlarıyla birlikte ayrıntılı şema</b></summary>

```mermaid
erDiagram
    Sahipler ||--o{ Hayvanlar : "sahibidir"
    Sahipler ||--o{ Hatirlatmalar : "için hazırlanır"
    Hayvanlar ||--o{ Randevular : "alır"
    Hayvanlar ||--o{ Muayeneler : "geçirir"
    Hayvanlar ||--o{ AsiKayitlari : "olur"
    Veterinerler ||--o{ Randevular : "bakar"
    Veterinerler ||--o{ Muayeneler : "yapar"
    Veterinerler ||--o{ AsiKayitlari : "uygular"
    Randevular |o--o| Muayeneler : "dönüşür"
    Muayeneler ||--o{ MuayeneKalemleri : "içerir"
    Hizmetler ||--o{ MuayeneKalemleri : "kullanılır"
    Muayeneler ||--o| Faturalar : "faturalanır"
    Asilar ||--o{ AsiKayitlari : "tanımlar"
    Hatirlatmalar ||--o{ HatirlatmaAsiKayitlari : "kapsar"
    AsiKayitlari ||--o{ HatirlatmaAsiKayitlari : "yer alır"

    Sahipler {
        int Id PK
        string AdSoyad
        string Telefon
        string Eposta
        string Adres
    }
    Hayvanlar {
        int Id PK
        int SahipId FK
        string Ad
        int Tur
        decimal Kilo
        string MikrocipNo
        string Alerjiler
    }
    Veterinerler {
        int Id PK
        string AdSoyad
        string Uzmanlik
    }
    Randevular {
        int Id PK
        int HayvanId FK
        int VeterinerId FK
        datetime Tarih
        int SureDakika
        int Tur
        int Durum
    }
    Muayeneler {
        int Id PK
        int HayvanId FK
        int VeterinerId FK
        int RandevuId FK "boş olabilir"
        datetime Tarih
        string Sikayet
        string HekimNotu
        string Tani
        string YzTibbiKayit
        string YzSahipMesaji
    }
    MuayeneKalemleri {
        int Id PK
        int MuayeneId FK
        int HizmetId FK
        string Doz
        int Adet
        decimal Fiyat
    }
    Hizmetler {
        int Id PK
        string Ad
        string Tur "Ilac veya Islem"
        decimal BirimFiyat
    }
    Faturalar {
        int Id PK
        int MuayeneId FK
        datetime Tarih
        decimal Toplam
        decimal Odenen
        int Durum
    }
    Asilar {
        int Id PK
        string Ad
        int TekrarGun
        bool ParazitUygulamasi
    }
    AsiKayitlari {
        int Id PK
        int HayvanId FK
        int AsiId FK
        int VeterinerId FK
        datetime UygulamaTarihi
        datetime SonrakiTarih
    }
    Hatirlatmalar {
        int Id PK
        int SahipId FK
        datetime HazirlanmaTarihi
        string Metin
        bool YapayZekaIleHazirlandi
    }
    HatirlatmaAsiKayitlari {
        int HatirlatmaId PK, FK
        int AsiKaydiId PK, FK
    }
```

</details>

## Nesne tabanlı programlama

| Kavram | Sınıf | Dosya |
|---|---|---|
| Soyut sınıf ve kalıtım | `BaseEntity` → `Kisi` → `Sahip`, `Veteriner` | [Kisi.cs](VetNova.Entities/Temel/Kisi.cs) |
| Çok biçimlilik | `Hizmet.FiyatHesapla`: `Ilac` adetle çarpar, `Islem` sabit ücret döner | [Hizmet.cs](VetNova.Entities/Hizmetler/Hizmet.cs), [Ilac.cs](VetNova.Entities/Hizmetler/Ilac.cs), [Islem.cs](VetNova.Entities/Hizmetler/Islem.cs) |
| Kapsülleme | `Hayvan.Kilo` sıfır veya negatif olamaz; `Fatura.Odenen` yalnızca `OdemeAl` ile artar | [Hayvan.cs](VetNova.Entities/Hayvan.cs), [Fatura.cs](VetNova.Entities/Fatura.cs) |
| Interface | `IYapayZekaServisi`: `OllamaServisi`, `GeminiServisi`, `YedekliYapayZekaServisi` | [IYapayZekaServisi.cs](VetNova.Business/YapayZeka/IYapayZekaServisi.cs) |
| Generic yapı | `IRepository<T>`, `Repository<T>`, `BaseServis<T>` | [IRepository.cs](VetNova.Data/Depolar/IRepository.cs), [BaseServis.cs](VetNova.Business/Temel/BaseServis.cs) |
| Koleksiyonlar | `List<Hayvan>`; izinli durum geçişleri için `Dictionary` | [Sahip.cs](VetNova.Entities/Sahip.cs), [RandevuDurumKurallari.cs](VetNova.Business/Kurallar/RandevuDurumKurallari.cs) |
| Hata yönetimi | `GecersizVeriException`, `IslemHatasiException`, `HataCevirici` | [GecersizVeriException.cs](VetNova.Entities/Istisnalar/GecersizVeriException.cs), [HataCevirici.cs](VetNova.Business/Temel/HataCevirici.cs) |

## Yapay zeka

**Ne yapıyor?** Hekimin kısa notunu tıbbi kayda ve sahibe gidecek sade bir mesaja çevirir. Ayrıca günün özetini, hasta özetini ve aşı hatırlatma metnini yazar, arama cümlesini ölçütlere çevirir. Alerji ve tekrarlayan şikayet uyarılarının temeli ise yapay zeka değil, kodla yazılmış kurallardır; yapay zeka kapalıyken de çalışır.

**Sahip bilgileri nasıl korunuyor?** Sahibin kayıtlı adı, telefonu, e-postası, adresi ve mikroçip numarası isteklere eklenmez. Serbest yazılan metinde geçerlerse gönderilmeden önce `[telefon]` gibi ifadelerle değiştirilir ([KisiselBilgiMaskesi.cs](VetNova.Business/YapayZeka/KisiselBilgiMaskesi.cs)). Kayıtlı olmayan bir ad gibi tanınmayan kelime içeren arama cümlesi Gemini'ye hiç gönderilmez.

**Yedek nasıl çalışıyor?** Önce bilgisayardaki Ollama en fazla 20 saniye denenir. Cevap gelmezse Gemini en fazla 15 saniye denenir. O da olmazsa özet ve hatırlatmada hazır metin, aramada kelime araması kullanılır; muayenede açıklayıcı bir uyarı çıkar. Cevabın kaynağı ekranda yazar.

**Son söz hekimin.** Yapay zekanın yazdığı tıbbi kayıt ve sahip mesajı, hekim "Onayla ve kayda ekle" demeden veritabanına kaydedilmez.

## Kurulum

Gerekenler: Windows, .NET 10 SDK (veya Visual Studio'nun ".NET masaüstü geliştirme" iş yükü) ve SQL Server Express LocalDB. DevExpress paketleri derleme sırasında NuGet'ten iner.

1. Depoyu indirin:

   ```powershell
   git clone https://github.com/JuseufLeo/VetNova.git
   cd VetNova
   ```

2. Örnek ayar dosyasını kopyalayın:

   ```powershell
   Copy-Item VetNova.UI\appsettings.example.json VetNova.UI\appsettings.Local.json
   ```

3. İsterseniz yapay zekayı açın: [Ollama](https://ollama.com)'yı kurup `ollama pull gemma4:e4b` komutunu çalıştırın (yaklaşık 7 GB). Gemini yedeği için `appsettings.Local.json` içindeki `GeminiAnahtari` alanına kendi anahtarınızı yazın. İkisi de olmadan uygulamanın geri kalanı çalışır.

4. Uygulamayı başlatın:

   ```powershell
   dotnet run --project VetNova.UI -c Release
   ```

**Ayar dosyası yoksa:** Proje yine derlenir, ama uygulama açılışta "appsettings.Local.json bulunamadı" uyarısıyla ne yapılacağını söyler ve kapanır. Bu dosya gizli bilgi içerebildiği için GitHub'a yüklenmez.

**Demo verisi:** İlk açılışta veritabanı `%USERPROFILE%\VetNovaDb.mdf` dosyasında oluşturulur ve örnek kayıtlarla dolar. Verileri bugünün tarihine göre yenilemek için uygulamayı kapatıp `DemoYenile.bat` dosyasına çift tıklayın ve **Evet** deyin. Dikkat: bu işlem eklediğiniz kayıtlar dahil tüm verileri siler.

## Kurulum dosyası (setup.exe)

VetNova normal bir Windows programı gibi de kurulabilir: Türkçe kurulum ekranları, Program Files altına kurulum, masaüstü ve Başlat menüsü kısayolu, Windows ayarlarından kaldırma. Ekran görüntüleri: [docs/kurulum](docs/kurulum).

- .NET ayrıca kurulmaz, setup'ın içindedir. SQL Server Express LocalDB (2019 veya üstü) gerekir; yoksa kurulum uyarır ve [indirme sayfasını](https://www.microsoft.com/download/details.aspx?id=108836) gösterir.
- Kurulan sürüm kendi veritabanını kullanır: `%LOCALAPPDATA%\VetNova\Veritabani\VetNovaKurulu.mdf`. İlk açılışta örnek kayıtlarla dolar. Kaldırma bu veritabanını silmez.
- Ayar dosyası API anahtarı içermez: Ollama açık, Gemini yedeği kapalıdır.

Setup'ı kendiniz üretmek için [Inno Setup](https://jrsoftware.org/isinfo.php) 6.7 veya üstü gerekir:

```powershell
winget install --id JRSoftware.InnoSetup -e
powershell -ExecutionPolicy Bypass -File kurulum\SetupOlustur.ps1
```

Çıktı `kurulum\cikti` klasörüne yazılır ve GitHub'a yüklenmez. Betik, setup'ı üretmeden önce bütün dosyalarda API anahtarı arar; bulursa durur. DevExpress'in deneme lisansı yeniden dağıtıma izin vermediği için setup dosyası burada paylaşılmaz.

## Testler

Projede **442** otomatik test vardır ve hepsi geçmektedir. Testler için LocalDB ve `appsettings.Local.json` dosyası gerekir. Veritabanı testleri ayrı test veritabanlarında çalışır, uygulamanın verisine dokunmaz.

```powershell
dotnet test
```

## Geliştirme sürecinde yapay zeka kullanımı

Bu projenin kodu, yapay zeka destekli geliştirme aracı **Claude Code** ile yazıldı. Ürün kararları, yönlendirme ve uygulamanın denenmesi Yusuf Aslan'a aittir.

## Notlar

- DevExpress'in **deneme sürümü** kullanılmıştır. Bu yüzden açılışta deneme penceresi çıkabilir, PDF'lerin altında kırmızı bir deneme yazısı görünür.
- Klinik, kişi, hayvan, telefon ve fatura bilgilerinin tamamı **uydurmadır**.
- VetNova bir **eğitim projesidir**; gerçek bir klinikte kullanılmak için hazırlanmamıştır. Faturaların mali değeri yoktur.
