# Demo günü kontrol listesi

Masaüstünde iki kısayol var:
- **VetNova** (mor kalp içinde stetoskop simgesi): uygulamayı açar.
- **VetNova - Demo verisini yenile** (kırmızı daire içinde beyaz yenile oku): tüm verileri silip bugüne göre yeniden oluşturur, önce onay sorar.

## Demodan önce (sabah, bir kez)
1. **Ollama açık mı?** Bilgisayar açılınca Ollama genelde kendiliğinden başlar (sağ alttaki bildirim alanında lama simgesi). Yoksa Başlat menüsünden **Ollama**'yı açın. Yapay zeka internetsiz, bu bilgisayarda çalışır.
2. **VetNova kapalıyken** masaüstündeki **"VetNova - Demo verisini yenile"** kısayoluna çift tıklayın ve **Evet** deyin.
   Veritabanı silinip bugünün tarihine göre yeniden oluşturulur: Duman bugün sol arka bacakta topallamayla gelmiş, aşısı yaklaşan hastalar ve bekleyen ödemeler o güne göre hesaplanır.
3. Uygulama kendiliğinden açılır. DevExpress'in "deneme sürümü" penceresi çıkarsa kapatın.

## Demo sırasında
- Uygulamayı masaüstündeki **"VetNova"** kısayolundan açın.
- Açılışta yapay zeka modeli arka planda belleğe yüklenir (yaklaşık 15 sn). Bu sırada uygulama kullanılabilir; ilk "notu düzenle" isteğinden önce birkaç saniye bekleyin.

## Bir sorun çıkarsa
- Kullanıcıya gösterilen her hatanın teknik ayrıntısı şu dosyaya yazılır:
  `%LOCALAPPDATA%\VetNova\hata-gunlugu.txt` (Windows+R'ye yapıştırıp Enter'a basın).
- Veritabanı açılış hatası: LocalDB bazen bilgisayar açıldıktan sonra geç hazır olur. Uygulama bunu birkaç saniye bekleyip tekrar dener; yine olursa uygulamayı kapatıp yeniden açın.
