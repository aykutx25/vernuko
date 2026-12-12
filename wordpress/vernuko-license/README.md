# Vernuko Lisans — WordPress eklentisi

Vernuko masaüstü (Windows) programının lisans sunucusu, WordPress sitenizin içinde. iPhone/iPad uygulaması 0.18.0'dan beri bu sunucuyu kullanmaz: aboneliğini cihazın üzerinde App Store'la denetler. Ayrı sunucu (VPS) gerekmez. Dört satış yolu var; birini ya da birkaçını birlikte kullanabilirsiniz:

| Yol | Ne zaman | Bölüm |
|---|---|---|
| **Kendi satış sayfası** (WooCommerce gerekmez) | Tek düğmeyle satın alma; ödeme Stripe, iyzico ya da PayTR ile | [Kendi satış sayfası](#kendi-satış-sayfası-woocommerce-gerekmez) |
| **WooCommerce** | Sepet, kupon, hazır fatura eklentileri ve WooCommerce'in ödeme eklentileri (ör. Payment Plugins for Stripe WooCommerce) istiyorsanız. Vernuko temasının kurulum sayfası bu yolu kendisi kurar | Aşağıdaki ilk bölümler |
| **Dış sistem** | Satış WordPress dışında bir yerde (kendi uygulamanız, başka bir mağaza) | [Dış satış sistemi](#dış-satış-sistemi) |
| **App Store** (kullanılmıyor) | Uygulamanın 0.17.x sürümleri içindi; 0.18.0'dan beri uygulama bu yolu kullanmaz | [App Store satışları](#app-store-iphoneipad-satışları-150) |

**Ne yapar:**
- WooCommerce'te satılan ürün → ödeme tamamlanınca lisans anahtarı (`VRNK-…`). Anahtar müşteriye siparişin e-postasında, sipariş sayfasında ve **Hesabım › Lisanslarım**'da gösterilir.
- Masaüstü uygulama anahtarla etkinleşir. Haftada bir kendiliğinden yenilenir. İnternet yoksa 14 gün daha çalışır, sonra salt-okunur olur; **veriler asla silinmez**.
- Cihaz sınırı vardır. Bilgisayar değiştirmek için programda "Bu bilgisayardan kaldır" yapılır; bozulan bilgisayar müşteri tarafından Hesabım'dan, ya da yönetici tarafından kaldırılır.
  - **Cihaz değişikliği sınırı (1.5.1):** bir lisans 30 gün içinde en çok `max(3, bilgisayar sayısı × 3)` kez yeni bir cihazda etkinleşir. Kaldır/etkinleştir sırasıyla tek koltuk sınırsız cihaza hizmet edemez (kaldırılan cihazdaki belge haftalarca çevrimdışı çalışır). Koltuğu duran cihazın yeniden etkinleşmesi sayılmaz. Sınır dolunca 409 `license.device_limit` döner; mesaj yeniden denenebilecek tarihi söyler. Yönetici, Vernuko Lisans listesindeki **"Cihaz sınırını sıfırla"** düğmesiyle sayımı o lisans için baştan başlatır.
- Yenileme: Hesabım › Lisanslarım › **Yenile** (ayrı bir "Yenileme" ürünü). Süre, mevcut dönem sonunun üstüne eklenir.
  - **1.7.0:** hesap açmadan alan müşteri de yeniler: `/lisanslarim/` sayfasına e-postasına gelen bağlantıyla girer ve aynı **Yenile** düğmesini görür. Birden çok yenileme ürünü varsa (ör. yıllık ve aylık) her biri için ayrı düğme çıkar ("Yenile: 1 yıl, 2.999,00 TL").
  - **1.7.0:** yenileme siparişinin sayfası ve e-postası "Lisansınız yenilendi" der ve yeni bitiş tarihini yazar; anahtar değişmez.
- **Sipariş kendiliğinden tamamlanır (1.7.0):** yalnızca lisans içeren sipariş, ödeme alınınca "Tamamlandı" olur (WooCommerce sanal ürünü normalde "Hazırlanıyor"da bırakır). İmza anahtarları `wp-config.php` dosyasında yoksa sipariş "Hazırlanıyor"da kalır ve siparişe bir not düşer; anahtarları girdikten sonra siparişi "Tamamlandı" yaparsınız.
- **E-posta konusu (1.7.0):** lisans siparişinin "tamamlandı" e-postası "Vernuko lisans anahtarınız (sipariş N)" konusuyla gider; WooCommerce'in "siparişiniz yola çıktı" başlığı kullanılmaz.
- İade/iptal edilen sipariş: yeni lisans hemen biter; yenileme siparişinde eklenen süre geri alınır.
  - **1.5.1:** iade ya da iptal edilmiş lisans, yenileme satın alınarak geri açılamaz (yenileme sayfası ödeme almadan reddeder; dış satışta 409 `grant.cancelled`). Yönetici isterse "+365 gün" ile yeniden açar.
  - **1.5.1:** iade edilen yenilemeden sonra ödenmiş süre kalmıyorsa lisans hemen biter; eskiden 7 günlük ödeme toleransı kadar daha çalışıyordu.
- Sunucu tarafında deneme kaydı tutulur; program yeniden kurulsa da 30 günlük deneme baştan başlamaz.
- Güncelleme dosyaları yalnızca aboneliği süren kurulumlara verilir (isteğe bağlı).
- iPhone/iPad uygulaması bu siteye bağlanmaz (uygulama 0.18.0): App Store aboneliği cihazda Apple'ın StoreKit'iyle denetlenir, iPhone/iPad aboneleri App Store Connect'te görünür. Eklentideki App Store uç noktası duruyor ama kullanılmıyor ([App Store satışları](#app-store-iphoneipad-satışları-150)).
- Müşterilerin randevu/müşteri verisi bu siteye **gelmez**. Gelenler yalnızca lisans anahtarı, özetlenmiş cihaz kimliği ve etkinleştirme kimliğidir.

Ödeme yöntemi WooCommerce'in kendisinindir: eklenti, ödemeyi alan eklentinin siparişi "ödendi" saymasına bakar, hangisinin aldığına bakmaz. Payment Plugins for Stripe WooCommerce 4.0.22 ile kuruldu ve denendi (gerçek kart ödemesi dışında, aşağıda); iyzico, PayTR ve havale/EFT eklentileriyle de aynı yoldan çalışır. Havalede siparişi "Tamamlandı" yaptığınızda lisans oluşur.

## Programlar (1.4.0)
Aynı site birden fazla Vernuko programının lisansını satar. Tanımlı programlar:

| Kimlik | Program |
|---|---|
| `vernuko-desktop` | Vernuko Randevu (ilk programın kimliği; satılmış lisanslar ve kurulu programlar bunu taşıdığı için değişmez) |
| `vernuko-stok` | Vernuko Stok |
| `vernuko-teknik-servis` | Vernuko Teknik Servis |

- **Her lisans tek bir programındır.** Program, imzalı lisans belgesine (`prd`) yazılır.
  - Sunucu, anahtarı başka programda etkinleştirmez. Mesajı açıktır: "Bu lisans anahtarı Vernuko Stok içindir; Vernuko Randevu için kullanılamaz."
  - Masaüstü programı da başka programın belgesini kabul etmez (Vernuko 0.14.0 ve sonrası).
  - Program bilgisi göndermeyen eski Randevu sürümleri Randevu sayılır; reddedilen deneme koltuk tutmaz.
- **Paket, WooCommerce ürünü ve dış satış:** her biri bir program seçer.
  - Seçilmezse Randevu sayılır; 1.4.0 öncesi kayıtlar da böyledir.
  - Yenileme yalnızca aynı programın lisansına uygulanır.
- **Deneme:** her programda ayrıdır. Randevu'yu denemiş bilgisayar Stok'u da 30 gün dener.
- **Kurulum ve güncelleme dosyaları:** üç program tek kurulum dosyasını kullanır; **Vernuko Lisans › Sürümler** sayfasından bir kez yayınlanan sürüm üçünün indirme düğmesine ve güncellemesine gider (1.8.0). Bir programa ayrı dosya vermek isteyen site, sürüm klasöründe o programın kimliğiyle bir alt klasör açar (`vernuko-stok/`, `vernuko-teknik-servis/`); alt klasörde kurulum dosyası ya da güncelleme listesi varsa o program için o kullanılır.
  - Güncelleme beslemesi etkinleştirmenin programına bakar: kendi alt klasöründe liste varsa onu, yoksa ortak klasörü verir.
- **Satış ekranları:** satın alma sayfası, e-posta, sipariş sonucu, Lisanslarım ve yönetim listesi programın adını gösterir.
  - Paket listesi programlara göre gruplanır.
  - Lisanslarım'daki "Yenile" düğmesi, lisansın programına ait "Yenileme" paketini açar.
- **Yeni program eklemek:** `vernuko_license_products` süzgeci (kimlik → ad). Kimlik bir kez satışa çıktıktan sonra değiştirilmemeli.
- **Yükseltme:** 1.4.0'a geçişte `licenses` tablosuna `product` sütunu eklenir. Var olan bütün lisanslar Randevu olur.

## Kurulum
1. `vernuko-license.zip` dosyasını yükleyin: Eklentiler › Yeni ekle › Eklenti yükle. Sonra etkinleştirin. ZIP, GitHub Actions'ta "vernuko-license-wordpress-plugin" adıyla üretilir; isterseniz `wordpress/vernuko-license` klasörünü `wp-content/plugins/` altına kopyalayın.
2. Ayarlar › Kalıcı bağlantılar: **"Yazı adı"** seçili olmalı. "Düz" seçiliyse REST adresleri çalışmaz.
3. Yönetim menüsünde **Vernuko Lisans** › **Anahtarları oluştur**. Gösterilen üç satırı `wp-config.php` dosyasına, `/* That's all, stop editing! */` satırının üstüne yapıştırın. Bir kopyasını parola yöneticisinde saklayın. **Bu anahtarlar kaybolursa satılmış lisanslar yenilenemez.** Anahtarlar veritabanına yazılmaz.
4. Sayfayı yenileyin. Ekranda iki değer görünür:
   - `VERNUKO_LICENSE_SERVER_URL` (ör. `https://siteniz.com/wp-json/vernuko/`)
   - `VERNUKO_LICENSE_KEYS`

   İkisini GitHub deposunda Settings › Secrets and variables › Actions › **Variables** bölümüne girin; ikisi de gizli değildir. Bundan sonra yayınlanan sürüm, lisansı bu siteden alır.
5. Ürünler. Vernuko teması etkinse **Görünüm › Vernuko kurulumu › Mağaza ürünleri** formu fiyatını yazdığınız her program ve süre için satış ve yenileme ürününü oluşturur. Elle yapmak için WooCommerce › Ürünler › Yeni:
   - **Satış ürünü:** sanal ürün. Genel sekmesinde "Vernuko lisansı" işaretli, Tür "Yeni lisans"; paket adı, bilgisayar sayısı ve süre girilir.
   - **Yenileme ürünü:** aynı ayarlar, Tür "Yenileme". Müşteri bu ürünü yalnızca Hesabım › Lisanslarım'daki **Yenile** düğmesiyle sepete ekleyebilir.
6. (Yalnızca site bir ters vekil ya da CDN arkasındaysa, ör. Cloudflare) Ziyaretçinin gerçek adresinin geldiği başlığı yazın: `define('VERNUKO_LICENSE_CLIENT_IP_HEADER', 'HTTP_CF_CONNECTING_IP');`. Yoksa bütün istekler vekilin adresinden gelmiş sayılır; masaüstü kurulumları tek bir sınırı paylaşır ve biri bu sınırı doldurabilir. Vekil bu başlığı her istekte kendisi yazmıyorsa tanımlamayın, yoksa ziyaretçi kendi adresini seçebilir.
7. Kurulum dosyasını ve güncellemeleri **Vernuko Lisans › Sürümler** sayfasından yayınlayın (aşağıda "Sürümler" bölümü). `wp-config.php` dosyasına bir şey yazmak gerekmez. Programın güncellemeleri bu siteden alması için GitHub değişkenine `VERNUKO_UPDATE_URL=https://siteniz.com/wp-json/vernuko/v1/updates/feed` yazın; adres derleme sırasında programa işlenir.

### WooCommerce mağazasını açmadan önce
Vernuko teması 1.4.0 etkinse **Görünüm › Vernuko kurulumu** sayfası 1. ve 3. maddelerin ayarlarını kendisi yapar (para birimi ve biçimi, şartlar ve gizlilik sayfaları), ürünleri oluşturur ve kalanların durumunu "Satışa hazır mı?" listesinde gösterir; ayrıntı temanın README'sinde. Başka bir temayla hepsi WooCommerce'in kendi ayarıdır. Menü adları WooCommerce 11.3'ün Türkçe çevirisindeki gibidir.
1. **Dil ve para birimi:** Ayarlar › Genel › Site dili "Türkçe". WooCommerce › Ayarlar › Genel: para birimi (ör. Türk lirası), binlik ayırıcı `.`, ondalık ayırıcı `,`.
2. **Ödeme yöntemi:** bir ödeme eklentisi kurup hesabınıza bağlayın: Payment Plugins for Stripe WooCommerce (WooCommerce › Ayarlar › Ödemeler; önce deneme modunda bir satış yapın), ya da iyzico/PayTR'nin kendi WooCommerce eklentisi. Havale/EFT de açılabilir; o zaman lisans, siparişi "Tamamlandı" yaptığınızda oluşur. Hiç yöntem yoksa ödeme sayfası "Kullanılabilir ödeme yöntemi yok" yazar.
   - **Stripe eklentisi Stripe'a ne gönderir (4.0.22'nin kaynağından):** fatura adı, e-posta, telefon ve adres; sipariş numarası; ürün adları ve adetleri; müşterinin IP adresi ve tarayıcı bilgisi. Kart bilgisi sitenize uğramaz. Eklenti, Stripe'ın betiğini sepet ve ödeme sayfalarında yükler ve orada Stripe çerezleri yazılır. KVKK ve çerez metinlerinizde bunlar yazmalı; temanın taslakları yazar.
   - **İade:** parayı ödeme eklentisinin iade düğmesiyle ya da sağlayıcının panelinden iade edin. Lisansı durduran, WooCommerce siparişinin "İade edildi" ya da "İptal edildi" olmasıdır.
3. **Sözleşme onayı:** WooCommerce › Ayarlar › Gelişmiş › Sayfa kurulumu › "Şartlar ve koşullar" için ön bilgilendirme formu (ya da mesafeli satış sözleşmesi) sayfasını seçin. Gizlilik sayfası olarak KVKK aydınlatma metnini seçin (Ayarlar › Gizlilik). Ödeme sayfasını düzenleyicide açın; şartlar bloğunda "Onay kutusu gerektirir" seçeneğini açın. Müşteri kutuyu işaretlemeden sipariş veremez. Onay kutusunu tema da açmaz; bu adım elle yapılır.
4. **Ürün sayfası:** WooCommerce › Ayarlar › Ürünler › "Ürün değerlendirmelerini etkinleştir" kapatılabilir; lisans ürününde değerlendirme formu gereksiz. Ürünlere görsel ve "Programlar" gibi bir kategori verin; yoksa yer tutucu görsel ve "Uncategorized" görünür.
5. **Adet:** Bir satırda 3 adet alınırsa 3 ayrı lisans oluşur (yenilemede süre 3 kez uzar). Bunu istemiyorsanız ürünün Envanter sekmesinde "Tek tek satış" işaretleyin.
6. **Yayına alma:** Yeni kurulan mağaza "Çok yakında" modunda açılır; ziyaretçi mağaza yerine "Great things are on the horizon" sayfasını görür. Her şey hazır olunca WooCommerce › Ayarlar › Site görünürlüğü › **Yayında**.

## Kendi satış sayfası (WooCommerce gerekmez)
1. `wp-config.php` dosyasına kullandığınız sağlayıcının bilgilerini ekleyin. Bilgiler sağlayıcının mağaza panelinde yazar; yalnızca bu dosyada durur.
   ```php
   // Stripe (Stripe'ın kendi ödeme sayfası, 1.6.0)
   define('VERNUKO_STRIPE_SECRET_KEY', 'sk_live_...');       // deneme için sk_test_...
   define('VERNUKO_STRIPE_WEBHOOK_SECRET', 'whsec_...');     // isteğe bağlı ama önerilir; 2. adıma bakın
   // iyzico (Ortak Ödeme Sayfası)
   define('VERNUKO_IYZICO_API_KEY', '...');
   define('VERNUKO_IYZICO_SECRET_KEY', '...');
   define('VERNUKO_IYZICO_SANDBOX', true);   // test hesabı; canlıda false
   // PayTR (iFrame API)
   define('VERNUKO_PAYTR_MERCHANT_ID', '...');
   define('VERNUKO_PAYTR_MERCHANT_KEY', '...');
   define('VERNUKO_PAYTR_MERCHANT_SALT', '...');
   define('VERNUKO_PAYTR_TEST', true);       // test ödemesi; canlıda false
   ```
   `'...'` yerine sağlayıcının verdiği gerçek değerleri yazın. Boş bırakılan ya da örnekten kalan değerle (`'...'`, `'xxxx'`, `'your-api-key'`, `'<anahtar>'`; gizli anahtarlarda 8 karakterden kısa değer) sağlayıcı **kapalı** sayılır ve Paketler ve satış sayfası bunu söyler (1.5.1). Yoksa örnek değeri bilen herkes "ödendi" bildirimi imzalayabilirdi.
2. **Stripe (1.6.0):**
   - **Anahtar:** Stripe panelinde Developers › API keys › "Secret key" (`sk_live_…`; deneme ortamında `sk_test_…`). Kısıtlı anahtar (`rk_…`) da olur; "Checkout Sessions" için yazma izni yeter. `pk_…` ile başlayan yayımlanabilir anahtar ödeme başlatamaz; onu yazarsanız Stripe kapalı sayılır ve Paketler ve satış sayfası bunu söyler.
   - **Webhook (önerilir):** Developers › Webhooks › "Add destination". Adres: `https://siteniz.com/wp-json/vernuko/v1/pay/stripe`. Olaylar: `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`, `checkout.session.expired`. Stripe'ın gösterdiği imza sırrını (`whsec_…`) `VERNUKO_STRIPE_WEBHOOK_SECRET` satırına yazın. Deneme ve canlı ortamın anahtarı da sırrı da ayrıdır.
   - **Webhook olmadan** da satış çalışır: sonuç, müşteri siteye döndüğünde ve günlük işte Stripe'a sorulur. Fark şu: müşteri ödeyip siteye dönmeden sekmeyi kapatırsa anahtarı günlük işe kadar (en geç bir gün) gecikir; Siparişler'deki **"Stripe'a sor"** düğmesi beklemeden sorar.
   - **Para birimi:** siparişler Türk lirasıdır; Stripe'a `try` ve kuruş cinsinden tutar gönderilir. Para Stripe hesabınızın para birimine (ör. GBP) Stripe'ın kuruyla çevrilerek yatar.
   - **Stripe'a giden bilgi:** sipariş numarası, müşterinin e-posta adresi ve paketin adı. Ad, adres, telefon ve vergi bilgisi sitede kalır. Kart bilgisi sitenize hiç uğramaz; Stripe'ın sayfasında girilir. Sitenize Stripe'tan betik yüklenmez.
   - **İade:** parayı Stripe panelinden iade edin, sonra Siparişler'de "İade edildi"ye basın. Stripe'taki iade lisansı kendiliğinden durdurmaz.
3. **PayTR:** Mağaza paneli › Destek & Kurulum › Ayarlar › Bildirim URL'ye eklentinin gösterdiği adresi yazın: `https://siteniz.com/wp-json/vernuko/v1/pay/paytr`. Siteniz SSL'liyse https seçin.
4. Vernuko Lisans › **Paketler ve satış**: paketleri girin. Her pakette kısa ad, program, fiyat (KDV dahil TL), tür (yeni ya da yenileme), bilgisayar sayısı ve gün olur. Aynı sayfadan şu sayfaların adreslerini de verin:
   - mesafeli satış sözleşmesi ve ön bilgilendirme formu,
   - KVKK aydınlatma metni,
   - Lisanslarım sayfası,
   - satın alma sayfası (Lisanslarım'daki "Yenile" düğmesi, lisansın programına ait Yenileme paketini burada açar; eski "yenileme sayfası" ayarı yalnızca Randevu için ve bu yoksa kullanılır).
5. Sayfalar (temanızın içine istediğiniz yere):
   - Satın alma, tek paket: `[vernuko_satin_al plan="yillik"]`
   - Satın alma, tüm paketler tek sayfada: `[vernuko_satin_al]`. Adres `?paket=yillik` ile gelirse o paket açılır, gelmezse paket listesi görünür. Bu sayfanın adresini Paketler ve satış'ta "Satın alma sayfası" alanına yazın; Vernuko temasındaki fiyat fişi buraya gönderir.
   - Deneme indirme: `[vernuko_indir]` (program sayfasında `[vernuko_indir urun="vernuko-stok"]`, adres `/wp-json/vernuko/v1/indir?urun=vernuko-stok`). **Sürümler** sayfasından yayınlanan en yeni `…-Setup.exe` dosyası herkese açık indirilir; düğmenin altında sürüm ve boyut yazar. Üç program aynı dosyayı verir. Güncelleme beslemesi lisanslı kurulumlara kapalı kalır.
   - Yenileme: `[vernuko_satin_al plan="yenileme"]`. Lisanslarım'daki "Yenile" düğmesi bu sayfayı anahtarı doldurulmuş olarak açar. Anahtar adrese yazılmaz, form alanıyla (POST) gönderilir (1.5.1); adresteki anahtar sunucu günlüklerinde ve tarayıcı geçmişinde kalırdı.
   - Lisanslarım: `[vernuko_lisanslarim]`. Müşteri e-postasını yazar, 30 dakika geçerli bir giriş bağlantısı alır (parola yok). Bu sayfada anahtarını, bilgisayarlarını ve bitiş tarihini görür; bozulan bilgisayarı kaldırabilir.

**Akış:** Müşteri formu doldurur ve sözleşme ile KVKK kutularını işaretler. Ardından Stripe'ın ya da iyzico'nun ödeme sayfasına gider, ya da PayTR ödeme çerçevesi sayfanızda açılır.
- **Lisansın oluşması:** yalnızca sağlayıcının **doğrulanmış onayı** gelince ve ödenen tutar paketin fiyatına eşit ya da fazlaysa. Taksit farkı nedeniyle fazla olabilir; eksik ödeme ya da başka para birimi kabul edilmez. Stripe'da sonuç gizli anahtarla Stripe'tan sorulur ya da Stripe'ın imzaladığı webhook olayından okunur (oturumun `payment_status` alanı `paid` olmalı); iyzico'da sonuç iyzico'dan sorulup imzası doğrulanır; PayTR'de bildirimin imzası doğrulanır. Tarayıcının dönüş adresindeki `durum=ok` hiçbir şey kanıtlamaz. iyzico'da karşılaştırılan tutar müşteriden gerçekten çekilendir (`paidPrice`), isteğin yankısı olan sepet fiyatı (`price`) değil (1.5.1).
- Anahtar e-postayla gelir. Siparişi veren tarayıcıda ayrıca ekranda görünür.
- Aynı onay iki kez gelirse tek lisans oluşur ve tek e-posta gider.
- **Stripe'da müşteri vazgeçerse** (ödeme sayfasında geri okuna bastı): sipariş sayfası "Ödeme tamamlanmadı" der ve "Yeniden dene" düğmesi paketin formunu yeniden açar. Ödeme sayfasının süresi 24 saatte dolar; dolunca sipariş başarısız sayılır ve 3 gün sonra silinir.
- **Stripe ya da iyzico'da müşteri siteye geri dönmezse** (sekmeyi kapattı, bağlantı koptu): sipariş durum sayfası ve Siparişler'deki **"Stripe'a sor" / "iyzico'ya sor"** düğmesi sonucu sağlayıcıdan yeniden sorar. iyzico'nun dolandırıcılık incelemesindeki ödeme "bekliyor"da kalır, başarısız sayılmaz; inceleme bitince aynı yolla tamamlanır.
  - **Günlük iş (1.5.1, WP-Cron `vernuko_license_housekeeping`):** ödemesi başlatılmış ama sonucu gelmemiş Stripe ve iyzico siparişlerini kendiliğinden sağlayıcıya sorar; ödenmişse lisans oluşur ve e-posta gider. Sipariş, verildikten bir saat sonra, ilk üç gün günde bir, sonra haftada bir, silinmeden önce de son bir kez sorulur.
  - iyzico'nun dönüş adresi (`/wp-json/vernuko/v1/pay/iyzico`) herkese açıktır: iyzico'ya yalnızca bu sitenin ödeme bekleyen siparişi için ve bir adresten dakikada en çok 30 kez sorulur (1.5.1).
- **Bekleyen siparişlerin silinmesi (1.5.1):** ödenmemiş siparişler kişisel veri taşıdığı için günlük işte silinir; ödenmiş sipariş hiç silinmez.
  - Başarısız siparişler ve ödemesi hiç başlatılmamış olanlar: 3 gün sonra (eskisi gibi).
  - Ödemesi başlatılmış olanlar (Stripe ya da iyzico ödeme sayfası açılmış, PayTR kart formu gösterilmiş): **30 gün** sonra. Böyle bir sipariş, site haberdar olmadan ödenmiş olabilir; eskiden bunlar da 3 günde siliniyor, ödeme sonradan onaylansa bile lisans oluşmuyordu. Silinen sipariş numarası Siparişler sayfasında listelenir.
- **Sağlayıcı "ödendi" diyor ama sipariş kaydedilemiyorsa** (sipariş bulunamadı ya da silinmiş, tutar eksik, paketi ya da yenilenecek lisans artık yok): lisans oluşmaz. Durum denetim kaydına yazılır (`order.unmatched`: sağlayıcı, sipariş numarası, tutar, neden), Siparişler sayfasının başında gösterilir ve site yöneticisinin e-postasına sipariş başına bir kez bildirilir (1.5.1). PayTR'ye yine "OK" denir, yoksa PayTR aynı bildirimi durmadan yineler. Veritabanı hatası gibi geçici bir sorunda "OK" denmez; PayTR sonra yeniden dener.
- Sipariş, verildiği andaki paketi (bilgisayar sayısı, gün, paket adı) kendisiyle saklar: ödeme sırasında paketi değiştirmek ya da silmek o siparişi etkilemez.
- Satın alma, Lisanslarım ve sipariş sonucu sayfaları önbelleğe alınmaz (`DONOTCACHEPAGE` + `no-store`): önbellek eklentisi bir müşterinin anahtarlarını başkasına göstermesin.
- Görünüm: formlar temanın yazı tipini ve düğme stilini (`wp-element-button`) kullanır; ince ayar için `.vernuko-checkout`, `.vernuko-licenses`, `.vernuko-card` sınıfları.

**Siparişler sayfası:**
- **Bakılması gereken ödemeler (1.5.1):** sayfanın başında, son 30 günde sağlayıcının onayladığı ama lisansı oluşturulamayan ödemeler (kırmızı kutu) ve sonucu öğrenilemeden silinen siparişler görünür. Sipariş numarasını sağlayıcının panelinde arayın; ödeme gerçekse elle lisans oluşturun ya da parayı iade edin.
- **İade:** parayı sağlayıcının panelinden iade ettikten sonra "İade edildi"ye basın. Lisans durur; müşterinin bilgisayarındaki veriler silinmez.
- **Muhasebe dosyası:** "Muhasebe için CSV indir" seçilen ayın satışlarını indirir: fatura bilgileri, tutar, ödeme numarası. Ay ve tarihler sitenin saat dilimindedir (Ayarlar › Genel). `=`, `+`, `-`, `@` ile başlayan müşteri metinleri Excel'de formül olarak çalışmasın diye başına `'` konur.
- **Fiyat:** `4.990,00`, `4990` veya `49,90` yazılabilir. Tek nokta ve 1–2 hane (`49.90`) ondalık sayılır. Okunamayan fiyat tahmin edilmez; eski fiyat korunur ve uyarı çıkar.
- **Fatura:** bu eklenti fatura kesmez. e-Arşiv için CSV'yi mali müşavirinize ya da fatura programınıza verin.

**Test ortamında doğrulanması gerekenler** (gerçek hesapla denenmedi):
- **Stripe (1.6.0):** kod Stripe'ın belgelerine göre yazıldı (okunma: 2026-12-12) ve Stripe'ı taklit eden bir sunucuyla denendi; gerçek bir Stripe hesabıyla denenmedi. İlk iş `sk_test_…` anahtarıyla bir deneme satışı yapın (kart: `4242 4242 4242 4242`, ileri bir tarih, herhangi bir CVC):
  - Stripe hesabınız Türk lirasıyla tahsilat yapamıyorsa ödeme sayfası açılmaz ve satın alma formu Stripe'ın açıklamasını gösterir.
  - Webhook'u kurduysanız Stripe panelindeki olay teslimatının `200` aldığına bakın.
- iyzico test sunucusunun adresi (`sandbox-api.iyzipay.com`; resmi örneklerde geçiyor).
- iyzico'nun başarılı ödeme durumu değeri (`SUCCESS`). Farklıysa lisans oluşmaz, sipariş "bekliyor"da kalır. Güvenli taraf bu.
- iyzico kimlik numarası: müşteri 11 haneli TCKN girmezse `11111111111` gönderilir. iyzico'ya bunun kabul edilip edilmediğini sorun.

## Dış satış sistemi
Satış WordPress dışında olduğunda o sistem lisans sunucusuna haber verir. `wp-config.php` içine en az 32 karakterlik rastgele bir sır yazın: `define('VERNUKO_LICENSE_SALES_SECRET', '...');`. Aynı sırrı dış sisteme de verin; sır iki sunucu dışında hiçbir yerde durmamalı.

```
POST https://siteniz.com/wp-json/vernuko/v1/sales
X-Vernuko-Signature: t=<unix saniye>,v1=<hex HMAC-SHA256(sır, t + "." + gövde)>
{"saleId":"SIPARIS-1001","kind":"new","customerName":"…","email":"…","edition":"Standart","devices":2,"days":365,"product":"vernuko-desktop"}
→ {"saleId":"SIPARIS-1001","licenseId":"lic_…","licenseKey":"VRNK-…","paidUntilUtc":"…","devices":2,"product":"vernuko-desktop"}

Yenileme:  {"saleId":"SIPARIS-1002","kind":"renewal","licenseKey":"VRNK-…","days":365}
İade:      POST …/v1/sales/revoke  {"saleId":"SIPARIS-1001"}
```
- **Kurallar:**
  - İmza 5 dakikadan eskiyse reddedilir.
  - Aynı `saleId` ikinci kez gelirse aynı lisans döner, yeni lisans açılmaz. Yeniden denemek güvenlidir.
  - İade edilmiş satış tekrar lisans açmaz.
  - `product` yazılmazsa Randevu (`vernuko-desktop`). Bilinmeyen program 400 döner.
- **Örnek imza (PHP):** `"t=$t,v1=" . hash_hmac('sha256', "$t.$body", $secret)`

## App Store (iPhone/iPad) satışları (1.5.0)
> **Kullanılmıyor (uygulama 0.18.0).** iPhone/iPad uygulaması artık bu uç noktayı çağırmaz ve siteye hiç bağlanmaz; aboneliği cihazın üzerinde Apple'ın StoreKit'i doğrular ([docs/MOBILE.md](../../docs/MOBILE.md), "Satın alma (App Store)"). Bu bölümdeki kurulumu (In-App Purchase anahtarı, `wp-config.php` sabitleri) **yapmanız gerekmez**; sabitler tanımlı değilken uç nokta 503 döner ve başka hiçbir şeyi etkilemez. Bölüm, uygulamanın 0.17.x sürümlerinin nasıl çalıştığının kaydı olarak duruyor.

Apple, iPhone/iPad uygulamasında lisansın uygulamanın içinden satılmasını şart koşar (StoreKit, otomatik yenilenen yıllık abonelik).
- Uygulama, satın almadan sonra App Store işlem numarasını gönderir.
- Eklenti işlemi Apple'ın App Store Server API'sine sorar ve doğrular. Sonra masaüstünün `v1/activate`'ten aldığı imzalı lisans belgesinin aynısını döndürür; uygulamanın çevrimdışı lisans denetimi değişmeden çalışır.
- Sunucuya yalnızca işlem numarası, özetlenmiş cihaz kimliği ve program gelir. Apple hesabı, ad, e-posta ya da işletme verisi gelmez.

### App Store Connect'te
1. Uygulamanın kaydı ve Bundle ID'si (ör. `com.vernuko.app`).
2. **Abonelikler:** bir abonelik grubu (ör. "Vernuko") ve içinde üç otomatik yenilenen abonelik, süresi **1 yıl**:

   | Ürün kimliği (Product ID) | Program |
   |---|---|
   | `vernuko.randevu.yillik` | Vernuko Randevu |
   | `vernuko.stok.yillik` | Vernuko Stok |
   | `vernuko.servis.yillik` | Vernuko Teknik Servis |

   - Fiyat, ad ve açıklama App Store Connect'te girilir; eklenti fiyatı bilmez.
   - Üçü aynı gruptaysa bir Apple hesabı aynı anda tek Vernuko aboneliği taşır. Grup içinde program değiştirilirse yeni programın ayrı lisansı açılır; **eski programın lisansı, Apple aboneliğin artık öteki programda olduğunu bildirdiğinde biter** (1.5.1; eskiden kendi dönem sonuna kadar çalışıyor, tek abonelikle iki program kullanılabiliyordu). Abonelik eski programa geri dönerse o programın lisansı yeniden açılır. İki programı birlikte kullanacak işletmeler için ürünleri ayrı gruplara koyun; eklenti iki düzende de çalışır.
   - Başka ürün kimlikleri için `vernuko_license_appstore_products` süzgeci (ürün kimliği → program kimliği).
   - Aile Paylaşımı'nı açmayın: açılırsa paylaşılan satın almalar da lisans alır.
3. **Anahtar:** Users and Access › Integrations › **In-App Purchase** › yeni anahtar. `.p8` dosyası yalnızca bir kez indirilir. Aynı sayfada **Issuer ID** ve anahtarın **Key ID**'si yazar.

### wp-config.php
```php
define('VERNUKO_APPSTORE_ISSUER_ID', '57246542-96fe-1a63-e053-0824d011072a');
define('VERNUKO_APPSTORE_KEY_ID', '2X9R4HXF34');
define('VERNUKO_APPSTORE_PRIVATE_KEY', '-----BEGIN PRIVATE KEY-----
...
-----END PRIVATE KEY-----');   // .p8 içeriği; ya da web kökü dışındaki .p8 dosyasının yolu
define('VERNUKO_APPSTORE_BUNDLE_ID', 'com.vernuko.app');
// define('VERNUKO_APPSTORE_ALLOW_SANDBOX', false);   // isteğe bağlı; varsayılan true
```
- İlk dördü yoksa ya da anahtar okunamıyorsa uç nokta 503 `appstore.not_configured` döner: "App Store satışı bu sunucuda kurulu değil."
- **Sandbox** (varsayılan açık): App Review, uygulamayı incelerken **canlı sunucuya karşı sandbox'ta** satın alır; TestFlight da öyle. Bu yüzden sandbox satın alması varsayılan olarak lisans vermeye devam eder.
  - Sandbox'ta yıllık abonelik yaklaşık 1 saatte biter (en çok 12 kez yenilenir). Lisans da o tarihte biter.
  - **1.5.1:** sandbox lisansı Apple'ın dönem sonundan sonra 7 gün değil **24 saat** daha çalışır. Sandbox satın alması bedavadır ve istenildiği kadar yinelenebilir; bir inceleme oturumuna yeter, bedava bir haftaya dönüşmez. Lisans veritabanında `sandbox` olarak işaretlenir.
  - Yönetim listesinde müşteri adı "App Store deneme alımı (Sandbox)", kaynak "App Store **Sandbox**" olur; gerçek satışla karışmaz.
  - `false` yapılırsa sandbox satın almaları reddedilir; App Review de satın almayı deneyemez. Uygulama incelemeden geçtikten sonra kapatmak, bir sonraki sürüm incelemeye girmeden yeniden açmak en sıkı kullanımdır.
  - Değer yalnızca `true`/`false` (ya da `1`/`0`, `'on'`/`'off'`, `'yes'`/`'no'`) olarak okunur. Okunamayan değer (ör. `'flase'`) **kapalı** sayılır ve Vernuko Lisans sayfası uyarır (1.5.1; eskiden açık sayılıyordu).
- Yalnızca testler için, **canlı sitede asla**:
  - `VERNUKO_APPSTORE_TEST_MODE` (`true`): aşağıdaki iki ayar yalnızca bununla birlikte geçerlidir (1.5.1). Açıkken Vernuko Lisans sayfasında kırmızı uyarı çıkar. Test modu yokken yazılmış `VERNUKO_APPSTORE_API_BASE`/`VERNUKO_APPSTORE_ROOT_CA` yok sayılır (sayfa bunu da söyler) ve istekler Apple'a gider.
  - `VERNUKO_APPSTORE_API_BASE`: iki Apple sunucusunun yerine geçer. Üretim istekleri `{base}/inApps/v1/…`, sandbox istekleri `{base}/sandbox/inApps/v1/…` adresine gider. O adresi yöneten, neyin satın alma sayıldığına karar verir.
  - `VERNUKO_APPSTORE_ROOT_CA`: sahte zincirin kökü. Yalnızca `VERNUKO_APPSTORE_API_BASE` ile birlikte geçerlidir; gerçek Apple sunucularının yanıtında her zaman Apple'ın kökü aranır.

### Uç nokta
```
POST https://siteniz.com/wp-json/vernuko/v1/appstore
{"transactionId":"2000000123456789","deviceHash":"<hex>","product":"vernuko-stok","machineLabel":"iPhone"}
→ 200 {"license":"<imzalı belge>","activationId":"act_…"}        v1/activate ile aynı
→ 4xx/5xx {"code":"…","message":"…"}                              v1/activate ile aynı biçim
```
- `product` isteğe bağlı: uygulamanın çalıştığı program. Yazılmazsa satın alınan program kullanılır.
- `machineLabel` isteğe bağlı: yönetim listesinde cihazın adı.
- İstek sınırı `v1/activate` ile aynıdır (IP başına dakikada 30).

| Durum | `code` | Ne zaman |
|---|---|---|
| 400 | `appstore.transaction` | İşlem numarası eksik ya da rakam değil; Apple da geçersiz derse |
| 400 | `request.device` | Cihaz bilgisi eksik (Apple'a sorulmaz) |
| 400 | `license.product` | Bilinmeyen program |
| 400 | `appstore.product` | Ürün kimliği bir Vernuko programına eşlenmiyor |
| 400 | `appstore.type` | Otomatik yenilenen abonelik değil |
| 403 | `appstore.bundle` | Başka bir uygulamanın satın alması |
| 403 | `appstore.revoked` | Apple iade etti ya da iptal etti; lisans durdurulur |
| 403 | `appstore.expired` | Abonelik dönemi bitmiş; lisans açılmaz |
| 403 | `license.ended` | Lisansın süresi dolmuş (`v1/activate` ile aynı) |
| 404 | `appstore.not_found` | Apple işlemi bulamadı (üretimde, sandbox açıksa sandbox'ta da) |
| 409 | `license.wrong_product` | "Bu satın alma Vernuko Stok içindir; Vernuko Randevu için kullanılamaz." |
| 409 | `license.seats` | İki cihaz dolu; mesaj, hiç açılmayan cihazın yerinin kendiliğinden boşalacağı tarihi söyler |
| 409 | `license.device_limit` | 30 günde çok fazla yeni cihaz (1.5.1; `v1/activate` ile aynı) |
| 409 | `appstore.upgraded` | Abonelik başka bir Vernuko aboneliğiyle değiştirilmiş (eski programın lisansı o anda Apple'a sorulup bitirilir) |
| 429 | `request.rate_limited` | İstek sınırı |
| 500 | `server.error` | Sunucuda beklenmeyen hata (ör. veritabanı); ayrıntı yanıtta yer almaz (1.5.1; bütün uç noktalarda) |
| 502 | `appstore.verify` | Apple'ın yanıtı doğrulanamadı (imza, zincir, içerik) |
| 502 | `appstore.unavailable` | Apple'a ulaşılamadı ya da Apple 429/5xx döndü |
| 503 | `appstore.auth` | Apple JWT'yi reddetti (401): Issuer ID, Key ID, `.p8` ya da Bundle ID yanlış |
| 503 | `appstore.not_configured`, `server.not_configured` | App Store ya da lisans sunucusu kurulmamış |

### Kurallar
- **Bir abonelik, bir lisans:** Apple'ın `originalTransactionId`'si ve program başına tek lisans; satış kaydının anahtarı `appstore:<originalTransactionId>:<program>`.
  - 2 cihaz (iPhone ve iPad), paket "App Store". Yönetim listesinde kaynak "App Store" görünür.
  - Müşteri adı "App Store müşterisi". Not alanında `originalTransactionId` yazar; yönetimdeki arama onu da bulur.
- **Süre:** lisans Apple'ın `expiresDate` anında biter. Belge, öteki lisanslar gibi 7 gün tolerans taşır (sandbox lisansı 24 saat).
- **Yenileme:** aynı aboneliğin yeni işlemi lisansı Apple'ın yeni tarihine uzatır. Süre hiç kısalmaz; eski işlem yeniden gelse de.
- **Apple'a yeniden sorma (1.5.1):** uygulamanın olağan `v1/refresh` isteğinde eklenti, lisans başına **en çok 24 saatte bir**, aboneliğin son durumunu Apple'dan kendisi sorar (Get All Subscription Statuses; son denetim zamanı lisansta `store_checked_at` olarak tutulur). Uygulamanın bir şey göndermesi gerekmez; istek ve yanıt biçimi değişmedi.
  - Apple iade etmiş ya da iptal etmişse lisans durur; yenilemişse dönem sonu uzar; abonelik başka programa geçmişse eski programın lisansı biter.
  - Yalnızca Apple'ın imzaladığı alanlara bakılır (`productId`, `expiresDate`, `revocationDate`); yanıttaki imzasız `status` alanı kullanılmaz.
  - **Apple'a ulaşılamazsa ya da yanıtı doğrulanamazsa hiçbir şey değişmez:** lisans olduğu gibi kalır, bir sonraki `v1/refresh` yeniden sorar. Apple'daki bir kesinti ödeyen müşteriyi kilitlemez. Bu sorgu en çok 8 saniye bekler.
  - `v1/appstore` de aynı denetimi yapar: uygulama eski bir işlemi göndererek sonraki dönemin iadesini ya da program değişikliğini atlatamaz.
  - Apple'ın bildirdiği ürün kimliği bu sitede bir programa eşlenmiyorsa hiçbir lisans durdurulmaz.
- **Kaybolan ya da değiştirilen cihaz (1.5.1):** App Store müşterisinin cihaz kaldırabileceği bir sayfa yoktur. İki cihaz doluyken yeni bir cihaz gelirse, en uzun süredir görülmeyen cihazın yeri, o cihaz **21 gündür** sunucuya hiç uğramadıysa kendiliğinden yeni cihaza verilir (o cihazdaki belgenin çevrimdışı süresi de o zamana kadar dolmuştur). Son 21 günde görülen cihazın yeri alınmaz; mesaj yerin boşalacağı tarihi söyler. Cihaz değişikliği sınırı burada da geçerlidir (2 cihaz: 30 günde 6 yeni cihaz) ve sınır doluysa kimsenin yeri alınmaz. Bu kural yalnızca App Store lisansları içindir.
- **Tekrar:** aynı işlem tekrar gelirse yeni lisans açılmaz; aynı cihaz aynı etkinleştirmeyi alır. Aynı anda gelen iki istek de tek lisans açar.
- **İade veya iptal** (`revocationDate`):
  - Lisans hemen durur (`revokeOrder`), istek hata alır. Müşterinin verileri silinmez.
  - Eski bir dönemin iadesi, sonradan ödenmiş dönemi durdurmaz.
  - İadeden sonra yeniden abone olunursa aynı lisans yeniden açılır.
- **Yalnızca otomatik yenilenen abonelik** kabul edilir. Tek seferlik satın alma (non-consumable) Apple'da süresizdir; yıllık lisans onunla satılamaz. Yenilenmeyen abonelik de şimdilik kabul edilmez.
- **Uygulama tarafı:** satın almadan ve her yenilemeden sonra **en son işlemin** numarasını göndermeli (StoreKit: `Transaction.currentEntitlements`, `Transaction.updates`). İlk satın almanın numarası bir yıl sonra süresi dolmuş işlemi gösterir.

### Ne doğrulanır, ne doğrulanmaz
**Doğrulanan:**
- İstek Apple'ın sunucusuna TLS ile gider (WordPress sertifikayı doğrular) ve In-App Purchase anahtarıyla imzalı ES256 JWT taşır (`iss`, `iat`, `exp` 10 dakika, `aud`, `bid`).
- Yanıttaki `signedTransactionInfo`'nun ES256 imzası, `x5c` başlığındaki yaprak sertifikayla doğrulanır.
- Sertifika zinciri: yaprak ← ara sertifika ← **Apple Root CA - G3**.
  - Kök eklentiye gömülüdür (SHA-256 `63:34:3A:BF:…:65:3E:91:79`); zincirdeki kök bayt bayt aynı olmalı.
  - Her imza OpenSSL ile doğrulanır. Geçerlilik tarihlerine imza anında bakılır.
  - Ara sertifika CA olmalı. Apple'ın işaret uzantıları aranır: yaprakta `1.2.840.113635.100.6.11.1`, arada `1.2.840.113635.100.6.2.1`.
- İçerik: istenen işlem numarası, ortam (üretim sunucusundan sandbox işlemi kabul edilmez), `bundleId`, tür, ürün kimliği, iade, yükseltme, bitiş tarihi.

**Doğrulanmayan ve henüz yapılmayan:**
- Sertifika iptal denetimi (OCSP/CRL). Apple'ın kendi kütüphanesinde de isteğe bağlıdır.
- **App Store Server Notifications** yok: Apple iade ve yenilemeleri siteye kendisi bildirmez. Onun yerine eklenti sorar (1.5.1, yukarıda "Apple'a yeniden sorma"):
  - İade ve yenileme, uygulamanın bir sonraki `v1/refresh` isteğinde görülür; Apple'a lisans başına en çok 24 saatte bir sorulur. Uygulama, açıkken, belgesi bir günlük olunca kendiliğinden yeniler; yani iade yaklaşık bir gün içinde sunucuya ulaşır.
  - Uygulama hiç açılmıyorsa sunucudaki kayıt eski kalır; cihazdaki belge de en çok kendi çevrimdışı süresi kadar çalışır. İade edilmiş lisansın cihazda hemen kapanması ayrıca uygulama tarafında bir değişiklik ister (bu sürümde yok).
- Gerçek Apple hesabıyla denenmedi; sahte Apple sunucusu ve sahte sertifika zinciriyle denendi.

Apple sunucuları: `api.storekit.apple.com` ve `api.storekit-sandbox.apple.com`. Apple bunları 2026-05-05'ten beri öneriyor; eski `api.storekit[-sandbox].itunes.apple.com` adresleri de çalışıyor.

## Sürümler: kurulum dosyası ve güncellemeler (1.8.0)

**Vernuko Lisans › Sürümler** sayfası Windows programının yeni sürümünü siteye koyar. FTP, dosya yöneticisi ya da `wp-config.php` gerekmez.

**Yeni sürüm yayınlamak:**
1. Sürümün üç dosyasını bilgisayarınıza indirin: `VernukoApp-win-Setup.exe`, `VernukoApp-<sürüm>-full.nupkg`, `releases.win.json`. Sürüm etiketi gönderilince GitHub'daki taslak sürümün "Assets" başlığı altında dururlar ([docs/RELEASE.md](../../docs/RELEASE.md)). Listede fark paketi (`…-delta.nupkg`) de geçiyorsa onu da indirin.
2. Sürümler sayfasında üçünü birden seçip **Dosyaları yükle** düğmesine basın. Dosyalar küçük parçalar halinde gider (sunucunun yükleme sınırının altında); bağlantı koparsa kaldığı yerden sürer.
3. Sayfa dosyaları denetler ve sonucu gösterir. Eksik ya da bozuk dosya yoksa **Yayınla** düğmesi açılır. Basana kadar sitede hiçbir şey değişmez; **Yüklenenleri sil** her şeyi geri alır.

**Denetimler:**
- Yalnızca üç tür dosya kabul edilir: `…-Setup.exe` (bir Windows programı olmalı), `…-full.nupkg` / `…-delta.nupkg` (bir zip olmalı), `releases.win.json`. Başka dosya yüklenemez.
- Listenin andığı her paketin boyutu ve SHA256 özeti (yoksa SHA1) listeyle karşılaştırılır; yolda bozulan dosya yayınlanamaz.
- Liste olmadan, kurulum dosyası olmadan ya da listede adı geçen bir paket eksikken yayınlanamaz.
- Yayındakinden eski bir sürüm uyarıyla yayınlanabilir (kurulu programlar eski sürüme dönmez).

**Yayınlayınca:** önce paketler, sonra kurulum dosyası, en son liste yerine konur; yeni listenin anmadığı eski paketler ve eski kurulum dosyası silinir. İndirme düğmesi yeni sürümü verir, kurulu programlar bir sonraki "Denetle"de yeni sürümü görür.

**Dosyaların yeri:**
- Eklenti kendi klasörünü kullanır: `wp-content/uploads/vernuko-surumler-<rastgele 20 karakter>/`. Klasörde doğrudan erişimi kapatan bir `.htaccess` vardır (Apache, LiteSpeed). nginx bu dosyayı okumaz; orada koruma klasör adının tahmin edilemez olmasıdır. Ad hiçbir sayfada geçmez; dosyalar yalnızca eklentinin indirme ve güncelleme adreslerinden verilir.
- Kendi klasörünüzü kullanmak isterseniz (ör. web kökünün dışında) `wp-config.php` dosyasına `define('VERNUKO_LICENSE_RELEASES_DIR', '/home/kullanici/vernuko-releases');` yazın. Sürümler sayfası o klasöre yükler; klasör PHP tarafından yazılabilir olmalıdır. Satırı silerseniz eklenti kendi klasörüne döner (dosyalar taşınmaz).
- Yüklenen dosyalar yayınlanana kadar klasörün içindeki `_yukleme/` alt klasöründe bekler; oradan hiçbir şey verilmez.

**Neler denendi (2026-12-12):**
- `tests/releases-test.php`: 130 kontrol (dosya adları, parça sırası, yanıtı kaybolan parça, boyut ve özet denetimi, yayın sırası, eski dosyaların silinmesi, programların alt klasörleri).
- Tarayıcıda, WordPress 7.2 üzerinde: CI'ın ürettiği gerçek Velopack dosyaları (89 MB kurulum dosyası, 81 MB paket, `releases.win.json`) yüklendi, denetimden geçti ve yayınlandı; üç programın indirme düğmesi aynı dosyayı verdi; lisanslı bir Stok kurulumu listeyi ve paketi güncelleme adresinden bire bir aynı aldı, kimliksiz istek 403 aldı.
- Bozuk paket, kurulum dosyası gibi adlandırılmış bir metin dosyası, gerekmeyen dosya, yarıda kopan bağlantı ve yanıtı kaybolan parça tarayıcıda denendi.
- **Denenmedi:** gerçek barındırmadaki yükleme sınırları ve hız (yalnızca yerel sunucuda denendi); kurulu bir Windows programının bu siteden gerçek bir güncelleme alması.


## Yönetim
Vernuko Lisans sayfasından:
- elle lisans oluşturma (mağaza dışı satış),
- arama, anahtarı yeniden gösterme (denetim kaydına yazılır),
- +365 gün, iptal (ödenmiş dönem sonuna kadar çalışır; iptal edilmiş lisans yenileme satın alınarak geri açılamaz, "+365 gün" yeniden açar),
- bilgisayar kaldırma,
- cihaz değişikliği sınırını sıfırlama (1.5.1; cihazı gerçekten bozulan müşteri için).

App Store test ayarları açıksa ya da `VERNUKO_APPSTORE_ALLOW_SANDBOX` okunamıyorsa sayfanın başında uyarı çıkar (1.5.1).

## Güvenlik
- Özel imzalama anahtarı yalnızca `wp-config.php` dosyasındadır. "Anahtarları oluştur" onu yalnızca o yanıtta gösterir; veritabanına (geçici kayıt dahil) yazılmaz. Masaüstü uygulamada yalnızca açık anahtar bulunur; sahte lisans üretilemez.
- **Hesabım › Lisanslarım** yalnızca o hesapla alınmış lisansları gösterir. WooCommerce'te hesap e-postası doğrulama olmadan değiştirilebildiği için e-postayla eşleştirme yapılmaz; misafir olarak ya da kendi satış sayfasından alınan lisanslara Lisanslarım sayfasındaki e-posta bağlantısıyla erişilir.
- **Kim yenileyebilir (1.7.0):** yenileme ürünü yalnızca lisansın sahibi olan hesapla ya da e-posta bağlantısıyla o adresin sahibi olduğunu göstermiş ziyaretçiyle sepete girer; adres lisansın e-postasıyla birebir aynı olmalıdır (benzer adres ve değiştirilmiş çerez reddedilir; ikisi de testte).
- Aynı anda gelen iki etkinleştirme aynı boş yeri kapamaz: lisans satırı kilitlenerek sırayla işlenir.
- Güncelleme (zip yükleme, otomatik güncelleme) sonrası tablolar ilk istekte kendiliğinden güncellenir; eklentiyi kapatıp açmak gerekmez.
- Lisans anahtarı veritabanında saklanmaz, yalnızca SHA-256 özeti tutulur. Anahtar, lisans kimliği ve sırdan yeniden türetilir.
- Uç noktalar IP başına dakikada 30 istekle sınırlıdır; iyzico'nun dönüş adresi de (1.5.1). Yönetim işlemleri WordPress yetkisi (`manage_woocommerce`) ve nonce ister.
- Beklenmeyen bir hata (ör. veritabanı) uç noktadan PHP hatası olarak taşmaz: yanıt 500 `server.error` ve genel bir mesajdır; sunucu günlüğüne yalnızca hatanın yeri yazılır, SQL ya da kişisel veri yazılmaz (1.5.1).
- Eklenti lisans anahtarını hiçbir adrese (URL) yazmaz (1.5.1).
- Hazır "lisans yöneticisi" eklentilerinin aksine, mağazanızın API anahtarı programa konmaz.
- App Store'un In-App Purchase anahtarı (`.p8`) yalnızca `wp-config.php`'de ya da orada yolu yazılan dosyadadır; veritabanına yazılmaz. Uygulamaya hiçbir Apple anahtarı konmaz.

## Neler denendi (kendi satış sayfası, 2026-11-13)
Gerçek WordPress'te, gerçek HTTP istekleriyle denendi. iyzico ve PayTR yerine, imzaları belgelerdeki formülle kontrol eden sahte sunucular kullanıldı.
- **Form:** onay kutuları olmadan ve hatalı bilgiyle ödeme başlamıyor.
- **iyzico:** yönlendirme ve dönüş çalışıyor. Lisans ve e-posta oluşuyor; dönüş tekrarlansa da tek lisans.
- **PayTR:** sahte bildirim reddediliyor; tekrar gelen bildirime "OK" dönüyor ama tek lisans oluşuyor. Onay gelene kadar sayfa bekliyor.
- **Lisanslarım:** kayıtsız adrese e-posta gitmiyor ve yanıt aynı. Oynanmış bağlantı girişi açmıyor. Bilgisayar kaldırma çalışıyor.
- **Yenileme:** süre uzuyor, e-posta gidiyor.
- **Dış satış bağlantısı:** imzasız ya da eski istek reddediliyor; tekrar ve iade doğru çalışıyor.
- PHP testleri: `tests/core-test.php` (33 kontrol) ve `tests/sales-test.php` (51 kontrol).
- **1.2.0 (2026-11-14):** güncel eklenti aynı sitede yeniden denendi: tablo yükseltmesi, müşteri dönmeden iyzico onayı, PayTR bildirimi, hesap e-postasını değiştirerek başkasının lisansını görme denemesi (görünmüyor), önbellek başlıkları, telefon ve masaüstü genişliğinde görünüm.
- **1.3.0 (2026-11-14):** Vernuko satış temasıyla, WordPress 7.1.4 üzerinde denendi.
  - Paketsiz satın alma sayfası paket listesini gösteriyor; `?paket=` ile doğru form açılıyor.
  - Temadaki fiyat fişinden gelen bağlantı doğru paketi açıyor.
  - `[vernuko_indir]` sürümü ve boyutu gösteriyor; `/wp-json/vernuko/v1/indir` dosyayı indiriyor (deneme dosyasıyla).
- **1.4.0 (2026-11-14):** aynı sitede, 1.3.0 veritabanının üstüne kurularak denendi.
  - Yükseltmede var olan lisanslar Randevu oldu.
  - Stok paketleri tanımlanınca Stok iyzico (sahte sunucu) ile satın alındı. Sipariş sayfası, e-posta ("Vernuko Stok lisansınız") ve Lisanslarım programı gösterdi.
  - "Yenile" düğmesi Stok yenilemesini açtı.
  - Stok anahtarı program bilgisi göndermeyen istemcide 409 ile reddedildi, `product: vernuko-stok` ile etkinleşti.
  - Stok kurulum dosyası `vernuko-stok/` klasöründen indirildi.
  - Masaüstü istemcisi PHP sunucusunda Stok anahtarını açık mesajla reddetti (`WordPressPluginTests`).
  - PHP testleri: `core-test.php` 53, `sales-test.php` 61 kontrol.
- **1.5.0 (2026-12-02), App Store:** gerçek Apple yerine sahte App Store sunucusu ve sahte sertifika zinciriyle denendi.
  - `tests/appstore-test.php` (82 kontrol): JWT ve imzası, Apple'ın gerçek kökü ve ara sertifikası, sahte ya da bozuk yanıtlar, yeni satın alma, tekrar, iki cihaz, yenileme, iade ve yeniden abonelik, sandbox, Apple'ın hataları, ayarlar.
  - HTTP üzerinden uçtan uca: `tests/dev-server.php` ve `tests/fake-apple-server.php` (`php -S`). Yeni satın alma, tekrar, `v1/refresh`, yanlış program, sandbox, iade, Apple hatası, kurulmamış sunucu.
  - Gerçek WordPress'te ve gerçek bir App Store satın almasıyla denenmedi.
- **1.5.1 (2026-12-03), güvenlik denetimi düzeltmeleri:** her düzeltme için önce başarısız olan bir kontrol yazıldı.
  - `tests/core-test.php` (73 kontrol): cihaz değişikliği sınırı ve sıfırlanması, iade edilmiş lisansın yenilenememesi, iade edilen yenilemenin süre bırakmaması, veritabanı hatasında 500 `server.error`, 1.5.0 veritabanının yerinde yükseltilmesi.
  - `tests/sales-test.php` (119 kontrol): iyzico'da ödenen tutar, örnek değerli sağlayıcı ayarları, bekleyen siparişlerin silinme kuralları ve iyzico'ya sorulması, eşleşmeyen ödemeler.
  - `tests/appstore-test.php` (139 kontrol): `v1/refresh` ile iade, yenileme ve program değişikliği; Apple'a ulaşılamaması; sandbox toleransı; test modu; 21 günde boşalan cihaz yeri.
  - **WordPress katmanı** (`src/Plugin.php`, `src/Checkout.php`) ilk kez PHP testlerinde: `tests/wp-stubs.php`, WordPress'in yerine geçen en küçük işlevler ve SQLite üzerinde `$wpdb`. iyzico dönüşünde istek sınırı, PayTR yanıtı, günlük iş, "Yenile" formu, uç noktalarda `server.error`, yönetici sayfasındaki uyarılar. Bunlar WordPress'in kendisini doğrulamaz.
  - Gerçek WordPress'te, MySQL/MariaDB'de (`dbDelta` ile sütun ekleme), gerçek Apple/iyzico/PayTR ile **denenmedi**.

## Neler denendi (WooCommerce)
- Çekirdek: `php tests/core-test.php` (33 kontrol).
- Masaüstü istemcisiyle PHP sunucusu üzerinden etkinleştirme, yenileme, taşıma ve deneme kaydı: `WordPressPluginTests` (.NET).
- Gerçek WordPress 6.x + WooCommerce 11.3 (SQLite) üzerinde (2026-11-13):
  - Kartla ödemede anahtar "Sipariş alındı" e-postasında; havalede "Tamamlandı" e-postasında.
  - Yöneticiye giden e-postada anahtar yok.
  - Aynı sipariş iki kez işlense de tek lisans oluşuyor.
  - Yenileme ve iade akışları; başkasının lisansı yenilenemiyor.
  - Hesabım sayfası ve yönetici ekranı.
  - Masaüstü istemcisi gerçek siteden etkinleştirme, yenileme ve kaldırma yaptı.
  - İstek sınırı (30. istekten sonra 429).
- Aynı sitede eklenti 1.4.1 ve tema 1.3.1 ile, Türkçe dil paketi ve Türk lirasıyla (2026-11-17):
  - Randevu, Stok ve Teknik Servis ürünlerinin her birinden sipariş: ödeme tamamlanınca o programın lisansı oluştu, ikinci işlemde yenisi oluşmadı.
  - Stok yenilemesi Stok lisansını 365 gün uzattı; Randevu lisansına uygulanamadı. İade edilen siparişin lisansı durdu.
  - Mağaza, ürün, sepet ve ödeme sayfaları temayla açıldı (1440 ve 390 piksel): konsol hatası ve yatay kaydırma yok. Ödeme sayfasında temanın logosu var.

- Eklenti 1.7.0 ve tema 1.4.0 ile, boş bir WordPress 7.2 (Türkçe, MariaDB 10.11, PHP 8.3) + WooCommerce 11.3.2 + Payment Plugins for Stripe WooCommerce 4.0.22 üzerinde (2026-12-12):
  - `php tests/core-test.php` 73, `php tests/sales-test.php` 195 (20'si WooCommerce yolu: kendiliğinden tamamlanan sipariş, yenileme düğmeleri, kimin yenileyebileceği, e-posta konusu ve metni), `php tests/appstore-test.php` 139 kontrol.
  - Konuk müşteri siparişi: ödeme bildirilince (`payment_complete`, bir kart eklentisinin yaptığı çağrı) sipariş "Tamamlandı" oldu, tek lisans oluştu, bildirim yinelenince ikincisi oluşmadı. Anahtar sipariş sayfasında ve "Vernuko lisans anahtarınız" e-postasında; yönetici kopyasında yok.
  - Etkinleştirme 200; ikinci bilgisayar 409 `license.seats`; başka program 409 `license.wrong_product`.
  - Oturum açmadan yenileme reddedildi. E-posta bağlantısıyla girilen Lisanslarım sayfasında iki düğme çıktı (yıllık, aylık); yıllık yenileme bitişi 365 gün, aylık 30 gün ileri aldı. Yenileme iadesi süreyi geri aldı; sipariş iadesi lisansı durdurdu (etkinleştirme 403 `license.ended`).
  - Hesaplı müşteri Hesabım › Lisanslarım'dan yeniledi. İki adetlik sipariş iki lisans ve iki anahtar oluşturdu.
  - Stripe eklentisi sahte deneme anahtarlarıyla ödeme sayfasında yüklendi; **gerçek kart ödemesi yapılmadı**.

**Denenmedi:**
- Gerçek bir barındırma hizmeti (Apache/LiteSpeed, MySQL; yerelde MariaDB ve PHP'nin kendi sunucusu kullanıldı).
- Gerçek Stripe/iyzico/PayTR ödemesi; Stripe hesabının Türk lirasıyla tahsilat yapıp yapamadığı.
- Gerçek e-posta gönderimi (e-postaların içeriği yakalanıp kontrol edildi).
- WooCommerce Subscriptions (otomatik yinelenen ödeme) desteği yok; yenileme elle satın alınır.
- Gerçek App Store satın alması; App Store Server Notifications desteği yok.
