# Sonar Item Takip

**SONARTECH · Windows x64 · 0.16 · Önizleme**

Knight Online'da ekranda beliren drop mesajlarını yerel bir farm günlüğüne dönüştüren Türkçe Windows uygulaması. Küçük takip penceresinden farmı başlat. Tarayıcıda aynı canavar ve slottaki turları birlikte incele, karakterlere göre dropları ayır ve saatlik verimi karşılaştır.

[Kurulum paketini indir](downloads/SonarItemTakip-Setup.exe?raw=1) · [Taşınabilir uygulama](downloads/SonarItemTakip.exe?raw=1) · [SHA-256](downloads/SHA256SUMS.txt)

![Takip penceresi](docs/start.png)

## İlk farm

1. Windows x64 bilgisayarında **SonarItemTakip-Setup.exe** dosyasını çalıştır veya taşınabilir sürümü aç. Bu sürüm dijital imza taşımaz. Kurulum kullanıcı klasörüne yapılır. Başlat menüsü kısayolu isteğe bağlıdır.
2. Oyunu pencere veya kenarlıksız pencere modunda aç. **Alan seç** ile yalnızca drop satırlarını çevrele. Özel mesajları ve diğer uygulamaları alan dışında bırak. Esc ile vazgeçebilirsin.
3. **Okuma önizlemesi** metinleri gösterir. Yeşil satırlar eşleşti, sarı satırlar inceleme bekliyor. Gri satırlar eşleşmedi. Önizleme kaydedilmez. Satır biçimi farklıysa mesaj kalıbını düzenle.
4. Hammer takibi istiyorsan **Tamir alanı** ile aynı pencerede kalan adedi veya silahın dayanıklılık satırını seç. Önizlemede değeri oyunla karşılaştır. **Takibi başlat** düğmesine bas. Canavarı, bölgeyi veya ikisini birlikte gir. İstersen oturuma “Solo” veya “4 kişilik parti” gibi bir not ekle. Son üç farklı farm hızlı seçim için gösterilir.
5. Onayladığında takip penceresi küçülür. İlk görüntü başlangıç kabul edilir. Uygulama seçili alanı saniyede en fazla beş kez kontrol eder. **Tarayıcıda aç** ile listelere bakabilirsin. Pencere modunda oyun başka uygulamaların arkasında kalabilir. Oyunu görev çubuğuna küçültme.
6. Ara verirken **Duraklat** düğmesini kullan. Farmın bittiğinde **Bitir** ile oturumu geçmişe kaydet.

![Farm bilgileri ve tur seçimi](docs/farm.png)

### Anlık droplar

- Saatin yanındaki **Sonar** simgesine veya takip penceresindeki **Drop bildirimi** sayacına gel. Gizli simgeler **∧** menüsünde olabilir. Tıkla ve listeyi sabitle. Raptiye sabitlemeyi değiştirir, **×** yalnızca listeyi kapatır.
- **Toplam** bütün partinin son drop saatini ve bildirim sayısını her eşya için gösterir. Bir eşyanın üzerine gelince hangi karaktere kaç bildirim gittiğini ve en son ne zaman geldiğini görürsün. Karakterin adına tıklayınca liste o üyeye süzülür. Kaydedilen üyeler drop almadıklarında da görünür.
- Tarayıcıdaki **Anlık droplar** düğmesi aynı oturumu açar. Karakter sekmesinden seçim yap, eşyanın üzerine gel veya klavyeyle odaklan. İsim ve simge [yerel katalogdan](docs/ARTWORK.md) okunur. Bilinmeyen simge yerine çizgi görünür. Aksesuar veya silah seviyesi yalnızca metinde yazıyorsa gösterilir.
- 0.15 çalışırken 0.16 taşınabilir kopyası salt okunur hızlı bakış moduna geçer. Bu mod yalnızca eski Sonar günlüğünü izler ve kayıt programıyla birlikte kapanır. 0.16 ekran okuyucusu ve yeni tarayıcı paneli, 0.15 kapandıktan sonra 0.16'yı normal açtığında kullanılır.

### Sürüm değiştirirken

