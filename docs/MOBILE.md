# Vernuko iPhone ve iPad

Tek uygulama iPhone'da ve iPad'de çalışır. Windows'taki gibi üç programdır; hangisinin açılacağını kurulumda seçilen işletme türü belirler: Vernuko Randevu, Vernuko Stok, Vernuko Teknik Servis.

> **Durum (0.17.1):** iOS simülatöründe (iPhone ve iPad) çalışıyor. App Store içi satın alma yazıldı; sahte bir mağaza ve Apple'ın yerine geçen bir test sunucusuyla denendi. Gerçek bir cihazda, gerçek bir satın almayla ve App Store'da henüz yok. Ayrıntı: "App Store'a çıkmadan önce".

## Veriler nerede?

- **Kayıtlar yalnızca cihazda.** Veritabanı uygulamanın kendi klasöründe durur. İnternet gerekmez; Vernuko'nun sunucusuna hiçbir kayıt gitmez.
- **iCloud cihaz yedeğine şifresiz veri girmez.** Veritabanı ve şifreli müşteri dosyaları iPhone/iPad'in iCloud yedeğinin dışında tutulur (`ExcludeFromDeviceBackup`).
- **Vernuko'nun kendi yedekleri şifrelidir** (AES-256-GCM, kurtarma anahtarı). Dosyalar uygulamasında görünürler: *iPhone'umda › Vernuko › Yedekler*. Bu klasör cihazın iCloud yedeğine de girer; şifreli oldukları için Apple içini okuyamaz.
- **iCloud Drive veya Google Drive'a kopya:** Ayarlar › Yedekleme › **Yedeği paylaş**. iOS paylaşım sayfası açılır; "Dosyalar'a kaydet" ile iCloud Drive, Google Drive (uygulaması yüklüyse) ya da başka bir yer seçilir. Her yedeğin satırında da "Paylaş" vardır.
- **Geri yükleme:**
  - Yeni cihazda kurulum sihirbazının ilk adımında **Yedekten geri yükle** seçilir.
  - Var olan kurulumda Ayarlar › Yedekleme'den yapılır.
  - Dosya, iOS belge seçicisiyle iCloud Drive'dan, Google Drive'dan ya da cihazdan seçilir. Kurtarma anahtarı gerekir.
- **Uygulama hakkında (0.17.1).** Ayarlar › Uygulama hakkında, kaynak kodunun AGPL-3.0 ile yayımlandığını, App Store'dan inen uygulamanın Apple'ın standart kullanım koşullarına bağlı olduğunu söyler ve uygulamanın içindeki açık kaynak bileşenlerin telif ve lisans bildirimlerini gösterir (`THIRD-PARTY-NOTICES.md` uygulamaya gömülüdür). Ayrıntı: [LICENSING.md](LICENSING.md).
- **Boşta kilit (0.17.1).** İşletme ayarındaki "otomatik kilit" süresi telefonda da geçerlidir: süre boyunca dokunulmazsa ya da uygulama arka plandan o süreden sonra dönerse kilit ekranı gelir.
- **Dışa aktarılan dosyalar ve seçilen dosyalar.** Dışa aktarılan dosyalar (CSV, fotoğraf) Dosyalar'da *Vernuko › Dışa aktarılanlar* altında durur ve cihazın iCloud yedeğine girmez. Belge seçiciyle seçilen dosyanın geçici kopyası iş biter bitmez silinir.
- **Anahtarlar Keychain'de.** Yedek anahtarını koruyan anahtar ve SMS/WhatsApp sağlayıcı anahtarları iOS Keychain'de tutulur ("yalnızca bu cihaz, ilk kilit açıldıktan sonra"). Windows'ta aynı işi DPAPI yapar.
- **KVKK:** Yedeğin iCloud Drive'a ya da Google Drive'a kopyalanması, şifreli de olsa verinin yurt dışındaki bir sunucuya gitmesi demektir. Bu karar işletmenindir ve aydınlatma metninde yer almalıdır; hukuki değerlendirme için avukata danışın. Uygulama bunu kendiliğinden yapmaz; kullanıcı paylaş düğmesine basar.

## Ekranlar

Windows'taki ekran mantığı (view model'ler) aynen kullanılır; yalnızca görünüm telefona ve tablete göre yeniden çizildi.

