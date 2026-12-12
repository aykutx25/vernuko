# Değişiklik Günlüğü

Biçim: [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/). Sürümleme: [SemVer](https://semver.org/lang/tr/).

## [Satış sitesi] — 2026-12-12 — Yeniden tasarım ve panelden sürüm yayınlama (tema 1.5.0, eklenti 1.8.0)

Programların sürümü değişmedi (0.18.0). Satış sitesinin teması baştan tasarlandı ve programın yeni sürümü artık WordPress yönetim panelinden yayınlanıyor.

### Değişti — tema 1.5.0
- **Yeni tasarım:** tanıtım görsellerinin dili (lacivert zemin, sarı fiyat bandı, simgeli özellik listeleri). Gölge, renk geçişi, yuvarlak kart ve hap rozet kaldırıldı.
- **Üç program en üstte:** ana sayfanın başlığı Randevu, Stok ve Teknik Servis adlarıdır; birine basınca tanıtım, altı özellik, ekran görüntüsü ve fiyat bandı o programa geçer. `/#stok` ve `/#teknik-servis` doğrudan açar.
- **Gerçek ekran görüntüleri:** çizilmiş "gün ekranı" yerine programın Windows'taki 13 gerçek ekran görüntüsü (demo verisiyle).
- **Program sayfaları:** yeni `/randevu/` sayfası; üç sayfada da ekran turu, "Üç programda da olanlar", "Yapmadıkları", indirme düğmesi ve fiyat fişi.
- **Cihazlar:** "Windows 10 ve 11: Şimdi; iPhone ve iPad, Android, Mac: Yakında" bölümü; sorular ve alt bölüm aynı bilgiyi verir.
- **Fiyat listesi:** üç programın aylık ve yıllık fiyatı tek tabloda; fiyatlar yine mağazadan ya da eklentiden okunur.
- **Sayfalar temayı izler:** kurulum düğmesinin oluşturduğu sayfalar temadaki desene bağlanır. Eski sayfalar için kurulum sayfasında **"Bu sayfaları güncel içeriğe geçir"** düğmesi ve "Sayfaların içeriği" hazırlık satırı.
- **Kaldırıldı:** `vernuko/pano` bloğu ve `[vernuko_pano]` kısa kodu; `giris`, `veri`, `is-gunu`, `meslekler`, `fiyat`, `programlar`, `kapanis` desenleri.

### Eklendi — lisans eklentisi 1.8.0
- **Vernuko Lisans › Sürümler:** kurulum dosyası, tam paket ve `releases.win.json` tarayıcıdan yüklenir, listeyle karşılaştırılır (boyut ve SHA256/SHA1) ve tek düğmeyle yayınlanır. Yeni listenin anmadığı eski paketler silinir.
  - Dosyalar sunucunun yükleme sınırının altında parçalar halinde gider; kopan bağlantıda kaldığı yerden sürer.
  - Yalnızca `…-Setup.exe`, `…-full.nupkg` / `…-delta.nupkg` ve `releases.win.json` kabul edilir; içerikleri de denetlenir.
- **`wp-config.php` satırı gerekmez:** `VERNUKO_LICENSE_RELEASES_DIR` tanımlı değilse eklenti kendi klasörünü kullanır (`wp-content/uploads/vernuko-surumler-<rastgele>/`, `.htaccess` ile kapalı). Satır tanımlıysa o klasör kullanılmaya devam eder.
- **Tek kurulum dosyası üç programa yeter:** Stok ve Teknik Servis'in indirme düğmesi ve güncellemeleri ortak klasörden gelir. Programın kimliğiyle açılmış alt klasörde dosya varsa o program için o önceliklidir (eski kurulumlar bozulmaz).
- İndirme düğmesinin altındaki yazı ortak dosyada program adı yerine "Sürüm X, NN MB" der.

### Düzeltildi
- Stok ve Teknik Servis sayfaları, dosya yalnızca ortak klasördeyken "kurulum dosyası henüz yayınlanmadı" diyordu.
- Güncelleme adresi klasördeki her düz adlı dosyayı veriyordu; artık yalnızca Velopack'in dosya türlerini verir.

### Derleme
- CI'ın `vernuko-installer-ci` artefaktına tam paket ve `releases.win.json` eklendi; Sürümler sayfası bu gerçek dosyalarla prova edildi.
- CI eklentinin yeni `tests/releases-test.php` testlerini çalıştırır.

### Bilinen eksikler
- Sürümler sayfası yalnızca yerel sunucuda denendi; gerçek barındırmanın yükleme sınırları ve hızı denenmedi.
- Kurulu bir Windows programının bu siteden gerçek bir güncelleme alması denenmedi.
- Temanın yeni blokları blok düzenleyicide gözle denetlenmedi.

## [Satış sitesi] — 2026-12-12 — Tek düğmeli kurulum, WooCommerce mağazası ve Stripe (tema 1.4.0, eklenti 1.7.0)

Programların sürümü değişmedi (0.18.0). Değişen satış sitesi: WordPress teması ve lisans eklentisi. Satış artık WooCommerce üzerinden yapılabilir ve ödemeyi "Payment Plugins for Stripe WooCommerce" eklentisi alır; siteyi kurmak birkaç düğmeye indi.

### Eklendi — tema 1.4.0
- **Görünüm › Vernuko kurulumu:** tek düğme menülerin bağlandığı sayfaları oluşturur, kalıcı bağlantıları ve saat dilimini ayarlar, sayfa adreslerini lisans eklentisine yazar. Var olan sayfalara ve ayarlara dokunmaz.
- **Satıcı bilgileri formu:** unvan, adres, şirket sicil numarası (Companies House ya da MERSİS), vergi numarası, e-posta, telefon. Alt bölüm ve yeni **Destek** sayfası (`/destek/`) buradan okur; şablon düzenlemek gerekmez.
- **"Satışa hazır mı?" listesi** ve deneme e-postası düğmesi: https, sayfalar, satıcı bilgileri, yasal metinler, imza anahtarları, ürünler, ödeme yöntemi, kurulum dosyası.
- **Mağaza modu (WooCommerce etkinse):**
  - Fiyat fişi mağazanın lisans ürünlerini gösterir; düğme ödeme sayfasını o tek lisansla açar.
  - Kurulum sayfasındaki form her program için yıllık ve aylık satış ve yenileme ürünlerini oluşturur, yeni mağazada para birimini ve Türkçe sayı biçimini ayarlar.
  - Kurulum düğmesi mağazanın şartlar ve gizlilik sayfalarını bağlar ve WooCommerce'in sipariş ilişkilendirme özelliğini kapatır (açıkken her ziyaretçiye ilk sayfada `sbjs_` çerezleri yazılıyordu).
  - Ödeme sayfasında ülke Türkiye seçili gelir; lira "TL" olarak yazılır.
  - Çerez politikası ve KVKK taslakları WooCommerce'in ve Stripe'ın çerezlerini ve Stripe'a giden bilgiyi yazar; alt bölümdeki cümle "kart ödemesini Stripe alır" der.

### Eklendi — lisans eklentisi 1.6.0 ve 1.7.0
- **1.7.0 — WooCommerce:**
  - Yalnızca lisans içeren sipariş, ödeme alınınca kendiliğinden "Tamamlandı" olur.
  - Hesap açmadan alan müşteri `/lisanslarim/` sayfasına e-posta bağlantısıyla girip yenileyebilir; yenileme ürünü yalnızca lisansın sahibi olan hesapla ya da e-postasını bu yolla kanıtlamış ziyaretçiyle sepete girer.
  - Birden çok yenileme süresi (yıllık, aylık) için ayrı **Yenile** düğmeleri.
  - Lisans e-postasının konusu "Vernuko lisans anahtarınız"; yenilemede "Vernuko lisansınız yenilendi" ve yeni bitiş tarihi.
  - İmza anahtarları eksikse sipariş "Hazırlanıyor"da kalır ve siparişe not düşer.
- **1.6.0 — kendi satın alma sayfasında Stripe:** müşteri Stripe'ın ödeme sayfasında öder; lisans yalnızca Stripe "ödendi" dediğinde oluşur (gizli anahtarla sorularak ya da imzası doğrulanan webhook ile). WooCommerce kullanan sitede bu yol kullanılmaz; kod duruyor.

### Düzeltildi
- Kurulum düğmesi kalıcı bağlantıları değiştirdiği istekte yeniden yazma kurallarını eksik kaydediyordu; WooCommerce'in "sipariş alındı" sayfası 404 veriyordu. Kurallar artık bir sonraki istekte baştan kuruluyor.
- `robots.txt` içinde ikinci bir `User-agent: *` grubu oluşuyordu; satır var olan gruba ekleniyor.
- Stripe eklentisinin kart ayarları hiç kaydedilmemişken ödeme sayfasında kart seçeneği başlıksız görünüyordu. Kurulum düğmesi seçeneği "Kredi / banka kartı" başlığıyla kaydediyor; hazırlık listesi kaydedilmemişse uyarıyor.

### Bilinmesi gereken
- **Sitenin "hiçbir sayfa dış sunucudan bir şey yüklemez" vaadinin bir istisnası var:** sepet ve ödeme sayfalarında Stripe eklentisi Stripe'ın betiğini yükler ve Stripe çerezleri yazılır (ölçüldü: `js.stripe.com`, `m.stripe.network`, `m.stripe.com`, `r.stripe.com`). Öteki sayfalarda dış istek ve çerez yok.

### Testler
- Eklenti: `core-test.php` 73, `sales-test.php` 195 (20'si yeni WooCommerce kontrolleri), `appstore-test.php` 139 kontrol.
- Boş bir WordPress 7.2 (Türkçe, MariaDB 10.11, PHP 8.3) üzerinde baştan sona, yönetim ekranlarından: WooCommerce 11.3.2 ve Stripe eklentisi 4.0.22 kuruldu, iki zip yüklendi, kurulum düğmesi ve ürün formu çalıştırıldı; konuk müşteri satın aldı, anahtarı aldı, etkinleştirdi, yeniledi; iadeler lisansı geri aldı ve durdurdu. Ayrıntı: iki README'nin "Neler denendi" bölümleri.
- **Denenmedi:** gerçek bir Stripe hesabıyla kart ödemesi (ödeme, kart eklentisinin yaptığı `payment_complete` çağrısıyla bildirildi), Stripe hesabının Türk lirasıyla tahsilat yapıp yapamadığı, gerçek barındırma (Apache/LiteSpeed, MySQL), gerçek e-posta gönderimi.

## [0.18.0] — 2026-12-10 — iPhone/iPad: lisans App Store aboneliğinin kendisi, site gerekmez

iPhone/iPad uygulaması artık siteye ya da lisans sunucusuna bağlanmaz. Aboneliği Apple satar, yeniler ve iade eder; kimin abone olduğunu cihazın üzerinde Apple'ın StoreKit'i söyler. Site kapalı olsa da satın alma, yenileme ve geri yükleme çalışır. Windows programı, lisans anahtarları ve lisans sunucusu değişmedi.

### Değişenler — iPhone/iPad
- **Lisans kararı cihazda verilir.** StoreKit 2, Apple'ın imzasını kendisi doğrular ve aboneliğin durumunu bildirir; uygulama bunu lisans durumuna çevirir (`Vernuko.Licensing/StoreSubscription.cs`). Vernuko'ya ne satın alma bilgisi ne cihaz kimliği gider.
- **Abonelik Apple Hesabına bağlıdır:** aynı Apple Hesabının bütün iPhone ve iPad'lerinde geçerlidir. Önceki "bir iPhone ve bir iPad" sınırı kalktı; cihazları Apple yönetir.
- **Kendiliğinden güncellenir:** açılışta, her girişte, uygulama açıkken birkaç dakikada bir ve Apple bir değişiklik bildirdiğinde (yenileme, onaylanan "Satın Almadan Önce Sor", iade). Kimin oturum açtığına bakılmaz.
- **İnternet yokken:** dönem bitmiş ama yenileme cihaza ulaşmamışsa kayıt ekleme 3 gün daha açık kalır. Apple'ın ödeme için tanıdığı ek süre aynen uygulanır.
- **İade ve bitiş:** iade edilen ya da biten abonelik salt-okunura döner, kayıtlar silinmez; Lisans ekranında teklif yeniden görünür.
- **Lisans ekranı:** abonelik etkinken "Bu Apple Hesabının aboneliği bu cihazda etkin" yazar ve satın alma düğmesi gizlenir. "Satın alımları geri yükle" üç durumu ayrı söyler: abonelik bulunamadı, App Store'dan alınamadı, abonelik süresi doldu.
- **"Lisans anahtarım var" bölümü kalktı** (App Store derlemesinde denetleyecek sunucu yok).
- **Saat koruması:** saat geri alınarak bitmiş dönem geri getirilemez; yanlışlıkla ileri alınmış saat, Apple'ın imzaladığı güncel bir yanıtla kendiliğinden düzelir.
- **Gizlilik bildirimi:** `PrivacyInfo.xcprivacy` artık "veri toplanmıyor" der. App Store'daki gizlilik etiketi **Data Not Collected** olmalı.
- **Abonelik grupları:** her program kendi abonelik grubunda olmalı (üç grup). Tek grupta bir programa abone olmak ötekinin aboneliğini sona erdirir. Belgedeki önceki "tek grup" tarifi düzeltildi.

### Kurulumda kalkan adımlar
- App Store Connect'te In-App Purchase anahtarı oluşturmak ve sitenin `wp-config.php` dosyasına girmek.
- GitHub'da iPhone derlemesi için `VERNUKO_LICENSE_SERVER_URL` ve `VERNUKO_LICENSE_KEYS` (Windows yayını için hâlâ gerekir).
- App Store incelemesi sırasında sitenin açık olması.

App Store Connect yine de herkese açık bir **gizlilik politikası** ve **destek** adresi ister; bunlar herhangi bir sayfa olabilir, uygulama lisans için o sayfalara bağlanmaz.

### Teknik
- StoreKit 2'nin yalnızca Swift arayüzü olduğu için küçük bir Swift köprüsü eklendi: `src/Vernuko.Mobile.iOS/StoreKit/VernukoStore.swift`, `tools/ios-storekit-shim.sh` ile statik kitaplığa derlenir ve uygulamaya bağlanır. İstekler yoklanarak okunur; yerel kod .NET'e geri çağrı yapmaz.
- `LicenseService`, `IStoreLicense` arayüzünü uygular (uzak sözleşmeye girmez) ve lisans anahtarıyla aboneliği birleştirir: kayıt eklemeye izin veren geçerlidir.
- CI: Mac işi önce Swift köprüsünü derler; cihazdaki öz-denetime "App Store bağlantısı (StoreKit)" adımı eklendi (9 adım).
- iOS derlemesi: .NET 10.0.16 çalışma zamanı paketindeki `.dylib` dosyalarının kendi imzası simülatör derlemesini `codesign` adımında durduruyordu ("timestamps differ by 182 seconds"). Derleme bu imzaları uygulama imzalanmadan önce kaldırır.
- Eklentideki App Store uç noktası duruyor ama uygulama onu çağırmıyor; eklenti sürümü değişmedi (1.5.1). Tema 1.3.3: KVKK taslağı iPhone/iPad uygulamasının veri göndermediğini söyler.

### Testler
- Çekirdek: 356 test (14 yeni: abonelik değerlendirmesi, deneme, iade, çevrimdışı süre, saat koruması, başka programın aboneliği).
- iPhone/iPad ekranları: 88 test (lisans ekranı yeni düzene göre yeniden yazıldı: satın alma, geç bildirilen satın alma, onay bekleyen, vazgeçilen, başarısız, geri yükleme, kimse girmeden yenileme ve iade, yetkisiz kullanıcı).
- iOS simülatörü (GitHub macOS, iPhone 17 ve iPad Air 11 inç): Swift köprüsü simülatör ve cihaz derlemesine bağlandı; öz-denetim iki cihazda da 9/9 adım geçti, StoreKit adımı dahil. Cihaz derlemesi (ios-arm64, imzasız) geçti.
- **Denenmedi:** gerçek App Store ya da sandbox satın alması, TestFlight, gerçek cihaz. Simülatörde Apple Hesabı ve tanımlı ürün yok; StoreKit'in gerçek yanıtları ilk kez TestFlight'ta görülecek.

## [0.17.1] — 2026-12-03 — Genel denetim: hata ve güvenlik düzeltmeleri

Projenin tamamı (Windows programı, iPhone/iPad uygulaması, lisans eklentisi, derleme işleri) altı ayrı denetimle tarandı. Bulguların her biri kodda doğrulandı; düzeltilenlerin çoğuna, düzeltme olmadan başarısız olan bir regresyon testi yazıldı. Yeni özellik yok.

### Düzeltmeler — bütün sürümler
- **Kilit ekranı:** kilit ekranında oturum sona erince (çok sayıda yanlış parola, hesabın kapatılması) açık sayfa kilidin arkasında görünür kalıyordu. Artık aynı adımda giriş ekranına dönülür.
- **"Kaydet" ikinci bir kayıt açıyordu:** Hizmetler, Prim kuralları, Onam formları ve Ürünler'de liste yenilenince ya da kritik stok süzgeci açılınca "Kaydet" düzenlenen kaydı güncellemek yerine kopyasını oluşturuyordu.
- **Okunamayan tutar 0 sayılıyordu:** Satış, İade, Mal kabul ve Sayım'da okunamayan tutar ve adetler artık mesajla durur. Çok büyük bir sayı (ör. fiyat alanına okutulan barkod) hata yerine "Tutar çok büyük" mesajı verir.
- **İade:** iadeden sonra satış yeniden yüklenir; ikinci dokunuş ikinci bir iade oluşturmaz.
- **Randevu:** taşıma sırasında düzenlenen not ve görüşme bağlantısı kaydedilir; süren (Başladı) bir randevu iptal edilebilir.
- **Çalışma saatleri:** bir günün saatini değiştirmek öğle arasını silmiyor.
- **Ters kayıt:** ürün satışının ters kaydı malı ve primi geri alır; hediye kartı satışının ters kaydı kartı iptal eder (kart kullanıldıysa reddedilir); Stok satış/iade satırları ters kayıt yerine iade akışına yönlendirir.
- **Teknik Servis:**
  - İade edilen kapora fişte sayılmaya devam ediyordu.
  - Onarılmadan teslim edilen fişteki parçalar stoğa geri dönmüyordu.
  - Yazılan Tespit / Yapılan işlem / Teslim alan alanları başka bir düğmeye basınca siliniyordu.
  - Cihaz şifresi başka bilgisayara geri yüklemeden sonra okunamıyordu; artık kurtarma anahtarıyla açılır ve salt-okunur modda da görülebilir.
  - **Teslimde kalan tutardan fazla ödeme reddedilir.** Tam tutar yazılıp kapora unutulunca fazlası müşterinin hesabına sessizce alacak yazılıyordu.
  - Cihaz ikinci kez "Hazır" yapıldığında müşteriye mesaj yeniden gider (ilk mesajın anahtarı ikinciyi yutuyordu).
- **Arama ve sıralama:** servis fişi ve satış numarası araması büyük/küçük harfe bakmaz. Müşteri, ürün ve tedarikçi listeleri Türkçe alfabe sırasındadır (Ç, İ, Ö, Ş, Ü ile başlayanlar Z'den sonra geliyordu; çok müşterili işletmede ilk sayfada hiç görünmüyorlardı).
- **Rapor:** "Toplam açık bakiye" müşterilerin borçlarının toplamıdır; bir müşterinin alacağı (kapora) başka müşterinin borcundan düşülmez. Borçlu listesiyle aynı sonucu verir.
- **Gün sonu:** kartta, tutarların satış ve iade fişlerinden geldiği, sonradan alınan veresiye ödemelerinin ve kaporaların Kasa sayfasında olduğu yazıyor (rakamlar değişmedi).
- **Yedek:**
  - Geri yüklemede dosya kopyalama yarıda kalırsa önceki müşteri dosyaları yerine konur; yedek, diskte eksik olan müşteri dosyalarının sayısını bildirir.
  - Windows hesabı saklanan anahtarları açamadığında kurtarma anahtarı yedekleri, dosyaları ve gizli notları yeniden açar.
  - Başlığı bozuk yedek "bozuk" mesajı verir (hata ile kapanmaz).
  - Ortak bir yedek klasöründe (aynı OneDrive, NAS) başka kurulumun yazmakta olduğu yedek silinmez.
- **Lisans:**
  - Deneme başlangıç kaydı silinince deneme sonsuza uzuyordu.
  - Açık bırakılan program lisansın bittiğini fark etmiyordu.
  - Sunucunun boş yanıtı (ara sunucu sayfası) denemeyi bitiriyor ya da programı düşürüyordu.
- **Gizli not** salt-okunur lisans modunda silinemez (diğer silme işlemleri gibi).

### Düzeltmeler — Windows
- Açılışta hata olursa program sessizce kapanmak yerine mesaj gösterir; açılamayan eşleştirme dosyası ne yapılacağıyla birlikte bildirilir.
- **Stok › Ürünler listesi:** 1366 piksel genişlikteki ekranlarda ürün adı sütunu 56 piksele iniyor, adlar "Bo…" diye kesiliyordu. Sabit sütunlar daraltıldı, sağdaki ürün bilgileri kartı 400'den 340 piksele indi; ürün adına en az 150 piksel kalır. "Kritik seviye" başlığı "Kritik" oldu. Aynı liste Randevu ve Teknik Servis'teki stok sayfasında da kullanılır.
- **Kasa ve Ödemeler › Günün hareketleri:** aynı genişlikte müşteri adı "Perak…" diye kesiliyordu; ada en az 120 piksel kalır.

### Düzeltmeler — iPhone ve iPad
- **Boşta kilit:** işletme ayarındaki süre dolunca telefon da kendini kilitler (Windows'taki gibi); arka plandan dönüşte hemen denetlenir.
- **Uygulamanın kapanması:** okunamayan dosya (iCloud'dan inmemiş, sağlayıcı hatası) ve hiçbir ekranın yakalamadığı hatalar artık mesajdır; uygulama açık kalır.
- **Seçilen dosyanın kopyası:** şifresiz geçici kopya iş biter bitmez silinir; boyut kopyalamadan önce denetlenir.
- **Yedek klasörü:** Windows'tan geri yüklenen yedekle gelen klasör yolu telefonda yedeklemeyi kalıcı olarak bozuyordu; telefonda yedekler her zaman uygulamanın kendi klasörüne yazılır.
- **App Store aboneliği:**
  - Yenileme, lisansı yönetme yetkisi olan kullanıcının girmesini beklemez (para zaten ödenmiştir); sunucuya ulaşılamazsa uygulama açıkken 30 dakikada bir yeniden denenir.
  - Sunucunun kesin olarak reddettiği işlem (süresi dolmuş, iade edilmiş, başka programa ait) kapatılır; her açılışta yeniden sorulmaz ve "sonra yeniden denenecek" denmez.
  - "Satın alımları geri yükle": App Store hatası ile "satın alma bulunamadı" ayrı mesajlardır; bütün dönemler en yeniden eskiye denenir.
- **Paylaşım sayfası:** dışa aktarılan fotoğrafta "Görüntüyü Kaydet" uygulamayı kapatıyordu (eksik izin metni); paylaşım sayfasını seçim yapmadan kapatmak hata sayılmıyor.
- **Dışa aktarılan dosyalar** cihazın iCloud yedeğine girmez.
- **Küçük düzeltmeler:** reddedilen rol değişikliğinde kutu eski role döner; rapor sayfası hangi dönemi gösterdiğini doğru işaretler; boşalan günde eski randevu ayrıntısı kalmaz; ürün listesi her yenilemede bir kez süzülür.
- **Uygulama hakkında:** metin düzeltildi (kaynak kodu AGPL-3.0 ile yayımlanır; App Store'dan inen uygulama Apple'ın standart kullanım koşullarına bağlıdır). Bileşenlerin telif ve lisans bildirimleri artık uygulamanın içinden okunabilir.

### Düzeltmeler — derleme işleri
- `release.yml`, lisans anahtarı olmayan bir derlemeyi yayımlamaz (böyle bir güncelleme bütün müşterileri salt-okunur moda düşürürdü). Bilerek anahtarsız derleme için depo değişkeni: `VERNUKO_RELEASE_WITHOUT_LICENSE_KEYS=true`.
- `ios-testflight.yml` lisans anahtarlarını denetler, günlükte sertifika sahibinin adını ve profil adını maskeler, imza dosyalarını her durumda siler; derleme numarası yeniden çalıştırmada çakışmaz.

### Bilerek değiştirilmeyenler
- İade tutarı, satışta ödenenle sınırlanmadı: veresiye sonradan Kasa'dan ödenmiş olabilir; sınır doğru iadeleri de engellerdi.
- Aynı ürünün iki cihazda aynı anda kaydedilmesi (son kaydeden kazanır) ve elle stok girişinin yanıt kaybolunca yinelenmesi: nadir, çoklu bilgisayara özgü durumlar; sürüm numaralı kayıt gerektirir.
- App Store işlem numarasının imzalı fiş (JWS) yerine düz numara olarak gönderilmesi: sunucu numarayı Apple'a doğrulatıyor; cihaz sayısı sınırı kötüye kullanımı sınırlar.

### Denenmeyenler
- iPhone/iPad'e özgü dosyalardaki değişiklikler (StoreKit, paylaşım sayfası, `Info.plist`) bu ortamda çalıştırılamaz; yalnızca GitHub'daki macOS işinde derlenir. Gerçek cihazda ve gerçek satın almayla denenmedi.
- `release.yml` ve `ios-testflight.yml` değişiklikleri çalıştırılmadı (etiket ve Apple hesabı gerekir).

## Lisans eklentisi 1.5.1 — 2026-12-03 — Güvenlik ve ödeme düzeltmeleri

### Düzeltmeler
- **App Store iadesi lisansı durdurur.** Uygulama yeni işlem göndermese de sunucu, lisans yenilenirken (`v1/refresh`) Apple'a aboneliğin son durumunu sorar (Get All Subscription Statuses; lisans başına en çok 24 saatte bir). İade lisansı bitirir, uygulama kapalıyken olan yenileme süreyi uzatır, abonelik başka bir programa geçtiyse bırakılan programın lisansı biter. Apple'a ulaşılamazsa hiçbir şey değişmez.
  - Kalan pay: iade edilen lisansın cihazdaki son imzalı belgesi, yenileme süresi ve çevrimdışı pay dolana kadar (en çok yaklaşık 21 gün) çalışabilir.
- **Ödenmiş sipariş silinebiliyordu.** Ödemesi başlatılmış siparişler 3 gün yerine 30 gün saklanır; günlük iş (WP-Cron) iyzico'ya sonucu sorar. Sağlayıcının onayladığı ama siteye kaydedilemeyen ödeme siparişler sayfasında kırmızı kutuda gösterilir ve yöneticiye bir kez e-posta gider.
- **Cihaz değişikliği sınırı:** bir lisans 30 gün içinde en çok `max(3, cihaz sayısı × 3)` kez yeni cihazda etkinleşir (kaldır/etkinleştir sırasıyla tek lisansın birçok cihazda kullanılmasına karşı). Yönetimde "Cihaz sınırını sıfırla" düğmesi var. Yeni hata kodu: 409 `license.device_limit`.
- **App Store abonesi cihaz değiştirince kilitli kalıyordu:** 21 gündür görülmeyen cihazın yeri kendiliğinden boşalır (yalnızca App Store lisanslarında).
- **Sandbox satın almaları** (App Review, TestFlight) 7 gün yerine Apple'ın dönemi + 24 saat geçerlidir ve yönetim listesinde "Sandbox" olarak işaretlenir.
- **İade/iptal edilmiş lisans** yenileme satın alınarak geri açılamaz (ödeme alınmadan reddedilir; dış satışta 409 `grant.cancelled`). İade edilen yenileme 7 gün bırakmaz.
- **Ödeme sağlayıcı anahtarları:** boş ya da örnek satırdan kalma değerlerle (`...`, `your-api-key`) sağlayıcı kapalı sayılır; yönetimde uyarı çıkar.
- **Test anahtarları canlı sitede etkisiz:** `VERNUKO_APPSTORE_API_BASE` ve `VERNUKO_APPSTORE_ROOT_CA` yalnızca `VERNUKO_APPSTORE_TEST_MODE` açıkken okunur; okunamayan sandbox ayarı kapalı sayılır; yönetim sayfası uyarır.
- **iyzico dönüş adresi** hız sınırlıdır ve yalnızca bekleyen iyzico siparişi için iyzico'ya sorar. Ödenen tutar olarak `paidPrice` karşılaştırılır.
- **Beklenmeyen hatalar** (ör. veritabanı) PHP hatası yerine 500 `server.error` yanıtı verir; günlüğe yalnızca hatanın yeri yazılır.
- **"Yenile" düğmesi** lisans anahtarını adres çubuğuna yazmaz (POST).

### Değişenler
- Veritabanı sürümü 1.5.1: `licenses.store_checked_at`, `licenses.sandbox`, `orders.checked_at`. Güncelleme kendiliğinden yapılır.
- Günlük WP-Cron işi: `vernuko_license_housekeeping`.
- **Testler:** `core-test.php` 73, `sales-test.php` 119, `appstore-test.php` 139 kontrol.

### Denenmeyenler
- Gerçek Apple, iyzico ve PayTR hesaplarıyla; gerçek bir WordPress kurulumunda (WP-Cron, e-posta, MySQL üzerinde tablo güncellemesi). Testler SQLite ve sahte sağlayıcılarla çalışır.
- Gerçek siteye karşı çalışan isteğe bağlı test (`VERNUKO_WP_KEY`) her çalıştırmada bir cihaz değişikliği hakkı kullanır.

## [0.17.0] — 2026-12-02 — iPhone ve iPad uygulaması

### Eklenenler
- **iPhone ve iPad için Vernuko** (Avalonia 12, .NET 10). Aynı üç program, Windows'la aynı view model'ler; ekranlar telefona ve tablete göre yeniden çizildi. Ayrıntı: [docs/MOBILE.md](docs/MOBILE.md).
  - **Ekranlar:** kurulum sihirbazı, giriş, ekran kilidi; Randevu, Stok ve Teknik Servis'in sayfaları; müşteri kartı; ödeme ve paket satışı pencereleri; Ayarlar.
  - **Gezinti:** iPhone'da alt sekmeler, iPad'de yan menü. Yatay iPad'de liste ve ayrıntı yan yana.
  - **Veriler:** yalnızca cihazda. Veritabanı iCloud cihaz yedeğine girmez. Şifreli yedekler Dosyalar › Vernuko › Yedekler'de durur; "Yedeği paylaş" ile iCloud Drive'a ya da Google Drive'a gönderilir. Geri yükleme kurulumda ya da Ayarlar'dan yapılır.
  - **iOS'a özgü parçalar:** anahtarlar Keychain'de; gizlilik bildirimi (lisans için cihaz özeti ve satın alma bilgisi; izleme yok); uygulama simgesi.
- **iPhone/iPad'de 7 günlük ücretsiz deneme, App Store'un ücretsiz deneme teklifiyle** (App Store kuralı). Windows'ta uygulamanın kendi 30 günlük denemesi kalır.
  - Telefonda uygulamanın kendi deneme sayacı yok (`LicensingOptions.TrialDays = 0`).
  - Abonelik yokken uygulama salt-okunur açılır; her ekranda "abonelik gerekir" uyarısı ve Lisans ekranına düğme bulunur.
  - Lisans ekranında yıllık ücret en belirgin yazıdır; altında "İlk 7 gün ücretsiz" ve "Ücretsiz denemeyi başlat" yer alır. "Aboneliği yönet" bağlantısı eklendi.
  - Gizlilik bildirimi lisans için gönderilen cihaz özetini ve satın alma bilgisini bildiriyor.
  - Lisansı olmayan telefon sunucuya deneme kaydı göndermez.
- **Öz-denetim** (`--self-check`): gerçek iOS'ta şifreleme, Keychain, veritabanı, kurulum, şifreli yedek ve yeni kuruluma geri yüklemeyi sınar. iOS simülatöründe iPhone'da ve iPad'de 8/8 adım geçti.
- **App Store içi satın alma:** Ayarlar › Lisans'ta programın yıllık aboneliği.
  - Uygulama işlem numarasını lisans sunucusuna gönderir. Sunucu Apple'a doğrulatır ve Windows'takiyle aynı imzalı lisansı verir (eklenti 1.5.0).
  - Satın alma, lisans gelene kadar App Store'da açık kalır; kaybolmaz.
  - Yenilemeler açılışta işlenir; satın alımlar geri yüklenebilir.
  - Başka yerden alınmış lisans anahtarı da girilebilir (kural 3.1.3(b)).
  - Gerçek bir satın almayla denenmedi: App Store Connect'te ürün ve anahtar gerekir.
- **CI:**
  - Linux işi iPhone/iPad ekranlarını çizer: 78 test; bağlama hatası, eksik ekran ya da taşma testi düşürür.
  - Yeni macOS işi uygulamayı simülatör ve cihaz için derler, iPhone ve iPad simülatöründe çalıştırır ve ekran görüntüsü alır. Görüntü, uygulama sayfanın açıldığını bildirince çekilir; boş (henüz çizilmemiş) kare yeniden çekilir. Sayfa açılmazsa ya da ekran boş kalırsa iş düşer.
- **App Store ekran görüntüleri:** elle çalıştırılan yeni iş ("App Store screenshots (iPhone/iPad)") üç demoyu iPhone 6,9" ve iPad 13" simülatöründe açar ve App Store'un istediği boyutlarda altı ekran çeker. Mağaza metinleri (ad, alt başlık, tanıtım, anahtar kelimeler, açıklama): docs/MOBILE.md › "Mağaza sayfası".
- **Tema 1.3.2:** KVKK aydınlatma metni taslağı iPhone/iPad lisansını ve App Store aboneliğini de anlatıyor.

### Düzeltmeler
- **Yedek:** aynı saniyede iki yedek alınınca (ör. kurulumdan hemen sonra günlük yedek, ardından "Şimdi yedekle") saklama kuralı az önce yazılan yedeği silebiliyordu. Artık yeni yazılan yedek hiç silinmez; bulut klasörü kopyası için de aynı kural geçerli. Windows'u da etkiliyordu; regresyon testi var.

### Telefonda henüz olmayanlar
Yazdırma, kamerayla barkod, kameradan fotoğraf, arka planda hatırlatma, cihazlar arası eşitleme, App Store Server Notifications (0.17.1 / eklenti 1.5.1: iade ve kapalıyken yenileme, lisans yenilenirken Apple'a sorularak en geç bir gün içinde görülür). Gerçek cihazda ve TestFlight'ta denenmedi.

## Lisans eklentisi 1.5.0 — 2026-12-02 — App Store satın almaları

### Eklenenler
- **`POST /wp-json/vernuko/v1/appstore`:** iPhone/iPad uygulaması App Store işlem numarasını, özetlenmiş cihaz kimliğini ve programı gönderir. Yanıt `v1/activate` ile aynıdır: aynı imzalı lisans belgesi, aynı hata biçimi. Ayrıntı: [eklenti README'si](wordpress/vernuko-license/README.md#app-store-iphoneipad-satışları-150).
  - İşlem Apple'ın App Store Server API'sine sorulur (ES256 JWT). Bulunamazsa ve sandbox açıksa (varsayılan) sandbox'ta aranır: App Review ve TestFlight.
  - Apple'ın imzası `x5c` sertifikasıyla, zincir eklentiye gömülü Apple Root CA - G3'e kadar doğrulanır.
  - Bundle ID, ürün, tür (otomatik yenilenen abonelik), iade ve bitiş tarihi denetlenir.
- **Lisans:** abonelik (Apple'ın `originalTransactionId`'si) ve program başına tek lisans; 2 cihaz (iPhone ve iPad), paket "App Store". Apple'ın dönem sonunda biter.
  - Yenileme süreyi Apple'ın yeni tarihine uzatır, hiç kısaltmaz.
  - İade edilen işlem lisansı durdurur.
  - Aynı işlem tekrar gelirse yeni lisans açılmaz.
- **Ürünler:** `vernuko.randevu.yillik`, `vernuko.stok.yillik`, `vernuko.servis.yillik`; `vernuko_license_appstore_products` süzgeciyle değiştirilebilir.
- **Ayarlar** `wp-config.php`'de: `VERNUKO_APPSTORE_ISSUER_ID`, `_KEY_ID`, `_PRIVATE_KEY`, `_BUNDLE_ID`, isteğe bağlı `_ALLOW_SANDBOX`. Eksikse uç nokta "App Store satışı bu sunucuda kurulu değil." der.
- Yönetim listesinde kaynak "App Store" görünür; arama `originalTransactionId`'yi de bulur.
- **Testler:** `tests/appstore-test.php` (82 kontrol, CI'da). `tests/dev-server.php` App Store ayarlarını `VK_APPSTORE_*` ortam değişkenlerinden alır. `tests/fake-apple-server.php` uçtan uca testler için sahte Apple sunucusudur.

### Henüz yok
- App Store Server Notifications: uygulama kapalıyken olan iade ve yenilemeler, uygulama işlemi bir sonraki gönderişinde görülür. (1.5.1'de değişti: sunucu Apple'a kendisi sorar.)
- Gerçek bir App Store satın almasıyla denenmedi.

## Satış sitesi (tema 1.3.1)

### Tema 1.3.1
- WooCommerce ödeme sayfası artık temanın logosunu ve "Sepete dön" bağlantısını gösteriyor. Önceden WooCommerce'in kendi üst bölümü düz "Vernuko" yazısı çıkarıyordu.

### Belgeler
- Eklenti README'sine "WooCommerce mağazasını açmadan önce" listesi eklendi: dil ve para birimi, ödeme yöntemi, sözleşme onay kutusu, ürün sayfası, adet, "Çok yakında" modundan çıkış.

## [0.16.1] — 2026-11-15 — Genel denetim: hata, görünüm ve güvenlik düzeltmeleri

Üç ayrı inceleme yapıldı: hata, güvenlik, görünüm. Her hata düzeltmesinin testi var. Toplam 301 test geçiyor, 2 test yalnızca Windows'ta çalıştığı için atlanıyor.

### Görünüm
- **Üst çubuk:** küçült/büyüt/kapat düğmeleri artık kullanıcı menüsüyle aynı hizada.
  - Önceden pencerenin en üstüne yapışıktılar; kullanıcı menüsü sola kaymış, sağı boş görünüyordu.
  - Aradaki ince ayırıcı çizgiyle ayrılıyorlar. Ekran testinde de çiziliyorlar.
- **Yazı kutuları:** yazılan metin, ipucu metninden 10 px sağda başlıyordu (iç boşluk iki kez uygulanıyordu). Düzeltildi.
- **Sekmeler:**
  - Seçili sekmenin kalın yazısı içeriğe de geçiyordu; sekmeli ekranlardaki bütün tablolar yarı kalın görünüyordu.
  - İki satıra taşan sekmeler tıklanınca yer değiştiriyordu.
- **Tablolar:** dar sütundaki metin "…" ile biter; tam metin, üzerine gelince açılan ipucunda görünür.
- **Satış ekranı:** "Satışı tamamla" 1366×768'de ekranın dışında kalıyordu. Toplam ve düğmeler artık kartın altına sabit.
- **Diğer ekranlar:**
  - Randevular dar pencerede okunur.
  - Ana sayfa tam genişlikte.
  - Kurulum sihirbazında "Devam" düğmesi her adımda aynı yerde.
  - Müşteri kartında düğme yükseklikleri eşit; "Arşivle" ile "Arşivden çıkar" aynı anda görünmez.
  - Menü öğeleri biraz daha kısa; seçili öğe görünür alana kaydırılır.
  - Personel sayfasının başlığı programa göre "Uzmanlar" ya da "Teknisyenler".
  - Boş listelerde yönlendirme metni var.
- **Tarihler:** ekranda işletme saatiyle (Türkiye) gösterilir. Önceden bilgisayarın saat dilimi kullanılıyordu; servis belgesindeki saatle farklı çıkabiliyordu.
- **Servis belgeleri:** tutarlar sağa hizalı.

### Hatalar
- **İade:**
  - Aynı satış satırı bir iadede iki kez yazılınca satılandan fazlası geri alınabiliyordu.
  - Parça parça iadeler toplamda ödenenden fazlasını geri ödeyebiliyordu.
- **Kayıtsız satış:** "Perakende Satış" hesabı elle seçilince satış veresiyeye yazılabiliyordu. Bu hesap artık müşteri aramasında çıkmıyor.
- **Belge indirimi:** ücretsiz bir satıra pay düşmez, hiçbir satır eksiye inmez, paylar toplama tam eşit olur.
- **Garanti bağlantısı:** yalnızca aynı seri numaralı cihaz için ve 12 ay içinde kurulabilir. Önceden her eski fiş seçilebiliyordu.
- **Servis fişi:**
  - Teslim edilmiş fişe kapora alınamaz.
  - Kapora alınmış fişin müşterisi değiştirilemez.
  - Ücretsiz teslimin tekrarı hata vermez.
  - Bağlantı zaman aşımından sonra yeniden deneyince parça stoktan iki kez düşmez.
  - Başka fişe geçince önceki fişin teklif, ödeme ve işçilik alanları taşınmaz.
- **Ürün kartı:** pasif tedarikçili ürün kaydedilince tedarikçi silinmez.
- **Veritabanı:** tedarikçi hesabı, satış satırları ve alış belgeleri değiştirilemez ve silinemez. Satışlar ve servis geçmişi silinemez. Bunlar veritabanı güncellemesiyle (migration) geliyor.

### Güvenlik
- **Açık oturumlar:** rolü düşürülen, devre dışı bırakılan ya da parolası sıfırlanan kullanıcının açık oturumu bir sonraki işlemde kapanır. Bağlı bilgisayardaki oturum da kapanır.
- **Parola değiştirme:** yanlış mevcut parola girmek de kilit sayacına sayılır.
- **Bağlı bilgisayarlar:**
  - Yalnızca elle yedek isteyebilir (önceden ana bilgisayarın diski yedekle doldurulabilirdi).
  - Lisansın kimlik bilgilerini yalnızca ayar yetkisi olan kullanıcı alabilir.
  - Yedek klasörünün yolu yalnızca yedek yetkisi olana görünür.
- **Para ve maliyet yetkileri:**
  - Gün sonunda maliyet ve brüt kâr yalnızca mali rapor yetkisiyle görünür.
  - Tedarikçi bakiyesi ve ekstresi alış ya da mali rapor yetkisi ister.
  - Kapora ve teslimde ödeme almak için tahsilat yetkisi gerekir.
- **KVKK:**
  - Müşteri anonimleştirilince servis fişlerindeki ad ve adres alanları, cihaz şifresi, eski geçmiş satırlarındaki adlar ve satış notları da silinir.
  - Kişisel veri dışa aktarımına servis fişleri ve satışlar da girer.
  - Servis geçmişine ve denetim kaydına artık kişi adı yazılmaz. Önceden denetim kaydına yazılmış adlar, kayıt değiştirilemediği için kalır.
- **Lisans eklentisi 1.4.1:**
  - Satın alma formu adres başına saatte 10 deneme ile sınırlı.
  - Giriş bağlantısı e-posta başına saatte 3 kez gönderilir.
  - Site bir vekil ya da CDN arkasındaysa gerçek ziyaretçi adresi okunabilir: `VERNUKO_LICENSE_CLIENT_IP_HEADER`.
  - Ödenmemiş eski siparişler 3 gün sonra silinir.
  - Bilgisayarda hızlı bir önbellek (Redis/Memcached) varsa sayaçlar tam doğru sayar.

## [0.16.0] — 2026-11-15 — Vernuko Stok ve Vernuko Teknik Servis

Kurulum dosyası artık üç programdır. Kurulumda seçilen işletme türü programı belirler. Her program kendi lisansıyla çalışır (`vernuko-desktop`, `vernuko-stok`, `vernuko-teknik-servis`). Ayrıntılar: [docs/MODES.md](docs/MODES.md). Rakip ve mevzuat araştırması: [docs/research/stock-mode-tr.md](docs/research/stock-mode-tr.md), [docs/research/service-mode-tr.md](docs/research/service-mode-tr.md).

### Eklendi — program modları
- 9 yeni işletme türü:
  - **Stok:** hırdavat ve yapı malzemesi, kırtasiye ve kitapçı, oto yedek parça, toptan satış, mağaza.
  - **Teknik Servis:** telefon ve tablet, bilgisayar, beyaz eşya ve klima, elektronik.
- Kurulum sihirbazında işletme türleri üç program altında gruplanır. Stok'ta çalışma günü, saat, personel ve hizmet adımları atlanır.
- Menü ve açılış ekranı programa göre değişir. Teknik Servis, profilinde varsa satış ve alış ekranlarını da gösterir.
- **Her programın kendi adı var:** logonun yanında (üst çubuk, giriş, sihirbaz) ve pencere başlığında "Vernuko Randevu", "Vernuko Stok" ya da "Vernuko Teknik Servis" yazar.
- **Randevuya özgü yerler Stok ve Teknik Servis'te görünmez:** takvim, paketler, bekleme listesi, randevu raporları, müşteri kartındaki randevu düğmesi ve sekmeleri, randevu ayarları ve hatırlatmaları. Teknik Servis'te Hizmetler ekranı "İşçilik" olur (süre, oda ve cihaz alanları olmadan).
- **Her programın kendi demosu:** `demo-stok.cmd` (`--demo-stok`) ve `demo-servis.cmd` (`--demo-servis`), ayrı demo veritabanlarıyla.
- Lisansın ürünü moda göre seçilir. Başka programın anahtarı kabul edilmez.

### Eklendi — Vernuko Stok
- **Satış:**
  - Barkod okutma (tekrar okutunca adet artar), kod veya adla arama.
  - Satır ve belge indirimi; karışık ödeme (nakit, kart, havale); para üstü.
  - Kayıtlı müşteride veresiye. Kayıtsız müşteri tam öder.
  - Stoktan fazla satışta uyarı.
- **Gün sonu ve iade:**
  - Gün sonunda ödeme türüne ve KDV oranına göre döküm, tahmini brüt kâr.
  - Satıştan kısmi iade; ürün stoğa döner.
- **Ürün kartı:** barkod (tekil), KDV oranı (%0/1/10/20), kategori, raf yeri, tedarikçi.
- **Alış ve tedarikçiler:**
  - Tedarikçi kartı (VKN/TCKN ve IBAN doğrulamalı).
  - Mal kabul: KDV hariç maliyet, satır indirimi, fatura no ve tarihi. İsteğe bağlı maliyet güncelleme, şimdi ödenen tutar.
  - Tedarikçi hesabı ve ödemesi.
- **Sayım ve sipariş:**
  - Sayımda yalnızca farklar kaydedilir; aynı sayım iki kez kaydedilmez.
  - Tedarikçiye göre sipariş önerisi.
  - Stok değeri (maliyet ve satış fiyatıyla).
- **Satış ekranı mali fiş kesmez; ekranda bu yazılı.** VUK 483 m.8'e göre perakende satış yazılımı ÖKC'ye GMP-3 ile bağlanmalıdır. Vernuko'da bu bağlantı yok. Kullanım şekline işletmenin mali müşaviri karar vermelidir.

### Eklendi — Vernuko Teknik Servis
- **Cihaz kabul:**
  - Fişte müşteri, cihaz, seri/IMEI, arıza, aksesuar, görünür durum, getiren, teknisyen, teslim sözü (varsayılan 20 iş günü) ve yerinde servis bilgisi yer alır.
  - Seri numarasıyla cihazın servis geçmişi görünür.
- **Durumlar:** teslim alındı, arıza tespitinde, fiyat onayı bekliyor, parça bekliyor, onarımda, teslime hazır, onarılamadı, teslim edildi. Her değişiklik fişin geçmişine yazılır.
- **Fiyat teklifi ve onay:**
  - Onayın nasıl, kimden ve ne zaman alındığı kaydedilir. Onaysız cihaz "onarımda" veya "hazır" yapılamaz.
  - Teklif reddedilirse önceden belirtilen arıza tespit ücreti alınır.
- **Parça ve işçilik:** parça stoktan düşer, satır kaldırılınca stoğa döner. İşçilik, kayıtlı işçilik listesinden seçilebilir. Kapora alınabilir.
- **Teslim:** nakit veya kartla ödenir; kalan tutar hesaba yazılır.
- **Garanti:**
  - Aynı arıza 12 ay içinde işçilik ücreti alınmadan onarılır. Aynı seri numarası gelince fiş bunu önerir.
  - Değişen parçalar 6 ay garantilidir.
- **Yazdırma:** kabul belgesi ve servis fişi Windows yazdırma penceresiyle basılır. "Özel servis" ibaresi, garanti tarihleri ve imza alanları belgededir.
- **Cihaz şifresi:**
  - Şifreli saklanır, hiçbir belgeye yazılmaz.
  - "Göster" ile açılır ve her görüntüleme denetim günlüğüne yazılır.
  - Teslimde silinir.
- **SMS:** mesajlar ayarlıysa, cihaz "teslime hazır" yapılınca müşteriye işletmenin kendi SMS hesabından mesaj gider.

### Değişti
- Cari hesapta yeni hareket türü "Ürün iadesi". Elle iade veya ters kayıt girilemez; bunlar belgeden oluşur.
- Veritabanı iki migration alır: `StockMode`, `TechnicalServiceMode`.

### Test
- 18 yeni test: 11'i servis katmanında, 7'si ekranlarda. Ekran testleri iki demoyu ve her programın adını, menüsünü ve sayfalarını da kapsıyor. Toplam 286 test geçiyor, 2'si atlanıyor (yalnızca Windows'ta çalışanlar).
- Windows smoke testi Stok ve Teknik Servis'i kendi demolarıyla açar. Program adını, menüyü, tüm sayfaları ve servis belgelerini denetler.
- Gerçek bir dükkânda barkod okuyucu ve yazıcıyla denenmedi.

## [0.15.0] — 2026-11-15 — Yeni Vernuko logosu

### Değişti
- **Masaüstü (Vernuko Randevu):**
  - Üst çubukta, girişte ve kurulum sihirbazında yeni logo ve program adı var: "Vernuko Randevu". Logo vektör çizim olduğu için her ekran ölçeğinde keskin.
  - Uygulama ve kurulum simgesi lacivert zemin üzerinde beyaz yapraklar oldu.
  - Pencere başlığı "Vernuko Randevu" oldu.
- **Satış teması 1.2.0:**
  - Üst ve alt bölümde yeni logo var.
  - Ana sayfada ve program sayfalarında başlığın üstünde program adı logoyla yazılı. Program listesinde de aynı biçim kullanılıyor.
  - Tarayıcı sekmesi simgesi yapraklar; koyu temalı sekmede beyaz görünür. iPhone/iPad ana ekran simgesi de eklendi.

## [0.14.0] — 2026-11-14 — Programlar: her lisans bir programın; satış teması

Vernuko Stok ve Vernuko Teknik Servis için lisans sistemi ve satış sitesi hazırlandı. Bu iki program henüz yok: sitede "geliştiriliyor" görünürler ve satılmazlar.

### Eklendi — lisans programa bağlı (masaüstü 0.14.0 + eklenti 1.4.0)
- **Lisans belgesi programı taşır (`prd`).** Masaüstü programı yalnızca kendi programının belgesini kabul eder.
  - Bir Vernuko Stok anahtarı Vernuko Randevu'da şu mesajla reddedilir: "Bu lisans Vernuko Stok içindir; Vernuko Randevu için kullanılamaz."
  - Önceden belgedeki program hiç kontrol edilmiyordu.
- Masaüstü, etkinleştirme, yenileme ve deneme isteklerinde kendi programını gönderir.
- **Eklenti:** lisans, paket, WooCommerce ürünü ve dış satış bir program seçer.
  - Sunucu anahtarı başka programda etkinleştirmez. Reddedilen deneme koltuk tutmaz.
  - Yenileme yalnızca aynı programın lisansını uzatır.
  - Deneme her programda ayrıdır.
  - Kurulum ve güncelleme dosyaları programın klasöründen verilir.
  - E-posta, sipariş sonucu, Lisanslarım ve yönetim listesi programın adını gösterir.
  - Lisanslarım'daki "Yenile" o programın yenileme paketini açar.
- **Geriye uyum:**
  - Randevu'nun kimliği değişmedi (`vernuko-desktop`).
  - Var olan lisanslar ve paketler Randevu sayılır.
  - Program göndermeyen eski masaüstü sürümleri Randevu sayılır.
  - 1.3.0 veritabanı yükseltmede `product` sütununu alır.
- `[vernuko_satin_al]` paket listesi programlara göre gruplanır. Satın alma formu ve fiş süreyi "1 yıl" diye yazar ("365 gün" yerine).

### Eklendi — satış teması 1.1.0
- Ana sayfada "Vernuko programları" bölümü: her program bir defter satırı, durumu (Satışta / Geliştiriliyor) eklentiden.
- Stok ve Teknik Servis program sayfaları ("Geniş sayfa" şablonu):
  - programın kendi gün ekranı: stok hareketleri ve servis fişleri, işletme türüyle değişir, internetsiz çalışır,
  - planlanan özellikler,
  - satış bölümü.
- **Satış bölümü:** paket tanımlanınca kendiliğinden fiş ve indirme düğmesine döner. O zamana kadar "geliştiriliyor" notu gösterir: tarih vermez, e-posta toplamaz.
- Fiş programa göre: başlıkta programın adı; komisyon ve sınır satırları programın diliyle.
- Bloklarda program seçimi (düzenleyicide). Üst menüde "Programlar", alt bölümde program bağlantıları. İndirme sayfasında diğer programlar.

### Önceki değişiklikler — satış teması 1.0.0 ve eklenti 1.3.0

### Düzeltildi — testler
- **Mesaj gönderme kilidi:** Kilit, işlemin tamamında tek bir kopyaydı; artık her uygulama örneğinin kendi kilidi var.
  - Program her zaman tek örnekle çalıştığı için davranışı değişmez.
  - Testlerde iki uygulama paralel çalışınca biri ötekinin gönderimini atlayabiliyordu. Windows CI'de bir testin ara sıra kırmızı olmasının nedeni buydu.

### Eklendi — WordPress satış teması 1.0.0 (`wordpress/vernuko-theme`)
- **Blok teması:** Tasarım, Türkiye'deki randevu programlarının sitelerine bakılarak çıkarıldı (bkz. `DESIGN.md`). Ortak kalıplar bilerek kullanılmadı: mor geçişler, telefon görselleri, üç kartlık özellik ızgarası.
- **Ana sayfa:**
  - Programın gün ekranı çalışır hâlde gösterilir. İşletme türü değiştirilebilir. İnternet kapatılınca kapıdan gelen müşteri yine kaydedilir.
  - Kayıtların nerede durduğunu bulut programlarıyla yan yana gösteren şerit.
  - Saat saat bir iş günü; meslek tablosu; sorular.
- **Fiyat fişi:**
  - Paketler eklentiden okunur. Kurulum, kullanıcı başı ücret ve komisyon "0,00 TL" olarak açıkça yazılır.
  - Paket seçince fiş ve satın alma bağlantısı değişir.
- **Sayfa desenleri:** indirme, satın alma, Lisanslarım. Ön bilgilendirme, mesafeli satış, KVKK ve çerez metinleri için taslaklar var; hukuk danışmanı onayı gerekir.
- **Dış sunucuya istek yok:** yazı tipi temanın içinde, emoji betiği ve Gravatar kapalı, analiz kodu yok.
- **CI:** temayı denetler (PHP sözdizimi, `theme.json`) ve `vernuko-theme-wordpress` zip'ini üretir.

### WordPress lisans eklentisi 1.3.0
- `[vernuko_satin_al]` paket verilmeden kullanılabilir: adresteki `?paket=` okunur, yoksa paket listesi gösterilir. Böylece tek bir satın alma sayfası bütün paketlere yeter.
- **Satın alma sayfası** ayarı eklendi. Temadaki fiyat fişi bu adrese gider.
- `[vernuko_indir]` deneme sürümünü indirme düğmesini gösterir:
  - En yeni `…-Setup.exe` dosyası `VERNUKO_LICENSE_RELEASES_DIR` klasöründen `/wp-json/vernuko/v1/indir` adresiyle verilir.
  - Sürüm ve boyut düğmenin altında yazar.

## [0.13.0] — 2026-11-14 — Genel hata ve görünüm denetimi

Dört alanlı kod incelemesi (alan/servisler, arayüz, altyapı, WordPress eklentisi) ve gerçek boyutlu ekran görüntüleriyle yapılan görsel denetimden çıkan hatalar düzeltildi. Her düzeltmenin testi var (C# ve PHP).

### Düzeltildi — veri ve para
- **Tutar girişi:** "12.50" artık 12,50 TL. Daha önce 1.250,00 TL okunuyordu. Nokta yalnızca binlik yerinde binlik ayırıcıdır; belirsiz giriş reddedilir. Prim kuralı değeri de aynı kurala uyar ("12.5" artık %125 değil).
- **Bedelsiz paket/ürün satışı** çift tıklamada iki kez işlenmiyor.
- **Paket süresi** randevunun kendi tarihine göre kontrol edilir. 30 günlük pakete iki ay sonrasına randevu verilip seans düşülebiliyordu. Geçerlilik 1–3650 gün.
- **Bekleme süreli hizmet** kısaltılınca çökmüyor.
- İptal edilmiş hediye kartıyla yapılan ödemenin ters kaydı karta para yüklemiyor.

### Düzeltildi — mesajlaşma
- İptal edilen hatırlatma gerektiğinde yeniden planlanır. Kapat-aç, iptali geri alma ve taşıyıp geri alma durumlarında hatırlatma kayboluyordu.
- Kanal değişince eski kanalın bekleyen mesajı iptal edilir; iki mesaj gitmez.
- Deneme mesajı salt-okunur lisans modunda gönderilmez.

### Düzeltildi — güvenlik ve KVKK
- **Kilit ekranı:** girişteki deneme sınırı burada da geçerli ve denemeler denetim kaydına yazılır. Çok fazla yanlış denemede oturum kapanır.
- Ödeme yetkisi olmayan roller müşteri kartında bakiyeyi görmez.
- Personel iznini silmek için de "personel yönetimi" yetkisi gerekir.
- **Anonimleştirme** şunları da temizler: mesajlardaki numara ve metin, bekleme listesi notları, geçmiş randevuların serbest metni, hediye kartındaki alıcı adı.

### Düzeltildi — yedek, lisans, çoklu bilgisayar
- Ana bilgisayar modunda kapanışta program donup kalmıyor. Önceden süreç açık kalıyor ve tekrar açılınca "Vernuko zaten açık" deniyordu.
- **Geri yükleme** yarıda kalırsa (ek dosyalar, eski yedeğin yükseltilmesi) önceki veriler otomatik geri konur.
- **Yedek dosyaları** kurulum etiketi taşır. Aynı bulut/NAS klasörünü kullanan iki şube artık birbirinin yedeğini silmiyor. Etiketsiz eski dosyalar hiç otomatik silinmez.
- Saat bir kez ileri alınıp düzeltildiyse, sunucudan gelen yeni lisans bu durumu düzeltir. Ücretli lisans salt-okunur kalmıyor.
- Windows hesabının açamadığı dosya/not anahtarının yerine yeni anahtar yazılmıyor. Yazılsaydı eski kayıtlar okunamaz olurdu; artık açık bir hata mesajı çıkıyor.
- **Bağlı bilgisayarlar:**
  - 25 MB dosya gönderilebiliyor.
  - Kapanışta ana bilgisayarda yedek tetiklenmiyor.
  - Eski oturumlar temizleniyor.
  - İki bilgisayarın sürümü farklıysa açık mesaj çıkıyor.
  - Eşleştirme tek adımda yapılıyor; aynı kodla iki cihaz eklenemiyor.
  - Sertifika ve eşleştirme dosyaları bozulmaya karşı korumalı yazılıyor.
- Bozuk lisans dosyası "okunamadı" hatası verir, program çökmez. Lisans sunucusunda aynı anda iki etkinleştirme son boş yeri birlikte alamaz.

### Düzeltildi — arayüz
- **Yanlış müşteriye kayıt:** aramaya başka isim yazınca önceki müşteri seçimi kalkar. Önceden randevu veya satış eski müşteriye kaydedilebiliyordu.
- **Gizli notlar:** kaydedilmemiş not bir sonraki müşteriye taşınmıyor.
- **Hızlı tıklama:** müşteri kartı, takvim günü, onam/dosya listesi ve fotoğraf önizlemesi her zaman son seçimi gösterir. Bağlı bilgisayarda önceki müşterinin bilgisi görünebiliyordu.
- **Kaydedilmemiş değişiklikler:** başka müşteriye geçerken ya da yeni randevu formu açarken onay sorulur. Süre değişince boş saatler yenilenir.
- **Yetkiler:**
  - Ctrl+N yetki ve açık pencere kontrolünü atlamıyor.
  - "Yeni Randevu", hızlı işlem kutuları ve "Yeni saate taşı" yetkiye göre görünür.
  - Kullanıcının erişemediği sayfaların kutuları gizlenir.
  - Ayarlar'da gizli "İşletme" sekmesinin formu görünmüyor.
- **Ayarlar ve listeler:**
  - Otomatik kilit süresi hemen uygulanır.
  - Yeni hizmet, oda ve onam şablonları oturumu kapatmadan listelere gelir.
- **Durum ve saat bilgileri:**
  - Durum çubuğu gerçek hatırlatma kanalını ve bağlantı türünü gösterir; sabit "SMS: Kapalı" yazısı kaldırıldı.
  - UTC saatler yerel saatle gösterilir.
- **Türkçe tarih ve sayı:** İngilizce Windows'ta da tarih seçici 25.11.2026 biçiminde. Önceden 11/25/2026 gösterip öyle okuyordu.
- **Düzen:**
  - Sol menü kaydırılabilir. Önceden "Ayarlar" bazı ekranlarda görünmüyordu.
  - Açık pencere (ödeme, paket satışı) küçük ekranda kaydırılır ve arkasındaki sayfa klavyeyle kullanılamaz; kilit ekranı da öyle.
  - Hizmet formu, ödemeler yan sütunu, paket seans geçmişi ve ayarlar formu kaydırılır. Önceden "Kaydet"e ulaşılamıyordu.
  - Randevu satırlarında "…" menüsü hiç kaybolmaz; uzun yazılar "…" ile kısalır. Başlık ve özet kartları dar pencerede taşmıyor.
- **Pencere boyutu:** en küçük boyut 1080×560. Pencere 1366×768 ekranda %125 ölçekte sığar.
- **Görsel test (CI):** ekran görüntüleri artık gerçekten 1366×768, 1920×1080 ve en küçük boyutta çekiliyor. CI makinesinin ekranı pencereyi kırptığı için hepsi yaklaşık 1030 piksel genişlikteydi. Boyut tutmazsa test başarısız olur.

### WordPress lisans eklentisi 1.2.0
- **Güvenlik:** "Hesabım › Lisanslarım" yalnızca o hesapla alınmış lisansları gösterir. Önceden hesap e-postası başkasınınkiyle değiştirilerek o kişinin anahtarları görülebiliyordu.
- **iyzico:** müşteri siteye dönmese de ödeme sonradan iyzico'ya sorulur (durum sayfası ve "iyzico'ya sor" düğmesi). Dolandırıcılık incelemesindeki ödeme başarısız sayılmaz.
- **Etkinleştirme:** aynı anda gelen iki istek son boş yeri birlikte alamaz.
- **Sipariş:** satın alındığı andaki paketi saklar; paket sonradan değiştirilse ya da silinse de sipariş etkilenmez.
- **Kurulum ve yükseltme:**
  - Güncellemeden sonra tablolar kendiliğinden yükseltilir.
  - Veritabanı hataları artık "kayıt yok" gibi görünmüyor.
  - Anahtar oluştururken özel anahtar veritabanına yazılmıyor.
- **Önbellek ve adresler:**
  - Anahtar ve giriş sayfaları önbelleğe alınmaz.
  - Alt klasöre kurulu sitede adresler bozulmuyor.
- **Muhasebe dosyası (CSV) ve fiyat:**
  - CSV'de formül çalıştırılamaz; ay ve tarihler sitenin saat dilimine göre.
  - Fiyat girişi Türkçe kurala uyar ("49.90" artık 4.990 TL değil).
- **Görünüm:**
  - Bir sayfada birden fazla satın alma formu olunca formlar karışmıyor.
  - Formlar temaya uygun stil aldı ve telefonda düzgün görünüyor; erişilebilirlik iyileştirildi.

## [0.12.0] — 2026-11-13 — Faz 3 tamam: bekleme süresi, görüşme bağlantısı, gizli notlar, hediye kartı

### Eklendi
- **Boya bekleme süresi (kuaför):** hizmete "X. dakikadan sonra Y dakika bekleme" girilebilir.
  - Bekleme sırasında uzman başka müşteriye randevu verebilir; koltuk tüm süre dolu kalır.
  - Takvimde "Bekleme 10:30–11:10 (personel boşta)" yazar. Önerilen saatler ve randevu taşıma bunu hesaba katar.
  - Kuaför profilinde saç boyama (30 + 40 dk) ve keratin (40 + 30 dk) hazır gelir.
- **Çevrim içi görüşme bağlantısı** (danışmanlık, psikoloji, eğitim): randevuya Zoom/Meet/Teams adresi eklenir; yalnızca https kabul edilir. Takvimde "Görüşmeye katıl" ve "Bağlantıyı kopyala" düğmeleri var. SMS hatırlatmasına bağlantı eklenir.
- **Gizli uzman notları** (psikoloji, danışmanlık, hukuk vb.):
  - Müşteri kartında şifreli notlar tutulur ve yalnızca yazan uzman okur. Sekreter erişemez; diğer uzmanlar ve işletme sahibi yalnızca not sayısını görür.
  - Okuma, ekleme ve silme denetim kaydına yazılır; içerik kayda girmez.
  - Anonimleştirmede notlar silinir.
- **Hediye kartı** (SPA, güzellik):
  - Ödemeler sayfasından satılır ve sorgulanır; kod biçimi `HK-XXXX-XXXX`.
  - Para satışta kasaya girer. Kartla ödeme, ödeme penceresinde "Hediye kartı" seçilip kod girilerek yapılır ve kasaya yeni para eklemez.
  - Kısmi kullanım, son kullanma tarihi ve iptal var. Yanlış kart ödemesi düzeltilince tutar karta geri yüklenir.
  - Kart hareketleri değiştirilemez, silinemez.
  - Kart olmadan "hediye kartı ödemesi" girilemez.

### Değişti
- Randevu kayıtlarında aynı kişi için birden fazla zaman parçası tutulabilir (bekleme süresi için). Veritabanı çakışma koruması aynen geçerli.

## [0.11.0] — 2026-11-13 — Kendi satış sayfası (iyzico + PayTR) ve dış satış bağlantısı

### Eklendi
- **WooCommerce'siz satış:** satın alma sayfası (`[vernuko_satin_al plan="…"]`). Ödeme **iyzico** (Ortak Ödeme Sayfası) veya **PayTR** (iFrame) ile yapılır; ikisi aynı anda açık olabilir, müşteri seçer.
  - Lisans yalnızca sağlayıcının imzalı onayı gelince ve tutar tutunca oluşur. Aynı onay iki kez gelirse tek lisans ve tek e-posta.
  - Formda mesafeli satış sözleşmesi ve KVKK onayı var.
- **Lisanslarım** (`[vernuko_lisanslarim]`): parola yok, e-postaya gelen 30 dakikalık bağlantıyla giriş. Anahtar, bilgisayarlar ve bitiş tarihi görünür; bilgisayar kaldırılabilir, lisans yenilenebilir.
- **Yönetici ekranı:** Siparişler (iade işaretleme, muhasebe için aylık CSV) ve Paketler (fiyat, süre, bilgisayar sayısı, sayfa bağlantıları).
- **Dış satış sistemi bağlantısı:** WordPress dışındaki bir satış sistemi, imzalı istekle lisans açar, yeniler ve iade eder. Aynı satış iki kez işlenmez.
- WooCommerce desteği aynen sürüyor. Üç yol aynı lisans tablolarını ve aynı "satış → tek lisans" kuralını kullanır.

### Düzeltildi (denemede bulundu)
- Form alanı adları WordPress'in ayrılmış parametreleriyle çakışıyordu ("name" alanı "sayfa bulunamadı" açıyordu). Alanlar `vk_` önekiyle değiştirildi.

### Denenmedi
- Gerçek iyzico/PayTR hesabıyla ödeme. İstek ve imza biçimleri resmi belgelerden alındı ve testlerle doğrulandı; iyzico'nun test sunucusu adresi ve "başarılı" durum değeri ilk test ödemesinde kontrol edilmeli.

## [0.10.0] — 2026-11-13 — Lisans sunucusu WordPress'te

### Eklendi
- **WordPress eklentisi "Vernuko Lisans"** (`wordpress/vernuko-license`, kurulum `README.md`). Satış sitesinin içinde çalışır, ayrı sunucu gerekmez.
  - WooCommerce'te "Vernuko lisansı" işaretli ürün satılınca, ödeme tamamlandığında lisans anahtarı oluşur. Anahtar müşterinin sipariş e-postasında, sipariş sayfasında ve Hesabım › Lisanslarım'da görünür.
  - Yenileme süreyi dönem sonuna ekler. İade ve iptal lisansı durdurur.
  - Müşteri bozulan bilgisayarını kendisi kaldırabilir.
  - Yönetici ekranı: elle lisans, uzatma, iptal, bilgisayar kaldırma, anahtarı yeniden gösterme.
  - İmzalama anahtarları `wp-config.php` içindedir; veritabanına yazılmaz.
- Masaüstü uygulama değişmedi. Eklenti .NET lisans sunucusuyla aynı protokolü ve aynı imzalı belgeyi kullanır.
- CI: PHP çekirdek testleri ve kurulabilir `vernuko-license.zip` paketi.

### Doğrulandı
- Gerçek WordPress + WooCommerce 11.3 kurulumunda satış, e-posta içeriği, çift işlem koruması, yenileme, iade, Hesabım ve yönetici ekranı.
- Masaüstü istemcisi gerçek siteden etkinleştirme, yenileme ve kaldırma yaptı.

### Denenmedi
- MySQL'li gerçek barındırma, gerçek iyzico/PayTR ödemesi, gerçek e-posta gönderimi.

## [0.9.0] — 2026-11-12 — Faz 7: çoklu bilgisayar

### Eklendi
- **Ana bilgisayar + bağlanan bilgisayarlar** (ayrıntı `docs/MULTI_PC.md`): işletmedeki bir bilgisayar Ayarlar › Çoklu bilgisayar'dan "ana bilgisayar" yapılır. Diğer bilgisayarlar kurulum sihirbazında "Ana bilgisayara bağlan" ile, ana bilgisayarın ekranındaki adres ve tek kullanımlık bağlantı koduyla eşleşir. Aynı müşteriler, randevular, paketler ve kullanıcılar her bilgisayarda görünür. Veritabanı, yedekleme, otomatik mesajlar ve lisans yalnızca ana bilgisayardadır. Müşteriye ek program kurulmaz.
- Aynı saate iki bilgisayardan randevu verilmek istenirse yalnızca biri kaydedilir (çakışma kuralı ana bilgisayarda).
- Her kişinin yetkisi ana bilgisayarda kendi oturumuyla denetlenir. Bilgisayarı kilitlemek yalnızca o oturumu kilitler.
- Güvenlik: bağlantı şifreli. Ana bilgisayarın sertifikası eşleştirmede sabitlenir; araya giren bir cihaz fark edilir. Her bilgisayarın kendi anahtarı var ve ana bilgisayardaki listeden tek tıkla kaldırılabilir; kaldırılınca açık oturumu hemen kapanır. Kaç bilgisayar bağlanabileceği lisansa göre belirlenir (deneme sürümünde 2).
- İç yapı: ekranlar artık servis arayüzlerine bağlı (`ServiceContracts.cs`, derlenmiş servislerden üretilir).

### Bilinen sınırlar
- İki gerçek bilgisayarda yerel ağda **henüz denenmedi**; testler aynı makinede gerçek TLS bağlantısıyla yapıldı.
- Ana bilgisayar kapalıyken bağlı bilgisayarlar çalışmaz. Başka bilgisayarda verilen randevu, takvimde en geç bir dakika içinde görünür (anlık bildirim yok).

## [0.8.0] — 2026-11-12 — Faz 3: firma müşterisi

### Eklendi
- **Firma bilgileri** (Danışmanlık ve Muhasebe profili; bilgisi girilmiş her müşteride de görünür): firma unvanı, vergi dairesi, vergi numarası. 10 haneli VKN kontrol hanesiyle doğrulanır; şahıs şirketleri için 11 haneli T.C. kimlik numarası kabul edilir. Unvan ve vergi numarasıyla arama yapılabilir. Bilgiler JSON/CSV dışa aktarımına girer, anonimleştirmede silinir.

## [0.7.0] — 2026-11-12 — Faz 6: lisans sunucusu

### Eklendi
- **Lisans sunucusu** (`src/Vernuko.LicenseServer`, ayrıntı `docs/LICENSE_SERVER.md`): lisans anahtarıyla etkinleştirme, haftalık yenileme, cihaz sınırı, yeni bilgisayara taşıma, sunucu tarafı deneme kaydı, güncelleme izni, elle lisans oluşturma/uzatma/iptal (yönetici anahtarıyla), denetim kaydı, IP başına istek sınırı. Sunucuya müşteri ve randevu verisi gitmez.
- **Paddle Billing webhook'u:** imza doğrulama, aynı olay iki kez gelirse tek işlem, geç gelen eski olayların yok sayılması, 7 günlük ödeme toleransı. Gerçek bir Paddle hesabıyla **henüz denenmedi**.
- **Ayarlar › Lisans:** anahtarla etkinleştirme, "Şimdi doğrula", "Bu bilgisayardan kaldır (taşıma)". Program açıkken lisans kendiliğinden yenilenir. İnternet yoksa çevrimdışı süre boyunca çalışmaya devam eder.
- Sunucudan verilen güncellemeler yalnızca etkinleştirilmiş kurulumlara iner.
- CI'da Linux için lisans sunucusu paketi üretiliyor.

### Bilinen sınırlar
- iyzico webhook'u yok; TL satışı elle lisans oluşturmayla yapılır. Anahtarın e-postayla gönderimi ve yönetici ekranı yok.
- Sunucu henüz bir VPS'e kurulmadı. Sunucu adresi ve açık anahtar tanımlanana kadar masaüstü "lisans sunucusu tanımlı değil" der; lisans dosyası yükleme çalışmaya devam eder.

## [0.6.0] — 2026-11-12 — Faz 3: hizmete özel oda ve cihaz kuralı

### Eklendi
- **Hizmet yalnızca belirli oda/cihazlarda:** Hizmetler ekranında "Yalnızca şu oda / cihazlarda" listesi. Örnek: Lazer Epilasyon → Lazer Odası 1, Lazer Odası 2 ve Lazer Cihazı. Lazer cilt bakım odasına ya da cihazsız verilmek istenirse randevu **kaydedilmez** (onayla da geçilemez) ve uygun oda/cihazlar yazılır. Hiçbiri işaretli değilse eski davranış sürer.
- Kurulum sihirbazı, Güzellik ve Lazer profilinde bu eşleşmeleri oda/cihaz adlarından kendisi kurar (lazer → "Lazer" geçen oda ve cihazlar, cilt bakımı → "Cilt Bakım" odası). Sonradan Hizmetler ekranından değiştirilebilir.
- **Randevu paneli:** hizmet seçilince uygun oda ve cihaz kendiliğinden işaretlenir, uygun olmayan oda kaldırılır, kural panelde yazılır. Önerilen saatler diğer uygun odaları da tarar: Lazer Odası 1 doluysa "10:00 · Lazer Odası 2" gibi gösterilir; tıklanınca oda değişir.
- Demo verisi bu kurallara uyar; kurallara uymayan demo randevusu sessizce atlanmaz, hata verir.

## [0.5.0] — 2026-11-12 — Faz 5: otomatik randevu hatırlatma

### Eklendi
- **Otomatik hatırlatma:** randevudan belirli saat önce (varsayılan 24) SMS veya WhatsApp. Giden kutusu sayesinde aynı randevu için ikinci mesaj oluşmaz; iptal edilen veya taşınan randevunun bekleyen hatırlatması iptal edilir, yeni saate yeni hatırlatma planlanır.
- **İleti Merkezi SMS** ve **WhatsApp Cloud API** bağlantıları: işletmenin kendi hesabı; istek ve yanıt biçimleri resmi belgelerden alındı ve testlerle doğrulandı. **Gerçek bir hesapla henüz denenmedi** — ilk kullanımda "Deneme mesajı gönder" ile kontrol edin.
- **Maliyet kontrolü:** varsayılan kapalı ve aylık limit 0 (hiç mesaj gitmez); limit dolunca gönderim durur; sessiz saatler (21:00–09:00); müşteri izni gönderim anında yeniden kontrol edilir; lisans salt-okunurken gönderim yapılmaz.
- Ayarlar › Mesajlaşma: kanal, zamanlama, limit, SMS birim fiyatı (tahmin için), şifreli saklanan hesap bilgileri, deneme mesajı, giden mesajlar ve aylık özet. "Entegrasyonlar ve Maliyetler" gerçek durumu gösterir.

### Bilinen sınırlar
- Netgsm desteği yok (API belgesine erişilemedi); Verimor yok (gönderen IP beyaz listesi zorunlu).
- Teslim raporu alınmıyor: durum "sağlayıcıya iletildi" olarak tutulur.

## [0.4.0] — 2026-11-12 — Faz 4: bulut kopyası

### Eklendi
- **Bulut kopyası (OneDrive / Google Drive / Dropbox):** her düzenli yedeğin şifreli kopyası bilgisayardaki bulut eşitleme klasörüne (`Vernuko Yedekler`) konur; yüklemeyi bulut uygulaması müşterinin kendi hesabına yapar. Klasörler otomatik bulunur (Türkçe Windows'taki "Drive'ım" dahil) ya da elle seçilir. Varsayılan kapalı; açmak için KVKK yurt dışı aktarım bilgilendirmesinin onaylanması gerekir. Bulut klasörüne ulaşılamazsa yerel yedek yine alınır, sorun ekranda gösterilir. Aynı saklama politikası bulutta da uygulanır. Durum çubuğu ve "Entegrasyonlar ve Maliyetler" gerçek durumu gösterir.
- GitHub Actions yeniden her değişiklikte çalışıyor (depo açık): Windows'ta derleme, testler, tüm ekranlar, başarı senaryosu ve kurulum paketi otomatik denetleniyor.

### Düzeltildi
- Ayarlar › Yedekleme'deki "fotoğraf/ek dosya desteği henüz yoktur" yazısı güncel değildi (fotoğraflar Faz 2'den beri yedekte).

## [0.3.0] — 2026-11-12 — Açık kaynak (AGPL-3.0)

### Değişti
- **Lisans: AGPL-3.0-only** (`LICENSE`). Kaynak kod açık; değiştirip dağıtan kendi kodunu da açmak zorunda. "Vernuko" adı ve logosu lisans kapsamında değil.
- Program, lisans metnini (`LICENSE.txt`) ve açık kaynak bileşen bildirimlerini (`THIRD-PARTY-NOTICES.md`) birlikte dağıtır; Ayarlar › Lisans'ta açık kaynak bilgisi ve kaynak kod bağlantısı var.
- Belgeler: lisans kararı ve sonuçları (`docs/LICENSING.md`), açık kaynak imza seçenekleri (`docs/RELEASE.md`).

## [0.2.10] — 2026-11-12

### Eklendi
- **Yeni bilgisayara taşıma:** kurulum sihirbazının ilk ekranında "Yedekten geri yükle…". Eski bilgisayardan alınan şifreli yedek (.vbk) ve kurtarma anahtarıyla tüm kayıtlar (kullanıcılar, müşteriler, paketler, ödemeler, fotoğraflar) yeni bilgisayara gelir; kurulum adımları yeniden yapılmaz, eski kullanıcı adı ve parolayla giriş yapılır. Güvenlik: bu yol yalnızca henüz kurulmamış bir bilgisayarda açık; yanlış anahtar reddedilir.
- Giriş ekranı bilgi mesajı gösterebiliyor (ör. "Yedek bu bilgisayara yüklendi").

## [0.2.9] — 2026-11-12

### Doğrulandı
- Temiz bir Windows 11 bilgisayarda: 143/143 test ve **başarı senaryosu gerçek ekranlarda baştan sona** (paket 8 → 7, şifreli yedek, geri yükleme) geçti.

### Düzeltildi
- Kontrol raporu Windows PowerShell'de Türkçe harfleri bozuk gösteriyordu ("MÃ¼ÅŸteri"); rapor UTF-8 BOM ile yazılıyor ve `kontrol.cmd` doğru kodlamayla gösteriyor.
- Yeni Windows 11 bilgisayarda imzasız `Vernuko.exe` Akıllı Uygulama Denetimi tarafından engellendi; `kontrol.cmd`, `baslat.cmd`, `demo.cmd` programı Microsoft imzalı `dotnet` üzerinden başlatıyor. Kod imzalama satış için engelleyici iş olarak işaretlendi.

## [0.2.8] — 2026-11-12

### Eklendi
- **Başarı senaryosu otomatik:** `kontrol.cmd` artık gerçek Windows ekranlarında müşteri ekler, 8 seanslık paket satar, paketten randevu verir, "geldi" ve "tamamla" yapar, kalan seansın 7 olduğunu doğrular, şifreli yedek alır, sonradan bir kayıt ekler, yedekten geri yükler ve kaydın geri alındığını, 7 seansın korunduğunu doğrular. Her adımın ekran görüntüsü `vernuko-kontrol\senaryo-*.png` olarak kaydedilir. Aynı senaryo Linux testlerinde de çalışır.

## [0.2.7] — 2026-11-12

### Değişti
- **İşleme başlama ve tamamlama en erken randevu saatinden 1 saat önce yapılabilir** (önceden tam saatinde). Erken gelen müşteri boş odada erken alınabilir; yarınki bir randevu yine yanlışlıkla tamamlanamaz (paketten seans düşürür). "Gelmedi" yalnızca randevu saati geçince işaretlenebilir.
- Randevu satırındaki işlemler menüsü artık o an seçilemeyecek durumları göstermiyor (ör. yarınki randevuda "Tamamla" yok). Windows'taki denemede, menüde görünen "Tamamla" seçilince "Randevu saati gelmeden bu durum seçilemez" uyarısı çıkıyordu.

## [0.2.6] — 2026-11-12

### Düzeltildi
- Arka planda çalışan zamanlanmış yedekleme veya ekran geçişi (giriş, çıkış, kurulum sonrası) beklenmeyen bir hata aldığında süreci düşürebiliyordu. Artık hata günlüğe yazılır ve ekranda bildirilir, program çalışmaya devam eder. Windows'ta yerel kontrolde (`kontrol.cmd`) bulundu: 141 testin hepsi geçti ama bittikten sonra arka planda süren bir yedek işi test sürecini çökertti.
- Kurulum sihirbazı testi artık arka plandaki ilk yedeğin bitmesini bekliyor (zamanlamaya bağlı kararsızlık giderildi).

## [0.2.5] — 2026-11-12

### Düzeltildi
- **Programı kapatırken hata çıkıyordu.** Yedekleme kapalıyken (ör. demo modu) kapanış kontrolü anında bittiği için pencere, Windows kapanma işlemi sürerken ikinci kez kapatılmaya çalışılıyor ve "Beklenmeyen bir hata oluştu" uyarısı çıkıyordu; "yedek alınıyor" yazısı ekranda kalabiliyordu. Kapanış artık sırayla yapılıyor; kapanırken ikinci kez X'e basılması ve yedekleme hatası kapanmayı engellemiyor.
- Smoke test ana pencereyi açıp kapatarak bu durumu denetler; kontrol modunda beklenmeyen hatalar uyarı kutusu açmak yerine rapora yazılır.

## [0.2.4] — 2026-11-12

### Eklendi
- Çalışan sürüm numarası giriş ekranında ve alt durum çubuğunda görünür (güncellemenin gelip gelmediği anlaşılsın diye).

## [0.2.3] — 2026-11-12 — Görünüm düzeltmeleri (Windows geri bildirimi)

### Düzeltildi
- **Tarih kutuları** Windows'un eski varsayılan görünümündeydi (yazı üstte, kutu uzun, eski takvim simgesi). Diğer kutularla aynı yükseklik, köşe ve odak rengine sahip yeni tasarım.
- **Arama çubuğu:** "Ctrl + K" etiketi kutunun tüm yüksekliğini kaplıyordu; ortalandı.
- **Bekleme listesine müşteri eklenemiyordu:** ad yazılıp listeden seçilmediğinde yalnızca "Müşteri seçin" deniyordu. Artık yazılan ad tek bir müşteriyle eşleşiyorsa otomatik seçilir; kayıtlı değilse ya da birden fazla eşleşme varsa ne yapılacağı açıkça yazılır. Aynı düzeltme stok ekranındaki ürün satışında da var.
- **Bekleme listesi tablosunda "Müşteri" sütunu görünmüyordu** (sabit genişlikli sütunlar yer bırakmayınca sıfıra düşüyordu). Tablo 1366 px ekrana sığacak şekilde yeniden düzenlendi; tüm tablolarda sütunların sıfıra düşmesi engellendi.
- Sayfa kaydırma alanlarında beliren kesik çizgili odak çerçevesi kaldırıldı.

## [0.2.2] — 2026-11-12 — Windows'ta doğrulama ve düzeltmeler

### Düzeltildi
- **Açılır kutular seçili değeri "ServiceDto { Id = … }" gibi iç veri olarak gösteriyordu** (hizmet, personel ve diğer tüm seçim kutuları). Tasarım şablonu düzeltildi; aynı hatayı yakalayan statik test eklendi.
- **Klavye kısayolları (Ctrl+N, Ctrl+L, Ctrl+S, Esc, F5, Alt+←/→, Alt+T) imleç bir alanın içinde değilken çalışmıyordu** (ör. girişten hemen sonra). Kısayollar artık pencere genelinde işler; açık bir diyalog varken yalnızca Esc kabul edilir.

### Doğrulandı
- Gerçek bir Windows bilgisayarda: giriş, yeni randevu paneli (Ctrl+N), açılır kutular elle denendi; smoke test 11 sayfa + 20 sekme, **0 bağlama hatası**, parola kutusu kontrolü başarılı.

## [0.2.1] — 2026-11-12 — İlk Windows çalıştırmasından düzeltmeler

### Düzeltildi
- **Parola kutuları yazılan parolayı programa iletmiyordu** (giriş, ekran kilidi, kurulum sihirbazı, parola değiştirme). Her giriş boş parola olarak değerlendiriliyor ve hesap 5 denemeden sonra kilitleniyordu. Gerçek bir Windows bilgisayarda ilk çalıştırmada bulundu.
- Boş kullanıcı adı/parola artık "Kullanıcı adı ve parolayı girin" uyarısı verir ve hesap kilidine sayılmaz.
- Smoke test, ekranları çizmeden önce parola kutusu bağlamasını iki yönde de denetler.

## [0.2.0] — 2026-11-12 — Faz 2 (Güzellik & Lazer operasyonları) + kurulum paketi (geliştirme sürümü)

### Eklendi
- **Prim / komisyon:** hizmet, paket satışı ve ürün satışı için kurallar (yüzde veya sabit tutar; personel + hizmet > personel > hizmet > genel). Satan ve uygulayan ayrı primlenir. Primler işlem anında hesaplanır, değiştirilemez (append-only); randevu geri alınınca ters kayıt. Ayarlar › Prim kuralları, Raporlar › Personel primleri (yalnızca finansal rapor yetkisiyle).
- **Stok:** ürünler, stok girişi, gerekçeli sayım düzeltmesi, müşteriye ürün satışı (hemen tahsil veya borç), hizmet tamamlanınca otomatik malzeme düşümü ve geri almada iade, kritik stok uyarısı. Stok hareketleri append-only.
- **Tekrarlayan randevu:** gün/hafta/ay aralıkla 2–52 tekrar; yerel saat korunur (yaz saati), ay sonu kuralı; çakışan tarihler kaydetmeden önce listelenir ve açık onayla atlanır. Seriyi "bu randevudan itibaren" taşıma veya iptal etme.
- **Bekleme listesi:** müşteri, hizmet/personel tercihi, tarih aralığı; bir randevu iptal edilince uygun bekleyenler gösterilir (mesaj otomatik gitmez).
- **Onam formları:** sürümlü metinler (Ayarlar › Onam formları), müşteri kartında onay kaydı (kâğıt/sözlü/ekranda), gerekçeli geri alma. Hukuki metin sağlanmaz.
- **Şifreli müşteri dosyaları:** fotoğraf, imzalı onam taraması, belge; dosya başına AES-256-GCM, önizleme yalnızca bellekte, her görüntüleme denetim kaydında, ayrı yetki (sekreter göremez), yedeğe dahil ve yeni bilgisayarda kurtarma anahtarıyla açılır, anonimleştirmede silinir.
- **Kurulum paketi ve güncelleme (Velopack):** kullanıcı başına kurulum (yönetici yetkisi yok), Ayarlar › Güncellemeler (yalnızca tıklayınca denetler/indirir, önce şifreli yedek alır), HTTPS'e sabitlenmiş güncelleme kaynağı, CI'da deneme kurulum paketi, etiketle taslak GitHub sürümü. Bkz. [docs/RELEASE.md](docs/RELEASE.md).
- 6 yeni izin (toplam 34): stok görüntüleme/yönetme, ürün satışı, onam kaydı, dosya görüntüleme/yönetme.
- Smoke test artık her sayfanın her sekmesini çizer.
- 16 yeni test (toplam 136).

### Değişti
- Yedek doğrulama mesajı müşteri dosyalarının yedeğe dahil olduğunu belirtir (önceki "fotoğraf içermez" metni artık doğru değildi).
- Veri klasörü adı `AppIdentity` sabitine taşındı; kurulum klasörü (`VernukoApp`) ile çakışmadığı testle güvence altında.

### Bilinen sınırlar
- Faz 2 ekranları ve kurulum paketi Windows'ta çalıştırılarak doğrulanmadı (Windows makinesi yok; Wine .NET 10'u çalıştıramıyor; CI sonuçlarına bu oturumdan erişilemedi).
- Yükleyici imzasız (SmartScreen uyarısı verir); sertifika alınınca imzalanacak.
- Otomatik SMS/WhatsApp, bulut yedek, lisans sunucusu ve diğer mesleklerin özel modülleri henüz yok.

## [0.1.0] — 2026-11-12 — Faz 0 + Faz 1 çekirdeği (geliştirme sürümü)

### Eklendi
- **Faz 0 belgeleri:** kaynaklı rakip ve pazar araştırması (12 uluslararası + 13 Türk ürün), meslek modül matrisi, veritabanı mimarisi, lisans/ödeme/imzalama kararı, yedekleme ve mesajlaşma mimarisi, tasarım sistemi, P0/P1/P2 iş listesi, güvenlik/KVKK, maliyet modeli, test planı.
- **.NET 10 LTS modüler monolit** (16 proje), merkezi paket yönetimi, analizörler hata seviyesinde, NuGet güvenlik denetimi.
- **Randevu motoru:** 10 durum ve geçiş kuralları, personel/oda/cihaz çakışma kontrolü (hazırlık–temizlik tamponlarıyla), müsait saat önerisi, çalışma saatleri, izin/tatil/kapalı gün, yeniden planlama, iptal/iptali geri alma, DST güvenli UTC saklama.
- **SQLite kalıcılık:** IMMEDIATE yazma işlemleri, WAL + synchronous=FULL, veritabanı seviyesinde çakışma tetikleyicisi, finans/seans/denetim tablolarında append-only tetikleyiciler, migration öncesi güvenlik kopyası ve hata halinde geri dönüş, yeni sürüm veritabanı koruması.
- **Müşteriler:** Türkçe arama, mükerrer uyarısı, arşiv, anonimleştirme, JSON/CSV dışa aktarım, T.C. kimlik sağlaması ve maskeleme, ayrı pazarlama izni.
- **Paket & seans defteri**, **cari hesap/kasa** (idempotent tahsilat, ters kayıtla düzeltme).
- **Güvenlik:** 7 rol, 28 işlem izni, PBKDF2 (600k), hesap kilidi, ekran kilidi, hash zincirli denetim günlüğü, yetkisiz erişim kaydı.
- **Şifreli yedekleme:** AES-256-GCM STREAM, kurtarma anahtarı (HKDF), DPAPI ile yerel anahtar, doğrulama, geri yükleme, GFS saklama.
- **Lisans istemcisi:** ECDSA P-256 imzalı belge, çevrimdışı tolerans, saat geri alma koruması, salt-okunur mod.
- **WPF uygulaması:** özel başlık çubuğu, kurulum sihirbazı, giriş/kilit, ana sayfa, randevular (gün/hafta/ay + hızlı randevu paneli), müşteriler, hizmetler/odalar/paket tanımları, personel/izinler, paket & seanslar, ödemeler, raporlar, ayarlar (işletme, kullanıcılar, yedekleme, entegrasyonlar ve maliyetler, lisans, denetim, hesabım); kendi ikon seti ve tasarım tokenları; demo modu; smoke test modu.
- **Testler:** 120 test (119 Linux'ta geçer, 1 yalnızca Windows'ta çalışır): domain, gerçek SQLite entegrasyon, eşzamanlılık, view model, statik XAML kontrolleri, başarı kriterleri uçtan uca.
- **CI:** Linux (derleme + test) ve Windows (derleme + test + yayın + smoke test + ekran görüntüsü artefaktı).

### Düzeltildi
- Aynı dakika içinde alınan iki yedeğin dosya adının çakışması (GUID v7'nin zaman ön eki kullanılıyordu; artık rastgele kısım kullanılıyor). Entegrasyon testi sırasında bulundu.

### Bilinen sınırlar
- Arayüz Windows'ta çalıştırılarak görsel doğrulanmadı (Windows CI sonucu bekleniyor).
- Otomatik SMS/WhatsApp, bulut yedek, lisans sunucusu, kurulum paketi ve diğer mesleklerin özel modülleri henüz yok.
