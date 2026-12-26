# Sonar Item Takip · 0.16

## Amaç
Ekranda zaten görünen ganimet bildirimlerinden yerel bir farm günlüğü tutmak. Oyun belleğine, trafiğe, klavye ve fare girişlerine erişen bir oyun eklentisi yok. Bir satırda adı geçen karakter, item, miktar, saat ve varsa birim fiyat tutulur. İtemin satışını veya envanterden çıkışını izleyen bir muhasebe sistemi değildir.

## Tasarım
- SONARTECH imzası, dairesel sonar izleri içindeki çok yüzlü kristal, gece laciverti zemin. Altın tonlarında ana düğmeler, yeşil takip durumu, sarı inceleme uyarıları. Renkler her zaman yazıyla desteklenir.
- 666 × 436 Windows penceresinde süre, adet, seçili alan ve iki temel eylem. 512 birim genişliğindeki farm formunda canavar ve bölge yan yana, altında isteğe bağlı not ve son üç farmdan hızlı seçim.
- Yerel tarayıcıda üst menü, dar ekranlarda tek sütuna inen farm kartları ve ayrıntılı item tabloları. Birikimli grafik, karakter dağılımı ve saatlik verim karşılaştırmaları aynı onaylı kayıtlardan hesaplanır. Eksik fiyat ve inceleme sayıları ayrıca gösterilir.
- Boş, canlı, duraklatılmış, önizleme, hata ve geçmiş durumları farklı metinlerle görünür. Demo kayıtları bellekte kalır.
- Kurulum aynı tipografi, özgün çizimler ve simgeyi kullanır. Kurulum konumu görünür. Kaldırma kullanıcı kayıtlarını korur.

## Akış ve doğrulama
1. Kurulum veya doğrudan çalıştırma. Kullanıcının seçtiği ekran bölümünü ve mesaj kalıbını yerel olarak sakla.
2. Ekran alanını önizle. Başlatırken ve devam ederken farm formunu aç. Canavar veya slottan en az biri dolu olmalı. Kaldığı yerden devam ile yeni tur ayrımını göster. Yeni oturumdaki ilk kareyi geçmiş kabul et. Arka arkaya okunan karelerde kayan satırları karşılaştır. Kesin okunmayan miktarları kullanıcıya göster.
3. Canlı listede filtrele, elle düzelt veya ekle. Fiyatı eksik itemlerin adedini ayrıca göster. Değiştirilen fiyat geçmiş oturumları etkilemesin.
4. Duraklat, devam et, bitir. Aynı farmın turlarını gruplandır. Saatlik verimde tüm onaylı adetleri veya bilinen değerleri toplam takip saatine böl. Boş sürede oran gösterme. Kapanmış oturumdaki yanlış başlığı düzeltirken dropları koru. Kapanma veya hata durumunda tamamlanan kayıtları koru. Geçmişi ve CSV çıktısını doğrula.
5. Sentetik ekran satırları, yinelenen satırlar, Unicode, yerel kayıtların yeniden açılması, filtreler, yüksek DPI tasarımı ve paket doğrulamasını dene. Gerçek drop formatı doğrulanana kadar önizleme olarak dağıt.
6. Sadece uygulama kaynakları, örnek görseller, kurulum ve doğrulama bilgileri yayınlanır. Kişisel metinler, fiyat defterleri, görüntüler ve kullanıcı kayıtları pakete alınmaz.

## Sürüm kontrolleri

- Eski kayıtların okunması, geçersiz adlar, ayrı tur, son tura devam, tarih süzme ve iki farm arasında yeniden gruplama.
- Tarayıcı yalnızca bu bilgisayarın yerel bağlantısını kullanır. Geçersiz anahtar, kaynak ve istekleri reddet. Aktif oturumun adını tarayıcıdan değiştirmeye izin verme.
- Yüksek kayıt sayısında item özetlerini en çok 75 oturumluk gruplarla getir. İnceleme bekleyenleri dışarıda bırak, aynı itemin bilinen ve eksik fiyatlı adetlerini ayır.
- İzole klasörde kurulum ve kaldırmayı sına. Doğrulanan 0.9 ile 0.15 arasındaki uygulamaları güncelle. Bilinmeyen dosyaları ve kullanıcı günlüklerini koru.
- Hasar, HP, MP ve EXP akışıyla karışık 40 dropu sentetik ekranlardan oku. Doğru oyuncu, adet, yinelenen kayıt, atlanan satır ve yanlış eşleşme sayılarını kontrol et. Değişmeyen görüntülerde OCR çalışmadığını sına.
- Aktif karakter süresini, ücretsiz dakikaları ve paket fiyatlarını oturum düzeyinde hesapla. Tekil tamirlerin aralığını ölç. Stok düşüşleri ile dayanıklılıktan tahmin edilen kullanımları ayrı göster. İzlenmeyen aralıkları doldurma.
- Yeniden açılışta eski kayıtlar, giderler ve tamir olaylarını koru. Miktar düzeltmesi otomatik sayımı geçersiz kılsın ama ölçümleri silmesin.

- Pencere takibinde üst üste gelen uygulamaların görüntüye karışmadığını, oyun küçültülünce beklemeye geçildiğini ve eski satırların tekrar sayılmadığını kontrol et.
- Toplam ve üye sekmelerinin eşleştiğini, simgelerin çevrimdışı açıldığını ve belirsiz kayıtların ayrıldığını sına.
- Geçişte son oturumun kimliği, başlangıcı, süresi ve kayıtları korunsun. Yanlış kapanış kimliğiyle devam etmeyi reddet.

## Sınırlar
Esas kayıt zamanı bilgisayarın okuma zamanıdır. Görüntünün kapanması, oyunun küçültülmesi, özdeş satırların ekranı doldurması, çok hızlı kayma veya tanıma hatası kayıp ya da yinelenme yaratabilir. Kullanıcı oyundaki mesajlarla karşılaştırarak kontrol etmelidir.