- **iPhone:**
  - Üstte logo ve program adı, altta dört sekme ve **Diğer**.
  - Diğer'de: hesap, kilit, oturumu kapatma, öteki ekranlar ve durum (yedek, lisans, sürüm).
  - Listeden bir kayda dokununca ayrıntı listenin yerine açılır; "Geri" ile dönülür.
- **iPad:**
  - Solda tam menü.
  - Yatayda liste ile ayrıntı yan yana durur.
  - Dikeyde iPhone gibi önce liste, sonra ayrıntı.

| Program | Ekranlar |
|---|---|
| Hepsi | Kurulum sihirbazı, giriş, ekran kilidi, Müşteriler (kart, hesap, onam ve fotoğraflar, gizli notlar, KVKK dışa aktarma/anonimleştirme), Ödemeler/Kasa ve ödeme alma, Ayarlar |
| Randevu | Ana sayfa, Randevular (gün/hafta/ay, randevu formu, durum değişiklikleri, taşıma, ödeme), Hizmetler, Personel, Paket ve Seanslar (paket satışı), Bekleme listesi, Raporlar, Stok, Hediye kartları |
| Stok | Satış (sepet, indirim, müşteri, ödeme, iade, gün sonu), Ürünler ve Stok, Alış ve Tedarikçiler, Sayım ve Sipariş |
| Teknik Servis | Servis fişleri (kabul formu, durum, arıza tespiti, fiyat onayı, parça ve işçilik, kapora, teslim, geçmiş), Satış, Parça ve Stok, Alış, İşçilik, Teknisyenler |

**Ayarlar:**
- **Bölümler:** işletme bilgileri, çalışma saatleri, prim kuralları, mesajlaşma, onam formları, kullanıcılar ve roller, hesabım, yedekleme, veriler ve KVKK, denetim kaydı, lisans durumu, hakkında.
- **Telefonda gizli:** yedek klasörü seçimi, bulut eşitleme klasörü, kapanışta yedek, çoklu bilgisayar. Lisans anahtarı Lisans bölümündeki "Lisans anahtarım var" kartından girilir.

## Telefonda olmayanlar (bu sürüm)

- **Yazdırma yok.** Servis belgeleri Windows'tan yazdırılır. AirPrint sonra eklenebilir.
- **Kamerayla barkod okuma yok.** Bluetooth barkod okuyucu klavye gibi çalışır ve kullanılabilir.
- **Fotoğraf yalnızca dosya olarak eklenir.** Belge seçiciyle eklenir; kamera ve Fotoğraflar arşivinden doğrudan ekleme yok.
- **Otomatik hatırlatma yalnızca uygulama açıkken gönderilir.** iOS uygulamaları arka planda sürekli çalıştırmaz. Hatırlatmalar ve günlük yedek uygulama açıkken 5 dakikada bir denetlenir.
- **Cihazlar arası eşitleme yok.** Her cihazın verisi kendinedir. Bir cihazdan ötekine geçmek için yedek alınır ve geri yüklenir. iPad'in dükkândaki Windows ana bilgisayarına Wi-Fi ile bağlanması sonraki adımdır.
- **App Store Server Notifications yok.** Onun yerine lisans sunucusu (eklenti 1.5.1), lisans yenilenirken Apple'a aboneliğin son durumunu sorar (lisans başına en çok günde bir kez): iade lisansı durdurur, uygulama kapalıyken olan yenileme süreyi uzatır. İade edilen lisansın cihazdaki son belgesi, yenileme süresi ve çevrimdışı pay dolana kadar (en çok yaklaşık 21 gün) çalışabilir.

## Satın alma (App Store)

Apple, iPhone/iPad'de lisansın uygulama içinden satılmasını şart koşar (kural 3.1.1). Vernuko'da bu yıllık, kendiliğinden yenilenen bir abonelik olarak yapılır; lisansın kendisi Windows'takiyle aynıdır.