Normal kapatmada mevcut oturum geçmişe kaydedilir. Canlı sürüm geçişini yöneten başlatıcı, eski uygulama kapandıktan ve günlük yedeklendikten sonra `--continue-session <oturum-kimliği> <kapanış-ticks>` ile aynı kaydı sürdürebilir. Bunun için son kapanışın kimliği, zamanı ve kayıtlı parti alanı doğrulanır. Uygulama yalnızca tek bir açık Knight Online penceresiyle devam eder. Kapanış ile yeni ilk kare arasındaki süre aktif süreye eklenmez. Geçiş sırasında görünmüş bildirimler kaçabilir. Varsayılan açılış kendiliğinden takip başlatmaz.

### Ara verirken ve slot değiştirirken

| Seçim | Sonuç |
|---|---|
| Aynı canavar ve slotla **Devam et** | Kayıtlar ve geçen süre korunur. Notu değiştirebilirsin. |
| Aynı yerde **Yeni oturum** | Önceki tur kaydedilir. Yeni sayaç sıfırdan başlar. Her iki tur aynı farm başlığında görünür. |
| Canavar veya slot değişikliği | Form uyarı gösterir. Onayladığında önceki oturum kapanır ve yeni farm ayrı izlenir. |
| **Vazgeç** | Takip başlamaz. Duraklatılmış oturumun korunur. |

![Duraklatılmış farm örneği](docs/dashboard.png)

## Genie ve tamir

**Tarayıcıda aç → Canlı takip → Genie ve tamir → Giderleri düzenle** yolunu izle. Biten turu açmak için **Geçmiş → Rapor** seç. **Farmlar → Detaylar** altında aynı farmın oturumları için bilinen giderler ve gider sonrası fiyatlı drop değeri birlikte görünür. Satılmamış itemlerin değeri tahminidir.

| Girdi | Hesap |
|---|---|
| Genie | Aktif süre × Genie kullanan karakter sayısı. Tüm karakterlerin toplam ücretsiz dakikası çıkarılır. 20 saatlik paket 11.000.000 coin ise bir karakter saatte 550.000 coin harcar. |
| Genie Hammer | 30 kullanımlık paket 7.000.000 coin ise üç kullanım 700.000 coin eder. Yuvarlama toplam tutara uygulanır. |
| RPR aralığı | Kesintisiz izlenen iki tekil tamir arasındaki aktif süre. Yeterli ölçüm olunca ortalama dakika, saniye ve saat başına tahmini tamir sayısı görünür. |

Başlangıçta bir karakter varsayılır. Genie kullanmıyorsan karakter sayısını **0** yap. Birden fazla karakter aynı süre boyunca Genie çalıştırıyorsa sayıyı artır. Uygulama Genie düğmesini izlemez. Sürenin durması için takibi de duraklat. Canlı turdaki karakter sayısı ve paket fiyatları sonraki turlara aktarılır. Ücretsiz süre ve elle düzeltilen adet sadece ilgili turda geçerlidir.

### Otomatik Hammer sayımı

- Her uygulama açılışında önce **Alan seç** veya **Alanı değiştir** ile drop penceresini doğrula. **Tamir alanı** için yalnız bir karakterde bir sayaç seçebilirsin. Seçimden sonra değeri ekranda göstermek için üç saniyen var. Bu alan uygulama kapatılınca unutulur.
- **Kalan Hammer adedi** için yalnız sayıyı çevrele. Kararlı 30 → 29 değişimi bir kullanım olarak kayda girer. Stok artışı gider yazılmaz. İlk okuma, kaybolan son sayı, belirsiz sıçramalar ve uzun görünürlük kesintileri kullanım olarak yorumlanmaz. Stok taşıma ile gerçek harcama ayırt edilemez.
- **Silah dayanıklılığı** için örneğin `150 / 5000` satırını seç. Aynı üst sınırda düşük seviyeden en az %95 doluluğa doğrulanmış dönüş **tahmini** bir tamirdir. Otomatik ve elle tamir ayırt edilemez. Eşikler yazılımın okuma filtresidir. Gerçek tamir için sabit dakika varsayılmaz.
- Sayaç ve drop alanı oyun içinde görünür kalsın. Oyun görüntü üretmediğinde, yazı çok küçük olduğunda veya sayaç sadece imleç üzerindeyken çıktığında ölçüm kaçabilir. Zamanlar okumanın doğrulandığı andır. Ölçümsüz sürede kesin Hammer adedi üretilmez. İki alanın da doğruluğunu ilk turda oyunla karşılaştır.
- **Harcanan Hammer adedi** alanına bildiğin toplamı girersen hesapta bu değer kullanılır. Boş bırakırsan otomatik sayım geri gelir. Ham ölçüm geçmişi korunur. CSV yalnız drop satırlarını içerir.

