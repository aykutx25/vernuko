# Vernuko Lisans — WordPress eklentisi

Vernuko masaüstü ve iPhone/iPad uygulamasının lisans sunucusu, WordPress sitenizin içinde. Ayrı sunucu (VPS) gerekmez. Dört satış yolu var; birini ya da birkaçını birlikte kullanabilirsiniz:

| Yol | Ne zaman | Bölüm |
|---|---|---|
| **Kendi satış sayfası** (WooCommerce gerekmez) | Tek düğmeyle satın alma; ödeme iyzico ve/veya PayTR ile | [Kendi satış sayfası](#kendi-satış-sayfası-woocommerce-gerekmez) |
| **WooCommerce** | Sepet, kupon, hazır fatura eklentileri istiyorsanız | Aşağıdaki ilk bölümler |
| **Dış sistem** | Satış WordPress dışında bir yerde (kendi uygulamanız, başka bir mağaza) | [Dış satış sistemi](#dış-satış-sistemi) |
| **App Store** | iPhone/iPad uygulaması; Apple satışı uygulamanın içinde ister | [App Store satışları](#app-store-iphoneipad-satışları-150) |

**Ne yapar:**
- WooCommerce'te satılan ürün → ödeme tamamlanınca lisans anahtarı (`VRNK-…`). Anahtar müşteriye siparişin e-postasında, sipariş sayfasında ve **Hesabım › Lisanslarım**'da gösterilir.
- Masaüstü uygulama anahtarla etkinleşir. Haftada bir kendiliğinden yenilenir. İnternet yoksa 14 gün daha çalışır, sonra salt-okunur olur; **veriler asla silinmez**.
- Cihaz sınırı vardır. Bilgisayar değiştirmek için programda "Bu bilgisayardan kaldır" yapılır; bozulan bilgisayar müşteri tarafından Hesabım'dan, ya da yönetici tarafından kaldırılır.
- Yenileme: Hesabım › Lisanslarım › **Yenile** (ayrı bir "Yenileme" ürünü). Süre, mevcut dönem sonunun üstüne eklenir.
- İade/iptal edilen sipariş: yeni lisans hemen biter; yenileme siparişinde eklenen süre geri alınır.
- Sunucu tarafında deneme kaydı tutulur; program yeniden kurulsa da 30 günlük deneme baştan başlamaz.
- Güncelleme dosyaları yalnızca aboneliği süren kurulumlara verilir (isteğe bağlı).
- iPhone/iPad uygulaması lisansı App Store aboneliğiyle alır: satın alma Apple'a sorulup doğrulanır, uygulama masaüstüyle aynı lisans belgesini alır ([App Store satışları](#app-store-iphoneipad-satışları-150)).
- Müşterilerin randevu/müşteri verisi bu siteye **gelmez**. Gelenler yalnızca lisans anahtarı, özetlenmiş cihaz kimliği ve etkinleştirme kimliğidir.

Ödeme yöntemi WooCommerce'in kendisinindir: iyzico, PayTR ve havale/EFT eklentilerinin hepsiyle çalışır. Havalede siparişi "Tamamlandı" yaptığınızda lisans oluşur.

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
- **Kurulum ve güncelleme dosyaları:** `VERNUKO_LICENSE_RELEASES_DIR` içinde Randevu'nunkiler klasörün kendisinde durur (eskisi gibi). Diğer programlarınkiler alt klasördedir: `vernuko-stok/`, `vernuko-teknik-servis/`.
  - Güncelleme beslemesi, etkinleştirmenin programına göre doğru klasörü verir.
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
5. WooCommerce › Ürünler › Yeni:
   - **Satış ürünü:** sanal ürün. Genel sekmesinde "Vernuko lisansı" işaretli, Tür "Yeni lisans"; paket adı, bilgisayar sayısı ve süre girilir.
   - **Yenileme ürünü:** aynı ayarlar, Tür "Yenileme". Müşteri bu ürünü yalnızca Hesabım › Lisanslarım'daki **Yenile** düğmesiyle sepete ekleyebilir.
6. (Yalnızca site bir ters vekil ya da CDN arkasındaysa, ör. Cloudflare) Ziyaretçinin gerçek adresinin geldiği başlığı yazın: `define('VERNUKO_LICENSE_CLIENT_IP_HEADER', 'HTTP_CF_CONNECTING_IP');`. Yoksa bütün istekler vekilin adresinden gelmiş sayılır; masaüstü kurulumları tek bir sınırı paylaşır ve biri bu sınırı doldurabilir. Vekil bu başlığı her istekte kendisi yazmıyorsa tanımlamayın, yoksa ziyaretçi kendi adresini seçebilir.
7. (İsteğe bağlı) Güncellemeleri siteden vermek için `wp-config.php` dosyasına web kökünün **dışındaki** bir klasörü yazın: `define('VERNUKO_LICENSE_RELEASES_DIR', '/home/kullanici/vernuko-releases');`. Velopack çıktısını bu klasöre koyun ve GitHub değişkenine `VERNUKO_UPDATE_URL=https://siteniz.com/wp-json/vernuko/v1/updates/feed` yazın.

### WooCommerce mağazasını açmadan önce
Eklenti ve tema bunları yapmaz; hepsi WooCommerce'in kendi ayarıdır. Menü adları WooCommerce 11.3'ün Türkçe çevirisindeki gibidir.
1. **Dil ve para birimi:** Ayarlar › Genel › Site dili "Türkçe". WooCommerce › Ayarlar › Genel: ülke Türkiye, para birimi Türk lirası, binlik ayırıcı `.`, ondalık ayırıcı `,`.
2. **Ödeme yöntemi:** iyzico ya da PayTR'nin kendi WooCommerce eklentisini kurup mağaza bilgilerinizi girin. Havale/EFT de açılabilir; o zaman lisans, siparişi "Tamamlandı" yaptığınızda oluşur. Hiç yöntem yoksa ödeme sayfası "Kullanılabilir ödeme yöntemi yok" yazar.
3. **Sözleşme onayı:** WooCommerce › Ayarlar › Gelişmiş › Sayfa kurulumu › "Şartlar ve koşullar" için mesafeli satış sözleşmesi sayfasını seçin. Gizlilik sayfası olarak KVKK aydınlatma metnini seçin (Ayarlar › Gizlilik). Ödeme sayfasını düzenleyicide açın; şartlar bloğunda "Onay kutusu gerektirir" seçeneğini açın. Müşteri kutuyu işaretlemeden sipariş veremez.
4. **Ürün sayfası:** WooCommerce › Ayarlar › Ürünler › "Ürün değerlendirmelerini etkinleştir" kapatılabilir; lisans ürününde değerlendirme formu gereksiz. Ürünlere görsel ve "Programlar" gibi bir kategori verin; yoksa yer tutucu görsel ve "Uncategorized" görünür.
5. **Adet:** Bir satırda 3 adet alınırsa 3 ayrı lisans oluşur (yenilemede süre 3 kez uzar). Bunu istemiyorsanız ürünün Envanter sekmesinde "Tek tek satış" işaretleyin.
6. **Yayına alma:** Yeni kurulan mağaza "Çok yakında" modunda açılır; ziyaretçi mağaza yerine "Great things are on the horizon" sayfasını görür. Her şey hazır olunca WooCommerce › Ayarlar › Site görünürlüğü › **Yayında**.

## Kendi satış sayfası (WooCommerce gerekmez)
1. `wp-config.php` dosyasına kullandığınız sağlayıcının bilgilerini ekleyin. Bilgiler sağlayıcının mağaza panelinde yazar; yalnızca bu dosyada durur.
   ```php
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
2. **PayTR:** Mağaza paneli › Destek & Kurulum › Ayarlar › Bildirim URL'ye eklentinin gösterdiği adresi yazın: `https://siteniz.com/wp-json/vernuko/v1/pay/paytr`. Siteniz SSL'liyse https seçin.
3. Vernuko Lisans › **Paketler ve satış**: paketleri girin. Her pakette kısa ad, program, fiyat (KDV dahil TL), tür (yeni ya da yenileme), bilgisayar sayısı ve gün olur. Aynı sayfadan şu sayfaların adreslerini de verin:
   - mesafeli satış sözleşmesi ve ön bilgilendirme formu,
   - KVKK aydınlatma metni,
   - Lisanslarım sayfası,
   - satın alma sayfası (Lisanslarım'daki "Yenile" düğmesi, lisansın programına ait Yenileme paketini burada açar; eski "yenileme sayfası" ayarı yalnızca Randevu için ve bu yoksa kullanılır).
4. Sayfalar (temanızın içine istediğiniz yere):
   - Satın alma, tek paket: `[vernuko_satin_al plan="yillik"]`
   - Satın alma, tüm paketler tek sayfada: `[vernuko_satin_al]`. Adres `?paket=yillik` ile gelirse o paket açılır, gelmezse paket listesi görünür. Bu sayfanın adresini Paketler ve satış'ta "Satın alma sayfası" alanına yazın; Vernuko temasındaki fiyat fişi buraya gönderir.
   - Deneme indirme: `[vernuko_indir]` (başka program: `[vernuko_indir urun="vernuko-stok"]`, adres `/wp-json/vernuko/v1/indir?urun=vernuko-stok`). `wp-config.php`'de `VERNUKO_LICENSE_RELEASES_DIR` (Velopack çıktı klasörü) tanımlıysa en yeni `…-Setup.exe` dosyası `/wp-json/vernuko/v1/indir` adresinden herkese açık indirilir; düğmenin altında sürüm ve boyut yazar. Güncelleme beslemesi lisanslı kurulumlara kapalı kalır.
   - Yenileme: `[vernuko_satin_al plan="yenileme"]`. Lisanslarım'daki "Yenile" düğmesi bu sayfayı anahtarı doldurulmuş olarak açar.
   - Lisanslarım: `[vernuko_lisanslarim]`. Müşteri e-postasını yazar, 30 dakika geçerli bir giriş bağlantısı alır (parola yok). Bu sayfada anahtarını, bilgisayarlarını ve bitiş tarihini görür; bozulan bilgisayarı kaldırabilir.

**Akış:** Müşteri formu doldurur ve sözleşme ile KVKK kutularını işaretler. Ardından iyzico'nun ödeme sayfasına gider ya da PayTR ödeme çerçevesi sayfanızda açılır.
- **Lisansın oluşması:** yalnızca sağlayıcının **imzalı onayı** gelince ve ödenen tutar paketin fiyatına eşit ya da fazlaysa. Taksit farkı nedeniyle fazla olabilir; eksik ödeme kabul edilmez. iyzico'da sonuç iyzico'dan sorulup imzası doğrulanır; PayTR'de bildirimin imzası doğrulanır.
- Anahtar e-postayla gelir. Siparişi veren tarayıcıda ayrıca ekranda görünür.
- Aynı onay iki kez gelirse tek lisans oluşur ve tek e-posta gider.
- **iyzico'da müşteri siteye geri dönmezse** (sekmeyi kapattı, bağlantı koptu): sipariş durum sayfası ve Siparişler'deki **"iyzico'ya sor"** düğmesi sonucu iyzico'dan yeniden sorar. iyzico'nun dolandırıcılık incelemesindeki ödeme "bekliyor"da kalır, başarısız sayılmaz; inceleme bitince aynı yolla tamamlanır.
- Sipariş, verildiği andaki paketi (bilgisayar sayısı, gün, paket adı) kendisiyle saklar: ödeme sırasında paketi değiştirmek ya da silmek o siparişi etkilemez.
- Satın alma, Lisanslarım ve sipariş sonucu sayfaları önbelleğe alınmaz (`DONOTCACHEPAGE` + `no-store`): önbellek eklentisi bir müşterinin anahtarlarını başkasına göstermesin.
- Görünüm: formlar temanın yazı tipini ve düğme stilini (`wp-element-button`) kullanır; ince ayar için `.vernuko-checkout`, `.vernuko-licenses`, `.vernuko-card` sınıfları.

**Siparişler sayfası:**
- **İade:** parayı sağlayıcının panelinden iade ettikten sonra "İade edildi"ye basın. Lisans durur; müşterinin bilgisayarındaki veriler silinmez.
- **Muhasebe dosyası:** "Muhasebe için CSV indir" seçilen ayın satışlarını indirir: fatura bilgileri, tutar, ödeme numarası. Ay ve tarihler sitenin saat dilimindedir (Ayarlar › Genel). `=`, `+`, `-`, `@` ile başlayan müşteri metinleri Excel'de formül olarak çalışmasın diye başına `'` konur.
- **Fiyat:** `4.990,00`, `4990` veya `49,90` yazılabilir. Tek nokta ve 1–2 hane (`49.90`) ondalık sayılır. Okunamayan fiyat tahmin edilmez; eski fiyat korunur ve uyarı çıkar.
- **Fatura:** bu eklenti fatura kesmez. e-Arşiv için CSV'yi mali müşavirinize ya da fatura programınıza verin.

**Test ortamında doğrulanması gerekenler** (gerçek hesapla denenmedi):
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
   - Üçü aynı gruptaysa bir Apple hesabı aynı anda tek Vernuko aboneliği taşır. Grup içinde program değiştirilirse yeni programın ayrı lisansı açılır; eskisi kendi dönem sonunda biter. İki programı birlikte kullanacak işletmeler için ürünleri ayrı gruplara koyun; eklenti iki düzende de çalışır.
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
- **Sandbox** (varsayılan açık): App Review ve TestFlight sandbox'ta satın alır.
  - Sandbox'ta yıllık abonelik yaklaşık 1 saatte biter (en çok 12 kez yenilenir). Lisans da o tarihte biter, artı her lisanstaki 7 günlük tolerans.
  - Yönetim listesinde müşteri adı "App Store deneme alımı (Sandbox)" olur.
  - `false` yapılırsa sandbox satın almaları reddedilir; App Review de satın almayı deneyemez.
- Yalnızca testler için:
  - `VERNUKO_APPSTORE_API_BASE`: iki Apple sunucusunun yerine geçer. Üretim istekleri `{base}/inApps/v1/…`, sandbox istekleri `{base}/sandbox/inApps/v1/…` adresine gider.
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
| 409 | `license.seats` | İki cihaz dolu |
| 409 | `appstore.upgraded` | Abonelik başka bir Vernuko aboneliğiyle değiştirilmiş |
| 429 | `request.rate_limited` | İstek sınırı |
| 502 | `appstore.verify` | Apple'ın yanıtı doğrulanamadı (imza, zincir, içerik) |
| 502 | `appstore.unavailable` | Apple'a ulaşılamadı ya da Apple 429/5xx döndü |
| 503 | `appstore.auth` | Apple JWT'yi reddetti (401): Issuer ID, Key ID, `.p8` ya da Bundle ID yanlış |
| 503 | `appstore.not_configured`, `server.not_configured` | App Store ya da lisans sunucusu kurulmamış |

### Kurallar
- **Bir abonelik, bir lisans:** Apple'ın `originalTransactionId`'si ve program başına tek lisans; satış kaydının anahtarı `appstore:<originalTransactionId>:<program>`.
  - 2 cihaz (iPhone ve iPad), paket "App Store". Yönetim listesinde kaynak "App Store" görünür.
  - Müşteri adı "App Store müşterisi". Not alanında `originalTransactionId` yazar; yönetimdeki arama onu da bulur.
- **Süre:** lisans Apple'ın `expiresDate` anında biter. Belge, öteki lisanslar gibi 7 gün tolerans taşır.
- **Yenileme:** aynı aboneliğin yeni işlemi lisansı Apple'ın yeni tarihine uzatır. Süre hiç kısalmaz; eski işlem yeniden gelse de.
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
- **App Store Server Notifications** yok: uygulama kapalıyken olan iade ve yenilemeleri Apple siteye bildirmez.
  - Yenileme, uygulama en son işlemini yeniden gönderince işlenir.
  - İade, ancak o işlem bir sonraki kez gönderilince görülür. O zamana kadar lisans en çok dönem sonu + 7 gün çalışır.
- Gerçek Apple hesabıyla denenmedi; sahte Apple sunucusu ve sahte sertifika zinciriyle denendi.

Apple sunucuları: `api.storekit.apple.com` ve `api.storekit-sandbox.apple.com`. Apple bunları 2026-05-05'ten beri öneriyor; eski `api.storekit[-sandbox].itunes.apple.com` adresleri de çalışıyor.

## Yönetim
Vernuko Lisans sayfasından:
- elle lisans oluşturma (mağaza dışı satış),
- arama, anahtarı yeniden gösterme (denetim kaydına yazılır),
- +365 gün, iptal (ödenmiş dönem sonuna kadar çalışır),
- bilgisayar kaldırma.

## Güvenlik
- Özel imzalama anahtarı yalnızca `wp-config.php` dosyasındadır. "Anahtarları oluştur" onu yalnızca o yanıtta gösterir; veritabanına (geçici kayıt dahil) yazılmaz. Masaüstü uygulamada yalnızca açık anahtar bulunur; sahte lisans üretilemez.
- **Hesabım › Lisanslarım** yalnızca o hesapla alınmış lisansları gösterir. WooCommerce'te hesap e-postası doğrulama olmadan değiştirilebildiği için e-postayla eşleştirme yapılmaz; misafir olarak ya da kendi satış sayfasından alınan lisanslara Lisanslarım sayfasındaki e-posta bağlantısıyla erişilir.
- Aynı anda gelen iki etkinleştirme aynı boş yeri kapamaz: lisans satırı kilitlenerek sırayla işlenir.
- Güncelleme (zip yükleme, otomatik güncelleme) sonrası tablolar ilk istekte kendiliğinden güncellenir; eklentiyi kapatıp açmak gerekmez.
- Lisans anahtarı veritabanında saklanmaz, yalnızca SHA-256 özeti tutulur. Anahtar, lisans kimliği ve sırdan yeniden türetilir.
- Uç noktalar IP başına dakikada 30 istekle sınırlıdır. Yönetim işlemleri WordPress yetkisi (`manage_woocommerce`) ve nonce ister.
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

**Denenmedi:**
- MySQL/MariaDB üzerinde çalışan gerçek bir barındırma hizmeti.
- Gerçek iyzico/PayTR ödemesi.
- Gerçek e-posta gönderimi (e-postaların içeriği yakalanıp kontrol edildi).
- WooCommerce Subscriptions (otomatik yinelenen ödeme) desteği yok; yenileme elle satın alınır.
- Gerçek App Store satın alması; App Store Server Notifications desteği yok.