1. **Satın alma:** Ayarlar › Lisans › **Abone ol** düğmesine basılır. Fiyat ve para birimi Apple'dan gelir. Kartın altında yenileme koşulları, kullanım koşulları (Apple'ın standart EULA'sı) ve gizlilik politikası bağlantıları durur; App Store bunları ister.
2. **Doğrulama:** Uygulama lisans sunucusuna yalnızca işlem numarasını, özetlenmiş cihaz kimliğini ve programı gönderir (`POST /wp-json/vernuko/v1/appstore`).
3. **Lisans:** Sunucu işlemi Apple'ın App Store Server API'sine sorar, imzayı Apple'ın köküne kadar doğrular ve imzalı Vernuko lisansını verir.
   - Lisans Apple'daki dönem sonunda biter; her lisanstaki 7 günlük çevrimdışı payı da vardır.
   - Bir abonelik iki cihazda kullanılabilir: bir iPhone ve bir iPad.
4. **Satın almanın kapanması:** Uygulama satın almayı App Store'da ancak lisans gelince kapatır. Ağ yoksa ya da sunucuya ulaşılamazsa Apple satın almayı bir sonraki açılışta yeniden verir; ödenmiş bir satın alma kaybolmaz.
5. **Yenileme:** Apple yıllık yenilemeyi uygulama açılırken teslim eder. Yenileme, kimin oturum açtığına bakılmadan (hiç kimse girmemiş olsa da) hemen işlenir ve aynı lisans uzar: para zaten ödenmiştir (0.17.1; önceden işletme sahibinin girmesi beklenirdi). Sunucuya ulaşılamazsa uygulama açıkken 30 dakikada bir yeniden denenir.
   - Sunucunun kesin olarak reddettiği işlem (süresi dolmuş, iade edilmiş, başka programa ya da başka uygulamaya ait, lisansı sona ermiş) App Store'da kapatılır; her açılışta yeniden sorulmaz.
   - Kullanıcının kendi başlattığı satın alma ve geri yükleme için lisansı yönetme yetkisi yine gerekir.
