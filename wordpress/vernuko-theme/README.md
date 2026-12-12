# Vernuko satış teması

Vernuko'nun satış sitesi için WordPress blok teması. Vernuko Lisans eklentisiyle birlikte çalışır; lisans anahtarı, Lisanslarım ve indirme o eklentidedir.

Satış iki yoldan biriyle yapılır; tema hangisinin kurulu olduğuna kendisi bakar:

- **WooCommerce ile (1.4.0):** WooCommerce etkinse lisanslar WooCommerce ürünüdür. Fiyat fişindeki düğme mağazanın ödeme sayfasını açar, ödemeyi mağazanın ödeme yöntemi alır (ör. "Payment Plugins for Stripe WooCommerce"). Ayrıntı: [Mağaza modu](#mağaza-modu-woocommerce-140).
- **Eklentinin kendi satın alma sayfasıyla:** WooCommerce yoksa fiyatlar eklentinin "Paketler ve satış" sayfasından okunur ve düğme `/satin-al/` sayfasını açar.

Tasarımın nereden geldiği (pazar araştırması, renkler, yazı tipi, neden böyle) için: [DESIGN.md](DESIGN.md).

## Sayfada ne var

- **Ana sayfa:**
  - Programın gün ekranı canlı çizilir. Ziyaretçi işletme türünü (kuaför, diş kliniği, avukat…) değiştirebilir. İnterneti kapatınca, kapıdan gelen müşterinin yine de kaydedildiğini görür.
  - "Kayıtlarınız nerede durur?" şeridi, saat saat bir iş günü, işletme türleri tablosu, fiyat fişi, sorular.
- **Fiyat fişi:** Fiyatlar mağazanın lisans ürünlerinden (WooCommerce etkinse) ya da eklentideki paketlerden okunur; temaya fiyat yazılmaz. Kurulum, kullanıcı başı ücret ve komisyon gibi kalemler "0,00 TL" olarak açıkça yazılır. Paket seçince fiş ve "Bu paketi satın al" bağlantısı değişir.
- **Gizlilik:**
  - Tema hiçbir dış sunucudan bir şey yüklemez: yazı tipi temanın içinde, emoji betiği ve Gravatar kapalı, analiz ve reklam kodu yok.
  - Sitenin vaadi programın vaadiyle aynıdır: ziyaretçinin bilgisi üçüncü bir şirkete gitmez. Tek istisna ödemedir: mağaza modunda sepet ve ödeme sayfalarında Stripe eklentisi Stripe'ın betiğini yükler (ölçüm aşağıda); kendi satın alma sayfasında müşteri Stripe'ın sayfasına gider.
- **Yazı tipi:** Schibsted Grotesk, temanın içinde. SIL Open Font License 1.1: `assets/fonts/OFL.txt`.

## Logo

Vernuko logosu (iki yaprak + "Vernuko" yazısı) markanın verdiği görselden vektöre çevrildi; her boyutta keskin.

| Dosya | Ne | Nerede |
|---|---|---|
| `assets/img/vernuko-logo.svg` | İşaret + yazı | Üst ve alt bölüm |
| `assets/img/vernuko-yazi.svg` | Yalnızca yazı | Program adlarında: "Vernuko Randevu", "Vernuko Stok", "Vernuko Teknik Servis" |
| `assets/img/vernuko-isaret.svg` | Yalnızca iki yaprak | Kaynak dosya |
| `assets/img/favicon.svg` | Tarayıcı sekmesi simgesi | Koyu temalı sekmede beyaza döner |
| `assets/img/apple-touch-icon.png` | 180 px, lacivert zemin üzerinde beyaz yapraklar | iPhone/iPad ana ekranı |

- **Renk:** logonun kendi laciverti `#041538`. Koyu zeminde beyaz kullanılır; başka renk verilmez.
- **Program adı:** Vernuko yazısının yanına programın adı, sitenin yazı tipiyle ve aynı büyük harf yüksekliğinde yazılır. Bunu `vernuko/urun-logo` bloğu yapar; ana sayfada ve program sayfalarında başlığın üstünde durur. Program listesinde de aynı biçim kullanılır.
- **Site simgesi:** WordPress'te **Görünüm › Özelleştir › Site kimliği** ile bir simge yüklerseniz o kullanılır; yüklemezseniz tema yapraklı simgeyi verir.

## Vernuko programları (1.1.0, metinler 1.3.0)

Tema üç programı tanır: Vernuko Randevu, Vernuko Stok ve Vernuko Teknik Servis. Üçü masaüstünde tek kurulum dosyasıdır (masaüstü 0.16.0); kurulumda seçilen işletme türü programı belirler. Hangi programın "Satışta" görüneceğini eklentideki paketler belirler.

- **Ana sayfa:** "Vernuko programları" bölümü hepsini tek bir defter satırı gibi listeler: ne tuttuğu, kimin için, durumu.
- **Program sayfaları:** `/stok/` ve `/teknik-servis/`. Her birinde şunlar var:
  - programın kendi gün ekranı: hırdavat, kırtasiye, yedek parça; telefon, beyaz eşya, bilgisayar servisi,
  - programdaki özellikler (Stok sayfasında "mali fiş kesmez" notuyla),
  - satış bölümü,
  - diğer programlar.
- **Durum kendiliğinden değişir.** Bir program, eklentide ona ait fiyatı olan bir "Yeni lisans" paketi tanımlandığı an "Satışta" olur. O andan itibaren:
  - program sayfasındaki "geliştiriliyor" notu yerine fiyat fişi ve indirme düğmesi çıkar,
  - ana sayfadaki liste "Satışta" yazar.

  Sayfaları elle değiştirmek gerekmez.
- **Dürüstlük:**
  - Özellik listeleri yalnızca programda olanı yazar (1.3.0'da masaüstü 0.16.0'a göre güncellendi).
  - Ekran görüntüsü yerine kullanılan gün ekranı "temsilî ekran" olarak etiketlidir.
  - Satışta olmayan program için tarih verilmez, e-posta toplanmaz.
- **Bloklar:** düzenleyicide her bloğun ayarında program seçilir.
  - `vernuko/pano`: ekran (randevu, stok veya servis).
  - `vernuko/fis`: program.
  - `vernuko/urun-satis`: program.
  - `vernuko/urunler`: listede gösterilmeyecek program.
- **Kısa kodlar:** `[vernuko_pano ekran="stok"]`, `[vernuko_fis urun="vernuko-stok"]`, `[vernuko_urunler haric="vernuko-desktop"]`.

**Yeni bir programı satışa çıkarmak:**
1. Eklentide **Paketler ve satış** sayfasında programı seçerek "Yeni lisans" ve "Yenileme" paketlerini girin.
2. Kurulum dosyasını `VERNUKO_LICENSE_RELEASES_DIR/<program kimliği>/` klasörüne koyun. Örnek: `vernuko-stok/`. Üç program aynı kurulum dosyasını kullanır; aynı dosya her programın klasörüne konur.
3. Program sayfasındaki "Programda neler var" listesini yeni sürümün özellikleriyle karşılaştırın. Gün ekranının altyazısı `inc/pano.php` dosyasındadır.

Dördüncü bir program için:
- tema tarafında `vernuko_tema_urunler` süzgeci (ad, sayfa, özet, kimler için, fiş satırları),
- eklenti tarafında `vernuko_license_products` süzgeci,
- program sayfası için yeni bir desen.

## Gerekenler

- WordPress 6.6 veya üstü (WordPress 7.2'de denendi), PHP 8.1 veya üstü.
- Vernuko Lisans eklentisi 1.7.0 veya üstü (mağaza modunda konuk müşterinin yenilemesi ve kendiliğinden tamamlanan sipariş bu sürümdedir). Eklenti yoksa tema yine açılır; fiyat fişinin yerinde yöneticiye bir uyarı görünür.
- Mağaza modu için WooCommerce (11.3.2 ile denendi) ve bir ödeme eklentisi ("Payment Plugins for Stripe WooCommerce" 4.0.22 ile denendi).

## Kurulum

Sıra önemlidir: WooCommerce'i temadan önce kurarsanız kurulum düğmesi mağazaya göre çalışır.

1. **WordPress'i Türkçe kurun** (Ayarlar › Genel › Site dili: Türkçe).
2. **Eklentiler › Yeni ekle:** "WooCommerce" ve "Payment Plugins for Stripe WooCommerce" eklentilerini kurup etkinleştirin. WooCommerce'in kurulum sihirbazını atlayabilirsiniz; para birimini ve ürünleri 6. adım kurar.
3. **Eklentiler › Yeni ekle › Eklenti yükle:** `vernuko-license.zip` dosyasını yükleyip etkinleştirin.
4. **Görünüm › Temalar › Yeni ekle › Tema yükle:** `vernuko-theme.zip` dosyasını yükleyip etkinleştirin. (CI her derlemede `vernuko-theme-wordpress` ve `vernuko-license-wordpress-plugin` adlarıyla üretir.)
5. **Görünüm › Vernuko kurulumu › "Sayfaları oluştur ve ayarları yap".** Düğme, var olan hiçbir sayfaya ya da ayara dokunmadan şunları yapar:
   - Menülerin bağlandığı sayfaları oluşturur: İndir, Lisanslarım, Destek, Vernuko Stok, Vernuko Teknik Servis ve dört yasal taslak. (WooCommerce yoksa Satın al sayfasını da.) Ana sayfa için ayrı sayfa gerekmez.
   - Kalıcı bağlantıları "Yazı adı", saat dilimini İstanbul yapar.
   - Lisans eklentisine Lisanslarım, ön bilgilendirme ve KVKK sayfalarının adreslerini yazar.
   - Mağaza modunda: mağazanın "Şartlar ve koşullar" sayfasını Ön bilgilendirme formu, gizlilik sayfasını KVKK aydınlatma metni yapar; WooCommerce'in "sipariş ilişkilendirme" özelliğini kapatır (açıkken her ziyaretçiye ilk sayfada `sbjs_` çerezleri yazılır); İngilizce kalmış mağaza sayfa başlıklarını Türkçe yapar; Stripe eklentisinin kart seçeneğini "Kredi / banka kartı" başlığıyla kaydeder (eklentinin kart ayarları bir kez kaydedilmeden ödeme sayfasında seçeneğin başlığı boş görünür; başlık `vernuko_magaza_kart_basligi` süzgeciyle değişir). Stripe eklentisini düğmeye bastıktan sonra kurduysanız düğme yeniden görünür.
6. Aynı sayfada **satıcı bilgilerini** girin (unvan, adres, şirket sicil ve vergi numarası, e-posta, telefon). Alt bölüm ve Destek sayfası buradan okur.
7. **Vernuko Lisans › "Anahtarları oluştur":** gösterilen üç satırı `wp-config.php` dosyasına yapıştırın ve bir kopyasını saklayın. İndirme düğmesi için aynı dosyaya `VERNUKO_LICENSE_RELEASES_DIR` satırını ekleyin (web kökünün dışında bir klasör; kurulum dosyası oraya yüklenir).
8. **Görünüm › Vernuko kurulumu › "Mağaza ürünleri":** her program için yıllık ve aylık fiyatı yazıp "Ürünleri oluştur"a basın. Ayrıntı aşağıda.
9. **WooCommerce › Ayarlar › Ödemeler:** Stripe eklentisini Stripe hesabınıza bağlayın. Önce deneme modunda kendinize bir satış yapın, sonra canlı moda geçin.
10. **WooCommerce › Ayarlar › Site görünürlüğü › "Yayında".** Yeni mağaza "Çok yakında" modunda açılır; ziyaretçi ödeme sayfasını göremez.

Kurulum sayfasındaki **"Satışa hazır mı?"** listesi bunların her birinin durumunu gösterir (https, sayfalar, satıcı bilgileri, yasal metinler, imza anahtarları, ürünler, ödeme yöntemi, mağazanın yayında olması, ziyaretçi çerezleri, kurulum dosyası) ve bir deneme e-postası gönderme düğmesi vardır.

### Mağaza modu (WooCommerce, 1.4.0)

- **Ürünler:** Kurulum sayfasındaki form, fiyatını yazdığınız her program ve süre için iki ürün oluşturur: lisansın kendisi (ör. "Vernuko Randevu – Yıllık") ve yenilemesi ("… yenileme", mağazada listelenmez). Ürünler sanaldır; eklentinin "Vernuko lisansı" alanları doldurulmuş gelir (program, tür, 1 bilgisayar, 365 ya da 30 gün). Var olan ürünlere dokunulmaz; fiyat sonradan Ürünler listesinden değiştirilir. Önerilen fiyatlar (2.999,00 ve 399,00) yalnızca ilk seferde kutularda hazır gelir.
- **Para birimi:** Mağazada henüz ürün ve sipariş yokken formdan seçilir (Türk lirası, sterlin, avro, dolar); sonrasında WooCommerce'in kendi ayarıdır. Lirada fiyatlar sitenin her yerinde "2.999,00 TL" biçiminde yazılır.
- **Satın al düğmesi:** `/?vk_al=<ürün no>` adresine gider. Sepet o tek lisansla değiştirilir ve ödeme sayfası açılır: düğmeye iki kez basmak ya da geri dönüp başka paket seçmek sepette iki lisans bırakmaz. Aynı siparişte birden çok lisans isteyen müşteri mağaza ve sepet sayfalarını kullanır.
- **Müşteri hesap açmak zorunda değildir.** Anahtar sipariş sayfasında ve "Vernuko lisans anahtarınız" konulu e-postada gelir. Müşteri sonradan `/lisanslarim/` sayfasında e-postasına gelen bağlantıyla anahtarını görür, bilgisayar kaldırır ve **Yenile** düğmesiyle yenilemeyi sepete ekler. Hesap açan müşteri aynı şeyleri Hesabım › Lisanslarım'da da görür.
- **Ödeme sayfası:** ülke Türkiye seçili gelir (`vernuko_magaza_varsayilan_ulke` süzgeciyle değişir), sipariş özetinde Vernuko işareti görünür.
- **Ödenen lisans siparişi kendiliğinden "Tamamlandı" olur** (eklenti 1.7.0); havalede siz "Tamamlandı" yaptığınızda lisans oluşur.
- **Stripe'ın betiği** yalnızca sepet ve ödeme sayfalarında yüklenir; çerez politikası ve KVKK taslakları bunu yazar.

### WooCommerce olmadan

5. adımdaki düğme Satın al sayfasını da oluşturur ve adresini eklentiye yazar. Fiyatlar **Vernuko Lisans › Paketler ve satış** sayfasında tanımlanır (fiyat KDV dahil girilir); ödeme için Stripe, iyzico ya da PayTR anahtarları `wp-config.php` dosyasına yazılır (eklentinin README'si).

### Sayfaları elle oluşturmak

Düğme yerine sayfaları kendiniz de oluşturabilirsiniz: şablon olarak **Sade sayfa** (program sayfalarında **Geniş sayfa**) seçin ve blok ekleyicisinin **Desenler › Vernuko** bölümünden deseni ekleyin.

| Adres | Başlık | Desen |
|---|---|---|
| `/indir/` | İndir | Sayfa: indir |
| `/satin-al/` (yalnızca WooCommerce yoksa) | Satın al | Sayfa: satın al |
| `/lisanslarim/` | Lisanslarım | Sayfa: Lisanslarım |
| `/destek/` | Destek | Sayfa: destek |
| `/stok/` | Vernuko Stok | Program sayfası: Vernuko Stok |
| `/teknik-servis/` | Vernuko Teknik Servis | Program sayfası: Vernuko Teknik Servis |
| `/on-bilgilendirme-formu/` | Ön bilgilendirme formu | Yasal taslak: ön bilgilendirme / mesafeli satış sözleşmesi |
| `/mesafeli-satis-sozlesmesi/` | Mesafeli satış sözleşmesi | Yasal taslak: ön bilgilendirme / mesafeli satış sözleşmesi |
| `/kvkk-aydinlatma-metni/` | KVKK aydınlatma metni | Yasal taslak: KVKK aydınlatma metni (satış sitesi) |
| `/cerez-politikasi/` | Çerez politikası | Yasal taslak: çerez politikası |

Üst menü ve alt bölüm bu adreslere bağlantı verir. Adresleri değiştirirseniz bağlantıları **Görünüm › Düzenleyici** içinden güncelleyin. Çerez ve KVKK taslakları, sayfa oluşturulduğu andaki satış yoluna göre yazılır.

## Yayına almadan önce yapılması gerekenler

- **Satıcı bilgileri:** **Görünüm › Vernuko kurulumu** sayfasındaki formu doldurun: ticari unvan, adres, şirket sicil numarası, vergi numarası, e-posta, telefon. Girilene kadar alt bölümde köşeli parantezli yer tutucular görünür.
- **Yasal metinler taslaktır.** Ön bilgilendirme formu, mesafeli satış sözleşmesi, KVKK aydınlatma metni ve çerez politikası:
  - Bu desenler yalnızca başlık iskeleti ve örnek içerik verir.
  - Yayından önce hukuk danışmanınız yazmalı ya da onaylamalıdır.
  - Lisans dijital içerik olarak anında teslim edilir. Bunun cayma hakkına etkisi ayrıca değerlendirilmelidir.
- **Kurulum dosyası imzalanmalıdır.**
  - İmzasız `Setup.exe` iki sorun çıkarır: Windows SmartScreen "tanınmayan yayıncı" uyarısı gösterir; Windows 11'de Akıllı Uygulama Denetimi açıksa program hiç çalışmaz.
  - Satıştan önce kod imzalama sertifikası alınmalı ve kurulum dosyası imzalanmalıdır. Seçenekler için: [docs/RELEASE.md](../../docs/RELEASE.md).
  - Sitede ya da destekte müşteriye SmartScreen'i, Defender'ı veya Akıllı Uygulama Denetimi'ni kapatması söylenmez.
- **Gün ekranındaki işletmeler ve kişiler hayal ürünüdür.** Ekranın altında bu yazar. Verileri değiştirmek için: `inc/pano.php` (`vernuko_pano_meslekler`).
- **Deneme satışı:** Stripe'ı deneme modunda bağlayıp kendinize bir satış yapın: anahtarın e-postayla geldiğini, Lisanslarım sayfasının açıldığını ve programın anahtarı etkinleştirdiğini görün. Sonra canlı moda geçin.
- **Siteye analiz, reklam veya canlı destek aracı eklerseniz:**
  - Alt bölümdeki "Bu site sizi izlemez" notunu kaldırın.
  - Çerez politikasını güncelleyin.
  - Gerekiyorsa açık rıza akışı ekleyin.

## Dosyalar

| Yol | Ne |
|---|---|
| `theme.json` | Renkler, yazı tipi, boyutlar, boşluklar, düğme ve bağlantı stilleri |
| `templates/`, `parts/` | Ana sayfa, sayfa, sade sayfa, geniş sayfa (program sayfaları), yazı, arşiv, arama, 404, WooCommerce ödeme sayfası; üst, alt ve ödeme sayfası üst bölümü |
| `patterns/` | Ana sayfanın bölümleri, satın alma/indirme/Lisanslarım sayfaları, yasal taslaklar |
| `inc/urunler.php` | Programlar: tanıtım bilgileri, satış durumu, program logosu; `vernuko/urunler`, `vernuko/urun-satis`, `vernuko/urun-logo` blokları |
| `inc/pano.php` | Gün ekranları (Randevu, Stok, Teknik Servis): `vernuko/pano` bloğu ve `[vernuko_pano]` kısa kodu |
| `inc/fis.php` | Fiyat fişi (programa göre): `vernuko/fis` bloğu ve `[vernuko_fis]` kısa kodu |
| `inc/magaza.php` | Mağaza modu: mağazanın lisans ürünleri, satın al düğmesi (`?vk_al=`), mağaza ayarları ve ürün oluşturma, hazırlık listesinin mağaza satırları |
| `inc/kurulum.php` | Görünüm › Vernuko kurulumu: sayfalar ve ayarlar, satıcı bilgileri, mağaza ürünleri, "Satışa hazır mı?" listesi; `[vernuko_iletisim]` kısa kodu |
| `assets/css/site.css` | Temanın tüm stilleri; eklentinin satın alma ve Lisanslarım çıktısına uyum dahil |
| `assets/js/` | Gün ekranı ve fişin küçük betikleri (bağımlılık yok), düzenleyicideki blok önizlemesi |

## Neler denendi (2026-11-14)

- **Ortam:** WordPress 7.1.4 (SQLite) ve Vernuko Lisans 1.3.0. Chromium'da 390, 601–1024, 1200 ve 1440 piksel genişliklerde ekran görüntüsüyle bakıldı.
- **Hiçbir sayfa dış sunucuya istek atmıyor.** Bakılan sayfalar: ana sayfa, satın alma, indirme, Lisanslarım, yasal sayfalar, arama, 404. Konsolda hata yok, yatay kaydırma yok.
- **Gün ekranı:**
  - İşletme türü değişiyor.
  - İnternet anahtarı fareyle ve klavyeyle (boşluk tuşu) çalışıyor.
  - İnternet kapalıyken eklenen randevu doğru saate yerleşiyor.
- **Fiş:**
  - Paket seçince kalemler, toplam ve satın alma bağlantısı değişiyor.
  - Bağlantı, satın alma sayfasında doğru paketin formunu açıyor.
- **İndirme:** Düğme sürüm ve boyutu gösteriyor; dosya indiriliyor (deneme dosyasıyla).
- **Telefon menüsü:** Açılıyor, bağlantıya basınca kapanıp ilgili bölüme gidiyor.

**1.1.0 (2026-11-14):** aynı sitede, eklenti 1.4.0 ile denendi.
- Stok ve Teknik Servis sayfaları masaüstünde ve telefonda açıldı. Dış istek, konsol hatası ve yatay kaydırma yok.
- Stok ve Servis gün ekranlarında internet kapatılınca "Kasadan satış" ve "Kapıdan gelen cihaz" satırları ekleniyor.
- **Satışa çıkış:** Stok paketleri ve kurulum dosyası eklenince Stok sayfası kendiliğinden satış bölümüne geçti. Fiş "Satış başına komisyon" ve "Ürün ve cari sınırı" satırlarıyla göründü. Ana sayfa listesi "Satışta" yazdı.
- Fişten satın alma sayfasına gidildi, sahte iyzico ile ödendi, Stok anahtarı alındı.
- Blok düzenleyicide program sayfası hatasız açıldı; bloklar önizlemeyle görünüyor.

**1.4.0 (2026-12-12):** tek düğmeli kurulum, satıcı bilgileri formu, Destek sayfası ve mağaza modu. Boş bir WordPress 7.2 (Türkçe, MariaDB 10.11, PHP 8.3) üzerinde, eklenti 1.7.0 ile, baştan sona yönetim ekranlarından denendi:
- **Kurulum:** WooCommerce 11.3.2 ve Payment Plugins for Stripe WooCommerce 4.0.22, Eklentiler › Yeni ekle ekranından kuruldu (mağaza sayfaları Türkçe geldi: Mağaza, Sepet, Ödeme, Hesabım). İki zip yükleme ekranlarından kuruldu. Düğme 9 sayfayı oluşturdu, bağlantıları, saat dilimini, eklenti adreslerini, mağazanın şartlar ve gizlilik sayfalarını ayarladı, sipariş ilişkilendirmeyi kapattı. Form 12 ürünü oluşturdu ve para birimini TRY yaptı; ikinci basışta yalnızca eksik olanlar oluştu; "abc" gibi bir fiyat reddedildi.
- **Ziyaretçi:** fiyat fişi üç programda mağaza ürünlerini gösterdi; düğme ödeme sayfasını tek ürünle açtı (iki kez basınca ve paket değiştirince sepette tek satır kaldı); satışta olmayan ürün numarası ana sayfaya döndü. Ödeme sayfasında ülke Türkiye, şartlar ve gizlilik bağlantıları doğru sayfalara gidiyor; 1440 ve 390 pikselde yatay kaydırma ve konsol hatası yok.
- **Satış (konuk müşteri):** sipariş havale yöntemiyle verildi, ödeme bir kart eklentisinin bildirdiği gibi bildirildi (`payment_complete`): sipariş "Tamamlandı" oldu, tek lisans oluştu (bildirim yinelenince ikincisi oluşmadı), anahtar sipariş sayfasında ve "Vernuko lisans anahtarınız" e-postasında göründü; yöneticiye giden kopyada anahtar yok. Anahtar programın uç noktasında etkinleşti; ikinci bilgisayar ve başka program reddedildi.
- **Yenileme ve iade:** Lisanslarım sayfasına e-posta bağlantısıyla girildi, "Yenile: 1 ay" sepete ekledi, ödenince lisans 30 gün uzadı ve "Vernuko lisansınız yenilendi" e-postası gitti. Yenileme iade edilince süre geri alındı; sipariş iade edilince lisans durdu ve etkinleştirme reddedildi. Hesaplı müşteri Hesabım › Lisanslarım'dan yeniledi; iki adetlik sipariş iki lisans oluşturdu.
- **Dış istek ve çerez (ölçüm):** satın alma başlamadan hiçbir sayfa dış sunucuya istek yapmadı ve çerez yazmadı. Sepet ve ödeme sayfalarında Stripe eklentisi `js.stripe.com`, `m.stripe.network`, `m.stripe.com` ve `r.stripe.com` adreslerini çağırdı; `__stripe_mid`, `__stripe_sid`, `m` ve WooCommerce'in sepet çerezleri yazıldı. Sipariş ilişkilendirme açıkken ana sayfada `sbjs_` çerezleri yazılıyordu; kurulum düğmesi kapattıktan sonra yazılmadı.
- **Bulunan ve düzeltilen hata:** kurulum düğmesi kalıcı bağlantıları değiştirdiği istekte kuralları eksik kaydediyordu; WooCommerce'in "sipariş alındı" sayfası 404 veriyordu. Kurallar artık bir sonraki istekte baştan kuruluyor; boş sitede sipariş sayfası açıldı.
- **Bulunan ve düzeltilen hata (Stripe eklentisi 4.0.22):** eklentinin kart ayarları sayfası hiç kaydedilmemişken ödeme sayfasında kart seçeneği başlıksız, boş bir satır olarak görünüyordu (eklentinin ödeme bloğu yalnızca kaydedilmiş ayarı okuyor). Kurulum düğmesi artık kart seçeneğini eklentinin kendi ayar çağrısıyla, "Kredi / banka kartı" başlığıyla kaydediyor; "Satışa hazır mı?" listesi kaydedilmemişse uyarıyor. Boş sitede düğmeden sonra ödeme sayfasında başlık göründü.
- Hata günlüğünde (`WP_DEBUG_LOG`) temadan ve eklentiden gelen satır yok; iki satır WooCommerce'in kendi kurulumundan.

**Bu sürümde denenmedi:** gerçek bir Stripe hesabıyla ödeme (Stripe eklentisi anahtarsız ve sahte deneme anahtarlarıyla yüklendi; kart ödemesi yapılmadı), Stripe hesabının Türk lirasıyla tahsilat yapıp yapamadığı, gerçek barındırma (Apache/LiteSpeed ve `.htaccess`), gerçek e-posta gönderimi.

**1.3.3 (2026-12-10):** KVKK aydınlatma metni taslağı, iPhone/iPad uygulamasının 0.18.0 sürümüne göre düzeltildi: uygulama bize veri göndermez, abonelik cihazda Apple tarafından doğrulanır; cihaz kimliği yalnızca Windows lisansında işlenir; aktarılan taraflardan Apple çıkarıldı. Siteniz yayındaysa KVKK sayfasındaki metni de aynı şekilde güncelleyin (sayfa, taslaktan bir kez kopyalanır; tema güncellenince kendiliğinden değişmez).

**1.3.2 (2026-12-03):** KVKK aydınlatma metni taslağına iPhone/iPad uygulaması eklendi: lisansta cihazın özetlenmiş kimliği ve App Store aboneliğinde Apple'ın işlem bilgileri; aktarılan taraflara Apple. App Store, gizlilik politikasının uygulamanın gönderdiği veriyi anlatmasını ister. Siteye daha önce eklenmiş KVKK sayfası kendiliğinden değişmez; metni sayfada da güncelleyin.

**1.3.1 (2026-11-17):** WooCommerce 11.3 ödeme sayfası temanın logosuyla açılıyor (`templates/page-checkout.html`, `parts/checkout-header.html`). Önceden WooCommerce'in kendi üst bölümü düz "Vernuko" yazısı gösteriyordu. Mağaza, ürün, sepet ve ödeme sayfaları 1440 ve 390 pikselde denendi; konsol hatası ve yatay kaydırma yok.
- Sürüm numarası her desen eklenişinde artırılmalı: WordPress temanın desen listesini sürüme göre önbellekte tutar; sürüm aynı kalırsa yeni desen görünmez.

**Denenmedi:**
- Gerçek bir barındırma hizmeti (MariaDB yerelde denendi; MySQL denenmedi).
- Firefox ve Safari.
- Ekran okuyucuyla tam bir gezinti.
- Site düzenleyicide (Görünüm › Düzenleyici) desenlerin düzenlenip kaydedilmesi.