Paketler için [Genie rehberi](https://pvpers.gg/konu/knight-online-genie-kullanim-rehberi.542/) ve [Hammer kullanım bilgisi](https://www.kocuce.com.tr/konu/knight-online-genie-hammer-nedir.1776/) esas alındı. Fiyatlar örnektir ve panelden değiştirilebilir. Sunucudaki tamir aralığını canlı oyunda doğrulamadık.

## Tarayıcı paneli

![Farm kartları ve saatlik verim karşılaştırması](docs/farms.png)

**Coin / saat** ve **Item / saat** düğmeleri karşılaştırmayı seçtiğin ölçüte göre sıralar. Bir kartın **Detaylar** bölümünde aynı slottaki turları yan yana inceleyebilirsin. Canlı takipteki basamaklı çizgi her onaylı kayıttan sonra toplam değeri veya adedi gösterir. Sağdaki halka grafik onaylanmış itemlerin karakterlere göre dağılımını gösterir. Bir karaktere tıklayarak grafiği ve listeyi filtreleyebilirsin.

Apostle, Troll ve Harpy için farklı sahneler var. Diğer canavarlar genel bir manzarayla gösterilir. Bu sürüm 36 itemi tam adıyla görsele bağlar. Eşleşmeyen item adı ve adedi korunur, görsel yerinde çizgi görünür. [Görsel kaynakları ve simge listesi](docs/ARTWORK.md)


**Tarayıcıda aç** düğmesi, aynı bilgisayardaki varsayılan tarayıcıyı açar. Adres yalnızca yerel bilgisayarda çalışır. Tarayıcıyı kapatabilirsin, Windows uygulaması takibe devam eder. Uygulamayı kapatırsan bağlantı sona erer. Sonraki açılışta düğmeyi yeniden kullan.

- **Farmlar** aynı canavar ve bölgeyi tek başlıkta toplar. Büyük ve küçük harf farklarıyla gereksiz boşlukları yok sayar. Farklı notlar aynı farm altında ayrı turlarda gösterilebilir. Arama bir notla eşleştiğinde o farmın seçilen tarihlerdeki tüm turlarını gösterir.
- Bugün, son 7 gün veya son 30 gün için oturum başlangıçlarını filtrele. Süre, item sayısı, toplam coin, item/saat veya coin/saat ile sırala. **Detaylar** her itemin adedini, saatlik adedini, fiyatsız miktarını ve bilinen değerini gösterir. Altındaki oturumları **Rapor** ile aç.
- **Canlı takip** bölümünde karakter seçerek kayıtları süz. **Toplamlar** itemleri birleştirir. **İnceleme** ile şüpheli satırları kontrol et. Kalem simgesiyle yanlışları düzeltebilir, **Kayıt ekle** ile eksikleri girebilirsin.
- **Geçmiş** bölümünde bitmiş bir oturumun kalem simgesiyle canavar, bölge ve notunu değiştirebilirsin. Önceki sürümden gelen adsız oturumlar **İsimsiz farm** altında görünür. Ad verdiğinde droplar yeni başlığa geçer.
- **CSV aktar** açık raporun tamamını UTF-8 olarak dışa aktarır. Dosya karakter adlarını, farm bilgilerini ve notları içerebilir.

Kaynak arşivini açıp [örnek paneli](src/Panel.html) tarayıcıda çalıştırarak dört kurgusal oturumu inceleyebilirsin. Panel dosyasıyla birlikte `src/assets` klasörünü de koru. Derlenmiş uygulamaya tüm görseller dahildir. Örnek karakterler ve fiyatlar kurgusaldır. Dosya önizlemesinde kişisel günlüğe erişim yoktur.

![Örnek verilerle canlı panel](docs/live.png)

## Mor parti bildirimleri

0.16 aynı anda iki farklı satırda beliren aynı bildirimi ayrı işler. Sabit kalan, kayan veya kısa süre kaybolan bir satırı yeniden saymamak için konum ve metin karşılaştırılır. İlk kare başlangıç kabul edilir. Hiç değişmeden aynı yerde birbirini izleyen iki aynı mesaj tek görünebilir. Eski sürümlerde konum kaydı yoktur. Eski onaysız parti bildirimlerinde aynı karakter ve eşyanın en fazla 4 saniye arayla yinelenmesi, ilk kayıttan itibaren en çok 6,5 saniyelik aralıkta olası tekrar olarak ayrılır. Gerçekten peş peşe düşen bir eşya da bu gruba girebilir. Bu işlem eski günlük dosyasını değiştirmez.

**İnceleme** bölümünde olası tekrarları ve belirsiz okumaları kontrol edebilirsin. Bu satırlar hızlı toplamı etkilemez. Bildirim sayısı envantere giren toplam adet değildir.

**Mesaj kalıbı → Parti dropları** düğmesi `{player} got {item}` kalıbını seçer. Parti üyelerini yazıp **Kalıbı kaydet** düğmesine bas. Bu ayarlar bilgisayarda kalır. Her yeni turda canavar ve konumu seçip **Takibi başlat** yeterli. Günlüğü oyunun içinde açık tut.

Bu modda sağ alttaki mor satırlar Windows’un yerel metin tanıma özelliğiyle okunur. Bir satır kayarken konumu ve farklı okumaları karşılaştırılır. Eşleşen parti adı tercih edilir. Büyük I ile küçük l karıştığında yalnızca parti listesinde tek bir eşleşme varsa listedeki yazım kullanılır. Seçilen okumanın ham metni kayıtta korunur. Harici yapay zekâ hizmeti veya sürekli sohbet bağlantısı gerekmez.

Örneğin `Picked up Potion of Soul` ve `Nova got Potion of Soul` peş peşe geldiğinde yalnızca karakter adı olan satır bildirim oluşturur. **Drop bildirimi** sayacı ve tarayıcıdaki **Adetsiz bildirimler** tablosu, miktar yazmayan bu satırları gösterir. Bunlar kesin adet ve gelir hesabına katılmaz. **İnceleme** bölümünde özgün okumayı görebilir ve miktar biliniyorsa kaydı onaylayabilirsin. Coin, hasar ve tüketim satırları bu özete eklenmez. Oyun içi paneller, hızlı kaydırma veya farklı yazı renkleri kayıt kaybına yol açabilir.

## Yoğun farmda okuma

1. Karakter adının başından adedin sonuna kadar tüm satırı kapsa. Sağ altta mümkünse 8–12 tam satır görünsün. Hasar satırları aynı alandaysa metin akışını izlemeye yardımcı olur. Mini harita ve hareketli simgeler alan dışında kalsın.
2. Dişli simgesinden **Mesaj kalıbı → Parti üyeleri** alanına 1–8 adı virgülle ayırarak yaz. Adı tam eşleşmeyen bir karakterin dropları incelemeye gider. Boş liste tüm adları kabul eder. Büyük ve küçük harf farkı göz ardı edilir.
3. Otomatik mod yaygın hasar, HP, MP ve deneyim mesajlarını ayıklar. Gerçek bir drop satırı farklı görünüyorsa **Deneme satırı** ile kalıbını doğrula. Özel kalıp varsayılan eşleştirme ve savaş filtresinin yerini aldığından sadece droplara özgü sabit ifadeleri kullan.
4. Varsayılan büyütme 2×. Küçük metinlerde isteğe bağlı 3× seçeneğini önizleme ile karşılaştır. Çok büyük alanlarda okunabilir boyut sınırı nedeniyle büyütme azaltılır.

Önceki ve yeni görüntüdeki ortak satırlar kaymayı belirler. Aynı satır görünür kaldığında yeniden sayılmaz. Ortak satır bulunamazsa **Drop kaçmış olabilir** uyarısı 10 saniye görünür. Yakalanabilen yeni adayları **İnceleme** sekmesinde kontrol et. Arada gelip kaybolan satırları sonradan kurtarmak mümkün değildir. Tamamen özdeş görüntülerde yeni olay algılanamayabilir.

Boşta tekrarlı OCR işlemini atlamak için son görüntünün gri tonları yalnızca bellekte karşılaştırılır. Tek seferde bir okuma çalışır. Aşırı yükte gerçek hız düşebilir. Tamir sayacı ve süreler saniyede bir güncellenir. Parti adları yerel ayarlarda tutulur.

### Tekrarlanabilir yoğunluk denemesi

`./build.ps1 -FlowTest` sentetik 20 saniyeyi hızlandırılmış olarak işler. 10 görünür satır, saniyede 20 satır ve 200 ms örnekleme aralığıyla 101 görüntü üretilir. Dört kurgusal karakterin 40 drop satırı 360 diğer satırla karışır. Otomatik ve özel kalıp modlarında ad, item, adet, yanlış eşleşme ve tekrarlar denetlenir. Ayrıca 20 değişmeyen karenin OCR çağrısı üretmediği doğrulanır. Bu testte tek bir yazı tipi, arka plan ve item biçimi kullanılır. Gerçek oyun yazısını ve canlı ekran yakalama gecikmesini ölçmez.

## Mesaj kalıbı

Otomatik tanıma örnekleri aşağıdadır. Bunlar gerçek oyun ekranıyla henüz doğrulanmamış test verileridir.

~~~text
Nova has obtained [Magic Stone] x2
Echo picked up Silver Gem x3
Luna [Blue Box] x5 aldı
~~~

Satırlar farklıysa **Mesaj kalıbı → Özel kalıp** alanında oyundaki sabit metni ve noktalama işaretlerini aynen bırak. Değişen alanlara `{player}`, `{item}` ve varsa `{qty}` yaz. Örneğin `{player} obtained [{item}] x{qty}`. Oyundaki satırı deneme alanına yapıştırıp sonucu kontrol et ve kalıbı kaydet. Özel kalıp etkinse otomatik eşleştirme yerine o kalıp kullanılır. Otomatik tanımaya dönmek için kalıbı boşaltıp kaydet.

- Okunamayan adetler ve kuşkulu satırlar onaylanmadan toplamlara girmez. Her OCR hatası otomatik fark edilemez.
- **Fiyat listesi** elle girilen tam birim coin değerlerini kullanır. Fiyatsız kayıtlar item adedine dahildir. Değer tahminleri yalnızca birim fiyatı bilinen onaylı kayıtlara dayanır. Geçmiş oturumlar yeni fiyatlardan etkilenmez.
- Saatlik değer, bilinen toplam coin değerinin toplam takip süresine bölünmesiyle hesaplanır. İnceleme bekleyen satırlar ve duraklatılan süre hariçtir. Alan kapandığında sayaç ilerleyebileceği için ara verirken duraklat. Günlük ve son yedi günlük geçmiş, bitmiş oturumları başlangıç tarihine göre gruplar.
- Satış, vergi, envanterden çıkış ve oyun içi pazar takibi yoktur.

## Sınırlar ve gizlilik

Windows'un yerel OCR motoru, .NET Framework 4.8 ve bir OCR dili gerekir. Windows 11 x64 üzerinde sentetik renkli satırlarla sınanmıştır. Gerçek oyun yazısı, ekran ölçeği ve çoklu monitör davranışı için kullanıcı doğrulaması gerekir. Çok hızlı kayan metinler, üst üste binen pencereler, satır kaymaları, iki satıra bölünmüş mesajlar ve tamamen aynı görüntüye yol açan tekrarlar eksik veya fazla kayda yol açabilir.

**Pencere** modunda Windows Graphics Capture yalnızca seçilen Knight Online penceresine bağlanır. Windows’un yakalama çerçevesi görünebilir. Uygulama oyun görüntüsünden günlük ve varsa sayaç alanını bellekte keser. OCR sadece bu bölgelerde çalışır. Oyun penceresinin önüne başka uygulamalar açabilirsin. Başka uygulamaların içerikleri oyun karesine eklenmez. Pencere aynı boyutta taşınırsa seçim onu izler. Çözünürlük, arayüz yerleşimi veya ölçek değişirse alanı yeniden seç.

Oyun görüntü üretmiyorsa, küçültüldüyse veya yakalama engellenmişse mesaj kaçabilir. Küçültülen oyunu geri getirince Sonar aynı pencereden yeni görüntü bekler. Yeni başlangıçta ekranda kalan eski mesajlar yeniden sayılmaz. Oyunun kendi içindeki menüler günlüğü örtmemeli. Oturum süresi okuma beklerken ilerleyebilir. Ara verirken takibi duraklat.

**Mesaj kalıbı → Knight Online penceresini arka planda oku** ayarı başlangıçta açıktır. Pencere yakalama için Windows 10 sürüm 1903 veya üzeri gerekir. Özellik kullanılamazsa kendiliğinden masaüstü okumaya geçilmez. Takibi duraklatıp bu ayarı kapatırsan önceki **Ekran** modu yalnızca görünen masaüstü alanını izler. Bu modda günlük başka pencerelerin altında kalmamalı. Kaynak değişikliğinde alanı yeniden seç.

Ekran görüntüleri bellekte işlenir. Uygulama bunları diske yazmaz, ağa göndermez. Oyun belleği veya ağ trafiği okunmaz, oyuna girdi gönderilmez. Tarayıcı paneli 127.0.0.1 üzerinde rastgele bir port ve geçici erişim anahtarı kullanır. Panel adresini paylaşma. Mesaj kalıbına uyan satır metni, karakter adları, farm bilgileri, ayarlar ve fiyatlar yerel olarak `%LOCALAPPDATA%\Sonartech\ItemTakip\Data` klasöründe tutulur. Günlük şifreli değildir. Rapordan kaldırılan satır işlem geçmişinde kalır. Uygulamayı kapattıktan sonra kişisel kayıtları ayrıca yönetebilirsin. Otomatik bulut yedeklemesi yoktur.

## Kurulum ve kaldırma

![SONARTECH kurulum ekranı](docs/setup.png)

Hedef klasör `%LOCALAPPDATA%\Programs\SONARTECH\Sonar Item Takip`. Orijinal 0.9, 0.10, 0.11, 0.12, 0.13, 0.14 veya 0.15 sürümünü güncellemek için uygulamayı kapatıp yeni pakette **Güncelle** düğmesine bas. 0.16 eski kayıtları okur. Giderli kayıtlar 0.11 ve daha eski uygulamalarda açılmaz. Önceki sürüme dönmek istiyorsan ilk kullanım öncesinde veri klasörünü yedekle. Kurulum tanımadığı uygulama dosyasını değiştirmez. Otomatik başlangıç ve sistem servisi eklenmez. Kaldırmak için uygulamayı kapat, aynı kurulum paketini açıp **Kaldır** seçeneğini kullan. Kullanıcı kayıtları korunur. Taşınabilir kopya ayrı çalıştırılabilir.

## Kaynaktan derleme

Windows x64, PowerShell, yerleşik .NET Framework C# derleyicisi ve Windows WinMetadata dosyaları gerekir. Paket indirme adımı yoktur.

~~~powershell
.\build.ps1 -Test -Preview
~~~

Derleme çıktısı `out`, geçici test verileri `build` altındadır. Denemeler gerçek oyun penceresine bağlanmaz. Sentetik OCR satırları, tekrarlı kayıtlar, kapanma sonrası kurtarma, 10.000 satırlık geçmiş, CSV, ekran çizimleri ve izole klasöre kurulum sınanır. Node.js varsa ek olarak `node tests/PanelTests.js` ile tarayıcı panelinin örnek veri testlerini çalıştırabilirsin. Eski orijinal uygulama dosyaları varsa `-Previous09`, `-Previous10`, isteğe bağlı `-Previous11`, `-Previous12`, `-Previous13`, `-Previous14` ve `-Previous15` parametrelerine mutlak dosya yollarını vererek yalıtılmış güncelleme ve geri alma testlerini de çalıştırabilirsin. Klasik derleyiciyle yapılan farklı derlemelerin özetleri farklı olabilir.

[Ürün ve test planı](docs/PLAN.md)

Bağımsız bir SONARTECH projesidir. Knight Online ile resmî bağlantısı yoktur.