6. **Satın alımları geri yükle:** Yeni cihazda ya da yeniden kurulumda kullanılır. Bu programın dönemleri en yeniden eskiye denenir. "Satın alma bulunamadı" ile "App Store'dan alınamadı" (ağ, Apple Hesabı oturumu) ayrı mesajlardır. Düğme, satın alma kapalı olsa da (ör. ürünler App Store'dan gelmediğinde) görünür.
7. **Lisans anahtarı:** Windows için ya da sitemizden alınmış bir lisansın anahtarı da girilebilir. Apple, aynı lisans uygulama içinde de satıldığı sürece buna izin verir (kural 3.1.3(b)). Uygulamada dış satın alma bağlantısı yoktur.

**Deneme: 7 gün, App Store'un ücretsiz deneme teklifiyle.** Apple, abonelikli uygulamalarda ücretsiz denemenin uygulamanın kendi sayacıyla değil, aboneliğin "introductory offer"ıyla verilmesini istiyor (kural 3.1.1, 3.1.2). Bu yüzden:
- iPhone/iPad uygulamasının kendi deneme süresi yoktur (Windows'ta 30 gün kalır).
- Kurulumdan sonra uygulama salt-okunur açılır. Her ekranın üstünde "abonelik gerekir" uyarısı ve Lisans ekranına götüren düğme durur.
- Lisans ekranında yıllık ücret en belirgin yazıdır. Altında App Store'dan gelen "İlk 7 gün ücretsiz" satırı ve "Ücretsiz denemeyi başlat" düğmesi yer alır.
- Apple ödeme sayfasında koşulları kendisi gösterir; deneme bitmeden iptal edilmezse yıllık ücret alınır.
- Deneme süresince lisans sunucusu Apple'daki deneme bitişine kadar geçerli bir lisans verir. Ücret alınınca yenileme aynı lisansı bir yıl uzatır.
- Deneme yalnızca ilk kez abone olanlar içindir; bunu Apple denetler.
- Demolar (yalnızca başlatma parametresiyle açılır, kullanıcı ulaşamaz) ve öz-denetim sınırsız çalışır.
- Uygulama, lisans sunucusuna deneme kaydı göndermez. Sunucuya yalnızca satın alma ve lisans etkinleştirme için gidilir.

**Ürünler** (App Store Connect'te tek bir abonelik grubunda, yıllık):

| Program | Ürün kimliği |
|---|---|
| Vernuko Randevu | `vernuko.randevu.yillik` |
| Vernuko Stok | `vernuko.stok.yillik` |
| Vernuko Teknik Servis | `vernuko.servis.yillik` |

**Yayın derlemesinin ayarları:** Windows'taki gibi depo değişkenlerinden gelir. Hiçbiri gizli değildir.
- `-p:VernukoLicenseServerUrl=https://…/wp-json/vernuko/`
- `-p:VernukoLicenseKeys=kid:…`
- `-p:VernukoPrivacyPolicyUrl=https://…`

Sunucu adresi olmayan derlemede satın alma kapalıdır ve ekranda nedeni yazar. Demolar lisans sunucusuna hiç bağlanmaz.

Sunucu tarafı (App Store Connect'teki In-App Purchase anahtarı, `wp-config.php` sabitleri): [eklenti README'si](../wordpress/vernuko-license/README.md).

## Proje yapısı

| Proje | Ne |
|---|---|
| `src/Vernuko.Mobile` | Ekranlar (Avalonia 12, .NET 10), tema, telefon servisleri: uygulama içi diyaloglar, belge seçici, paylaşım. `MobileHost` uygulamayı kurar, `MobileSelfCheck` cihazda öz-denetim yapar. Windows ve Linux'ta da derlenir. |
| `src/Vernuko.Mobile.iOS` | iOS uygulaması: `AppDelegate`, Keychain, Dosyalar klasörleri, paylaşım sayfası, `Info.plist`, gizlilik bildirimi (`PrivacyInfo.xcprivacy`: lisans için cihaz özeti ve satın alma bilgisi, izleme yok), uygulama simgesi. Yalnızca Mac'te Xcode ile derlenir; `Vernuko.sln`'de yok. |
| `tests/Vernuko.Mobile.Tests` | Ekran testleri (Avalonia headless, gerçek çizim). Üç demonun her sayfası iPhone (393×852) ve iPad (1180×820, 820×1180) boyutunda açılır. Bağlama hatası, eksik ekran ya da ekrandan taşan öğe testi düşürür. Her durumun ekran görüntüsü alınır. |

## Derleme ve deneme

**Linux / Windows (ekran testleri):**

```bash
dotnet test tests/Vernuko.Mobile.Tests -c Release
```

Ekran görüntüleri `tests/Vernuko.Mobile.Tests/bin/Release/net10.0/mobile-screens/` klasörüne yazılır. CI'da `vernuko-mobile-screens` eseri olarak indirilir.

**Mac (Xcode 26 ve .NET 10):**

```bash
dotnet workload install ios
```

```bash
dotnet build src/Vernuko.Mobile.iOS -c Release -r iossimulator-arm64 -p:CodesignKey=-
```

```bash
tools/ios-sim-check.sh src/Vernuko.Mobile.iOS/bin/Release/net10.0-ios26.0/iossimulator-arm64/Vernuko.app ios-screens
```

Betik iPhone ve iPad simülatöründe şunları yapar:
1. Öz-denetimi çalıştırır.
2. Üç demonun sayfalarının ekran görüntüsünü alır.

**Başlatma parametreleri** (Xcode şeması ya da `xcrun simctl launch … com.vernuko.app <parametreler>`):
- `--demo`, `--demo-stok`, `--demo-servis`: ayrı veritabanında demo açar.
- `--auto-login --page=sales`: yalnızca demoda; demo hesabıyla girip sayfayı açar.
- `--self-check`: öz-denetimi çalıştırır.

**Öz-denetim** gerçek iOS üzerinde şunları sınar:
- AES-GCM
- Keychain
- SQLite ve EF Core (veritabanı ve şema)
- kurulum sihirbazı
- kayıt yazma
- Dosyalar klasörüne şifreli yedek
- yedeği boş bir kuruluma kurtarma anahtarıyla geri yükleme ve girişi

Rapor `Documents/vernuko-self-check.json` dosyasına yazılır. CI'da `vernuko-ios-simulator` eseridir.

**iOS SDK:** Uygulama `net10.0-ios26.0` bağlamalarıyla derlenir. Avalonia.iOS da bunu hedefler, GitHub'ın macOS makinelerinde de Xcode 26 var. Varsayılan en yeni bağlamalar (27.x) Xcode 27 ister.

## Ne denendi (2026-12-02)

- **App Store satın alması:**
  - Uygulama tarafı sahte bir mağazayla denendi (9 test; abonelik yokken salt-okunur açılış ve ücretsiz denemenin gösterimi dahil): satın alma, sunucu hatasında satın almanın açık kalması, onay bekleyen, vazgeçilen, geri yükleme (bütün dönemler, App Store hatası), sahibi beklemeden işlenen yenileme, sunucunun kesin reddi, mağazası olmayan cihaz.
  - Uçtan uca test: uygulamanın lisans istemcisi, eklentinin PHP sunucusu ve Apple gibi imzalayan sahte bir Apple sunucusuyla çalıştırıldı. Satın alma, aynı işlemin yeniden gönderilmesi, yıllık yenileme, başka programın satın alması, başka uygulamanın satın alması ve bilinmeyen işlem beklendiği gibi sonuçlandı.
  - Eklentinin PHP testleri: 139 kontrol (1.5.1).
- **Linux, ekran testleri:** 85 test geçti (0.17.1). Sayfaların hepsi, randevu oluşturma ve taşıma, satış ve iade, alış, sayım, servis fişi işlemleri, müşteri kartı, ödeme ve paket satışı pencereleri, ayarların her bölümü ve yedek alıp paylaşma iPhone ve iPad boyutunda çalıştırıldı. Ekran görüntülerine tek tek bakıldı.
- **iOS simülatörü** (GitHub macOS, Xcode 26.6, iOS 26.5; iPhone 17 ve iPad Air 11 inç):
  - Öz-denetim iki cihazda da 8/8 adım geçti.
  - Üç demonun giriş ekranı ve sayfaları gerçek iOS çiziminde açıldı: randevular, müşteriler, satış, ürünler, servis fişleri, ayarlar.
- **Cihaz derlemesi (ios-arm64, AOT, imzasız):** CI'da geçiyor.
- **Bulunup düzeltilenler:**
  - iOS 26.0 bağlamalarıyla NuGet, SkiaSharp'ın platformdan bağımsız sürümünü seçiyor. Bu sürüm `libSkiaSharp`'ı çıplak adıyla arıyordu ve uygulama açılışta duruyordu. `Main.cs` adı uygulama paketindeki framework'e yönlendiriyor.
  - Aynı saniyede alınan iki yedekten yenisinin silinmesi düzeltildi.

**Denenmedi:**
- Gerçek bir satın alma ya da sandbox satın alması (App Store Connect'te ürün ve anahtar gerekir).
- Gerçek bir iPhone ya da iPad (imza ve Apple hesabı gerekir).
- TestFlight.
- iCloud Drive / Google Drive'a gerçek paylaşım: simülatörde paylaşım sayfası açılır ama hesap yok. Testte paylaşılan dosya denetlenir.
- Bluetooth barkod okuyucu.
- VoiceOver.

## TestFlight'a yükleme (adım adım)

İmzalı derleme GitHub'da yapılır ve TestFlight'a yüklenir: **Actions › "iPhone/iPad TestFlight" › Run workflow** (`.github/workflows/ios-testflight.yml`). Bunun için aşağıdaki ayarları bir kez yapmanız gerekir. Sertifika, anahtar ve parolalar yalnızca GitHub Secrets'a girer; sohbete, koda ya da bir dosyaya yazılmaz.

**1. Uygulama kimliği** — developer.apple.com › Certificates, Identifiers & Profiles › Identifiers › **+** › App IDs › App.
- Açıklama: `Vernuko`.
- Explicit Bundle ID: `com.vernuko.app` (ya da sahibi olduğunuz alan adından türetilmiş bir kimlik).
- Ek bir yetenek açmanız gerekmez; In-App Purchase varsayılan olarak açıktır.

**2. App Store Connect'te uygulama** — appstoreconnect.apple.com › Apps › **+** › New App.
- Platform: iOS.
- Ad: App Store'da görünecek ad; benzersiz olmalı.
- Birincil dil: Türkçe.
- Bundle ID: 1. adımdaki.
- SKU: `vernuko-ios`.

**3. Dağıtım sertifikası** (Mac'te):
1. Xcode › Settings › Accounts'ta Apple hesabınızı ekleyin.
2. Aynı yerde **Manage Certificates** › **+** › **Apple Distribution** seçin.
3. Anahtar Zinciri Erişimi'nde "Apple Distribution: …" sertifikasını bulun.
4. Sağ tık › Dışa Aktar ile `.p12` olarak kaydedin. Bir parola belirleyin.

**4. Provisioning profili** — developer.apple.com › Profiles › **+**.
1. Distribution › **App Store Connect** seçin.
2. 1. adımdaki uygulama kimliğini seçin.
3. 3. adımdaki sertifikayı seçin.
4. Ad olarak `Vernuko App Store` yazın.
5. `.mobileprovision` dosyasını indirin.

**5. Yükleme anahtarı** — App Store Connect › Users and Access › Integrations › App Store Connect API › Team Keys › **+**.
- Rol: App Manager.
- `AuthKey_….p8` dosyasını indirin. **Yalnızca bir kez indirilebilir.**
- Key ID'yi ve sayfanın üstündeki Issuer ID'yi not edin.

**6. GitHub ayarları** — depo › Settings › Secrets and variables › Actions.

| Tür | Ad | Değer |
|---|---|---|
| Secret | `IOS_DIST_CERT_P12` | `.p12` dosyasının base64 hâli: `base64 -i sertifika.p12 \| pbcopy` |
| Secret | `IOS_DIST_CERT_PASSWORD` | `.p12` parolası |
| Secret | `IOS_PROVISION_PROFILE` | `.mobileprovision` dosyasının base64 hâli: `base64 -i profil.mobileprovision \| pbcopy` |
| Secret | `APPSTORE_API_KEY_ID` | 5. adımdaki Key ID |
| Secret | `APPSTORE_API_ISSUER_ID` | 5. adımdaki Issuer ID |
| Secret | `APPSTORE_API_PRIVATE_KEY` | `.p8` dosyasının metni (BEGIN/END satırlarıyla) |
| Variable | `IOS_BUNDLE_ID` | 1. adımdaki kimlik |
| Variable | `VERNUKO_PRIVACY_POLICY_URL` | sitedeki KVKK/gizlilik sayfasının adresi (https) |
| Variable | `VERNUKO_LICENSE_SERVER_URL`, `VERNUKO_LICENSE_KEYS` | Windows için zaten girilenler; yoksa satın alma kapalı derlenir |

**7. Çalıştırın:** Actions › "iPhone/iPad TestFlight" › Run workflow.
1. Derleme birkaç dakika sürer.
2. Derleme App Store Connect › TestFlight'ta işlendikten sonra şifreleme (ihracat) sorusunu yanıtlayın.
3. Kendinizi dahili test kullanıcısı olarak ekleyin.
4. iPhone/iPad'e TestFlight uygulamasını kurup Vernuko'yu yükleyin.

Her çalıştırmada derleme numarası kendiliğinden artar.

**Satın almayı TestFlight'ta denemek için:**
- App Store Connect'te abonelik ürünleri oluşturulmuş olmalı ("Satın alma (App Store)").
- In-App Purchase anahtarı lisans sunucusunun `wp-config.php` dosyasına girilmiş olmalı.

TestFlight'taki satın almalar ücretsizdir (sandbox). Lisans kısa sürer (Apple'ın sandbox dönemi + 24 saat; eklenti 1.5.1) ve yönetim listesinde "Sandbox" olarak görünür; bu beklenen davranış.

## App Store'a çıkmadan önce

1. **Apple Developer hesabı** (yıllık ücretli) ve App Store Connect'te uygulama kaydı.
2. **Paket kimliği:** Hesapta kaydedilen kimlik GitHub'da `IOS_BUNDLE_ID` değişkenine yazılır. TestFlight derlemesi onu kullanır; Keychain erişim grubu da kendiliğinden ona uyar.
3. **İmza ve yükleme:** "TestFlight'a yükleme" bölümündeki adımlar.
4. **Satın alma:** Uygulama ve lisans sunucusu hazır ("Satın alma (App Store)"). App Store Connect'te yapılacaklar:
   - **Abonelikler:** Uygulamanın sayfası › Monetization › Subscriptions. Bir abonelik grubu oluşturun ("Vernuko"), içine üç ürün ekleyin: kimlikler yukarıda, süre 1 yıl, fiyat sizin seçiminiz. Her birine Türkçe görünen ad ve açıklama yazın.
   - **Ücretsiz deneme:** Her aboneliğin sayfasında Subscription Prices › Introductory Offers › **+**: tüm ülkeler, tür **Free**, süre **1 Week**.
   - **Satış hazırlığı:** Paid Apps sözleşmesini onaylayın; banka ve vergi bilgilerini girin.
   - **Sunucu anahtarı:** In-App Purchase anahtarını oluşturun; sitenin `wp-config.php` dosyasına girer.
   - **Yayın derlemesi:** Lisans sunucusu ve gizlilik politikası adresi GitHub değişkenlerinde olmalı.
5. **Gizlilik etiketi (App Privacy):** "Data Used to Track You" yok. Toplanan veri olarak şunları işaretleyin:
   - **Identifiers › Device ID:** App Functionality, kişiyle ilişkilendirilmiş (sitede alınan lisans alıcının e-postasıyla tutulur), izleme yok.
   - **Purchases › Purchase History:** App Functionality, ilişkilendirilmemiş, izleme yok.

   İşletmenin müşteri kayıtları cihazdan çıkmadığı için etikete girmez. Uygulamadaki gizlilik bildirimi (`PrivacyInfo.xcprivacy`) aynı şekilde yazıldı.
6. **İnceleme notu (App Review Information › Notes):**

   > Vernuko works offline; all business data stays on the device. Complete the short setup (any business name, an admin user and password of your choice). Without a subscription the app is read-only; start the free trial in Settings (Ayarlar) › Lisans › "Ücretsiz denemeyi başlat" with a sandbox account. Purchases are verified with the App Store Server API by our license server, which then issues the license; no account or sign-in is needed.

7. **Açıklamada kullanım koşulları:** App Store açıklamasının sonuna Apple'ın standart kullanım koşulları bağlantısını (EULA) ve gizlilik politikası adresini ekleyin; abonelik uygulamalarında istenir.
8. **App Store Connect'te diğer bilgiler:**
   - şifreleme (ihracat) sorusu: veriyi korumak için standart şifreleme kullanılıyor
   - ekran görüntüleri (iPhone 6,9" ve iPad 13") ve mağaza metinleri: "Mağaza sayfası"
   - destek ve gizlilik politikası adresleri, KVKK metni
   - yaş sınırı anketi (4+)
   - ilk sürümde abonelikler sürümle birlikte gönderilir: sürüm sayfasında **In-App Purchases and Subscriptions** bölümünden üç abonelik seçilir. İlk abonelikler tek başına incelemeye gönderilemez.
9. **Gerçek cihazda deneme:** TestFlight ile, en az bir iPhone ve bir iPad üzerinde. Yedek paylaşma ve geri yükleme iCloud Drive ve Google Drive ile denenmeli.

## Mağaza sayfası

**Ekran görüntüleri:** Actions › **"App Store screenshots (iPhone/iPad)"** › Run workflow (`.github/workflows/ios-appstore-screens.yml`, gizli bilgi gerekmez).
- Üç demo, simülatörde App Store'un istediği boyutlarda açılır: iPhone 6,9" (1320×2868) ve iPad 13" (2064×2752), dikey.
- Görünüm açık temadır; durum çubuğunda saat 9:41, pil ve sinyal tamdır.
- Altı ekran çekilir: randevular, müşteriler, ürünler ve stok, servis fişleri, ana sayfa, ayarlar. Sıra mağazadaki sıradır.
- Boyutların hepsi betikte denetlenir. Görüntüler `vernuko-appstore-screens` eserinden indirilir (30 gün saklanır).
- App Store Connect'te sürüm sayfasında iPhone 6,9" ve iPad 13" bölümlerine sürükleyin.
- Aboneliklerin "Review Information" bölümündeki ekran görüntüsünü TestFlight derlemesinden alın: Ayarlar › Lisans ekranı. Demoda satın alma kapalı olduğu için bu ekran demodan çekilmez.

**Metinler** (birincil dil Türkçe; uzunluklar App Store sınırlarına göre denetlendi):

| Alan | Değer |
|---|---|
| Ad (en çok 30) | `Vernuko`; alınmışsa `Vernuko İşletme` |
| Alt başlık (en çok 30) | `İnternetsiz işletme programı` |
| Kategori | İş (Business); ikinci: Verimlilik (Productivity) |
| Fiyat | Ücretsiz (satış aboneliklerle) |
| Satış ülkeleri | Türkiye. Arayüz yalnızca Türkçe ve KVKK'ya göre yazıldı; AB ülkelerinde satış ayrıca "trader" (tacir) beyanı ister. |
| Yaş sınırı | 4+ |
| Hesap gerekir mi (Sign-in required) | Hayır. İncelemeci kurulumu kendisi yapar; inceleme notunda yazıyor. |
| Gizlilik politikası adresi | Sitedeki KVKK sayfası (`/kvkk-aydinlatma-metni/`; GitHub'daki `VERNUKO_PRIVACY_POLICY_URL` ile aynı). Metin, temanın 1.3.2 taslağındaki gibi iPhone/iPad lisansını ve App Store aboneliğini anlatmalı; Apple bunu ister. |
| Destek adresi | Sitedeki iletişim sayfası |

**Tanıtım metni** (en çok 170; sürüm göndermeden değiştirilebilir):

```text
Randevu, stok ve teknik servis tek uygulamada. Kayıtlarınız yalnızca iPhone ve iPad'inizde durur; internet gerekmez, Vernuko'nun sunucusuna kayıt gitmez.
```

**Anahtar kelimeler** (en çok 100; ad ve alt başlıktaki kelimeler tekrar yazılmaz):

```text
randevu,ajanda,stok,satış,teknik servis,servis fişi,kuaför,güzellik merkezi,klinik,kasa,kvkk
```

**Açıklama** (en çok 4000). Son paragraftaki gizlilik adresini kendi adresinizle değiştirin:

```text
Vernuko, küçük işletmeler için internetsiz çalışan bir işletme programıdır. Kurulumda işletme türünüzü seçersiniz; uygulama Vernuko Randevu, Vernuko Stok ya da Vernuko Teknik Servis olarak açılır.

Kayıtlarınız sizde
• Müşteri, randevu, satış ve servis kayıtları yalnızca iPhone ve iPad'inizde tutulur. Vernuko'nun sunucusuna hiçbir kayıt gitmez.
• Çalışmak için internet gerekmez.
• Yedekler AES-256 ile şifrelenir ve kurtarma anahtarınızla açılır. Dilerseniz yedeği iCloud Drive'a ya da Google Drive'a kopyalarsınız.
• KVKK için müşteri verisini dışa aktarma ve anonimleştirme.

Vernuko Randevu: güzellik merkezi, kuaför, klinik ve benzeri işletmeler
• Gün, hafta ve ay görünümünde randevular; taşıma, durum ve ödeme
• Hizmetler, personel, paket ve seanslar, bekleme listesi, hediye kartları
• Raporlar ve kasa

Vernuko Stok: mağaza, hırdavat, yedek parça
• Satış: sepet, indirim, nakit, kart ve havale, iade, gün sonu
• Ürünler ve stok, kritik stok uyarısı, alış ve tedarikçiler, sayım ve sipariş

Vernuko Teknik Servis: telefon, bilgisayar ve cihaz servisleri
• Servis fişi: cihaz kabulü, arıza tespiti, fiyat onayı, parça ve işçilik, kapora, teslim
• Parça ve stok, satış, teknisyenler

Her programda
• Müşteri kartı ve hesabı, onam formları, şifreli fotoğraf ve belgeler
• Kullanıcılar ve roller, ekran kilidi, denetim kaydı
• iPad'de yan menü; yatay ekranda liste ve ayrıntı yan yana

Abonelik
Kayıt eklemek ve değiştirmek için kullandığınız programın yıllık aboneliği gerekir. Abonelik olmadan kayıtlarınızı görüntüleyebilir, yedek alabilir ve dışa aktarabilirsiniz. Ücret, satın alma onaylandığında Apple hesabınızdan alınır. Abonelik, dönem bitmeden en az 24 saat önce iptal edilmezse kendiliğinden yenilenir; yenileme ücreti dönemin son 24 saati içinde alınır. Aboneliğinizi Ayarlar › [adınız] › Abonelikler'den yönetebilir ve iptal edebilirsiniz. Ücretsiz deneme yalnızca ilk kez abone olanlar içindir; deneme bitmeden iptal edilmezse yıllık ücret alınır.

Kullanım koşulları (EULA): https://www.apple.com/legal/internet-services/itunes/dev/stdeula/
Gizlilik politikası: https://SITENIZ/kvkk-aydinlatma-metni/

Vernuko yasal fiş ya da fatura düzenlemez; yazar kasa (ÖKC) ya da e-Arşiv fatura yerine geçmez.
```
