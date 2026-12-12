# Vernuko iPhone ve iPad

Tek uygulama iPhone'da ve iPad'de çalışır. Windows'taki gibi üç programdır; hangisinin açılacağını kurulumda seçilen işletme türü belirler: Vernuko Randevu, Vernuko Stok, Vernuko Teknik Servis.

> **Durum (0.18.0):** iOS simülatöründe (iPhone ve iPad) çalışıyor. Lisans, App Store aboneliğinin kendisidir ve cihazın üzerinde Apple'ın StoreKit'iyle denetlenir; uygulama siteye ya da bir lisans sunucusuna bağlanmaz. Satın alma akışı sahte bir mağazayla denendi. Gerçek bir cihazda, gerçek bir satın almayla ve App Store'da henüz yok. Ayrıntı: "Ne denendi" ve "App Store'a çıkmadan önce".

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
- **Windows lisansı iPhone/iPad'i açmaz.** Sitede alınan lisans anahtarı Windows içindir; iPhone/iPad aboneliği App Store'dan alınır ("Satın alma (App Store)"). İki tarafın lisansı birbirinden bağımsızdır.

## Satın alma (App Store)

Apple, iPhone/iPad'de lisansın uygulama içinden satılmasını şart koşar (kural 3.1.1). Vernuko'da bu yıllık, kendiliğinden yenilenen bir aboneliktir.

**Lisans, App Store aboneliğinin kendisidir (0.18.0).** Uygulamanın sitesi ya da lisans sunucusu yoktur:
- Aboneliği Apple satar, yeniler, iade eder. Kimin abone olduğunu cihazın üzerinde Apple'ın StoreKit'i söyler; Apple'ın imzasını StoreKit kendisi doğrular.
- Uygulama Vernuko'ya hiçbir şey göndermez: ne satın alma bilgisi ne cihaz kimliği. Site kapalı olsa da satın alma, yenileme ve geri yükleme çalışır.
- Abonelik Apple Hesabına bağlıdır: aynı Apple Hesabıyla oturum açılan bütün iPhone ve iPad'lerde geçerlidir. Cihaz sayısını Apple yönetir; Vernuko saymaz.
- Abonelerin listesi ve gelir App Store Connect'te görünür; sitedeki lisans listesinde iPhone/iPad aboneleri yer almaz.

**Nasıl işler:**
1. **Satın alma:** Ayarlar › Lisans › **Abone ol** (ya da **Ücretsiz denemeyi başlat**). Fiyat ve para birimi Apple'dan gelir. Kartın altında yenileme koşulları, kullanım koşulları (Apple'ın standart EULA'sı) ve gizlilik politikası bağlantıları durur; App Store bunları ister.
2. **Etkinleşme:** Apple'ın ödeme sayfası kapanınca uygulama StoreKit'e sorar ve abonelik hemen etkin olur. Apple satın almayı birkaç saniye geç bildirirse ekranda "kendiliğinden etkinleşir" yazar ve gerçekten kendiliğinden etkinleşir.
3. **Onay bekleyen satın alma** (çocuk hesabı, "Satın Almadan Önce Sor"): onay gelince App Store uygulamaya bildirir; kimsenin bir şey yapması gerekmez.
4. **Yenileme ve iade:** Uygulama StoreKit'e açılışta, her girişte, açıkken birkaç dakikada bir ve Apple bir değişiklik bildirdiğinde sorar. Kimin oturum açtığına bakılmaz, hiç kimse girmemiş olsa da sorulur: tezgâhta duran ve yalnızca personelin kullandığı bir iPad, sahibi giriş yapmadı diye salt-okunur kalmaz. İade edilen abonelik salt-okunura döner; kayıtlar silinmez.
5. **İnternet yokken:** StoreKit cihazdaki kendi kaydından yanıt verir. Dönem bitmiş ama yenileme cihaza henüz ulaşmamışsa kayıt ekleme **3 gün** daha açık kalır; sonra internete bağlanmak gerekir. Apple ödemeyi alamadığında tanıdığı ek süre ("billing grace period", App Store Connect'te açılırsa) aynen uygulanır.
6. **Satın alımları geri yükle:** Yeni cihazda ya da yeniden kurulumda kullanılır; Apple Hesabının satın almaları App Store'dan yeniden istenir. "Abonelik bulunamadı", "App Store'dan alınamadı" (ağ, Apple Hesabı oturumu) ve "abonelik süresi doldu" ayrı mesajlardır. Satın alma Ekran Süresi'nde kapalı olsa da düğme çalışır.
7. **Yetki:** Satın alma ve geri yükleme düğmelerini yalnızca lisansı yönetme yetkisi olan kullanıcı (işletme sahibi) kullanır.
8. **Saat oynanırsa:** Cihazın saati geri alınarak bitmiş bir dönem geri getirilemez (Windows'taki korumanın aynısı). Saat yanlışlıkla ileri alınıp düzeltilmişse, Apple'ın imzaladığı güncel bir yanıt gelince koruma kendiliğinden sıfırlanır.

**Lisans anahtarı yok.** App Store derlemesinde "Lisans anahtarım var" bölümü görünmez; anahtarı denetleyecek bir sunucu bu derlemeye verilmez. Windows lisansları ve site satışı değişmedi; onlar iPhone/iPad uygulamasını açmaz.

**Deneme: 7 gün, App Store'un ücretsiz deneme teklifiyle.** Apple, abonelikli uygulamalarda ücretsiz denemenin uygulamanın kendi sayacıyla değil, aboneliğin "introductory offer"ıyla verilmesini istiyor (kural 3.1.1, 3.1.2). Bu yüzden:
- iPhone/iPad uygulamasının kendi deneme süresi yoktur (Windows'ta 30 gün kalır).
- Kurulumdan sonra uygulama salt-okunur açılır. Her ekranın üstünde "abonelik gerekir" uyarısı ve Lisans ekranına götüren düğme durur.
- Lisans ekranında yıllık ücret en belirgin yazıdır. Altında App Store'dan gelen "İlk 7 gün ücretsiz" satırı ve "Ücretsiz denemeyi başlat" düğmesi yer alır. Teklif yalnızca bu Apple Hesabı hâlâ yararlanabiliyorsa gösterilir; bunu Apple denetler.
- Apple ödeme sayfasında koşulları kendisi gösterir; deneme bitmeden iptal edilmezse yıllık ücret alınır.
- Deneme sürerken Lisans durumu "Ücretsiz deneme: N gün kaldı" yazar. Deneme iptal edildiyse bunu da söyler.
- Demolar (yalnızca başlatma parametresiyle açılır, kullanıcı ulaşamaz) ve öz-denetim sınırsız çalışır.

**Ürünler** (App Store Connect'te, yıllık):

| Program | Ürün kimliği | Abonelik grubu |
|---|---|---|
| Vernuko Randevu | `vernuko.randevu.yillik` | Vernuko Randevu |
| Vernuko Stok | `vernuko.stok.yillik` | Vernuko Stok |
| Vernuko Teknik Servis | `vernuko.servis.yillik` | Vernuko Teknik Servis |

Her program **kendi abonelik grubunda** olmalı. Apple bir grupta aynı anda tek aboneliğe izin verir: üçü tek gruba konursa, Stok'a abone olan müşterinin Randevu aboneliği o anda sona erer. Ayrı gruplarda bir Apple Hesabı iki programa birden abone olabilir (ör. iPhone'da Randevu, iPad'de Stok). Uygulama iki düzenle de çalışır; tek grupta abonelik başka programa geçtiğinde eski program "abonelik görünmüyor" der.

**Yayın derlemesinin ayarı:** `-p:VernukoPrivacyPolicyUrl=https://…` (depo değişkeni `VERNUKO_PRIVACY_POLICY_URL`; gizli değil). Lisans sunucusu ayarı yoktur.

**Teknik not:** StoreKit 2'nin yalnızca Swift arayüzü vardır ve .NET onu doğrudan çağıramaz. `src/Vernuko.Mobile.iOS/StoreKit/VernukoStore.swift` küçük bir statik kitaplık olarak derlenir (`tools/ios-storekit-shim.sh`) ve uygulamaya bağlanır; `StoreKitPurchases.cs` onun C işlevlerini çağırır. Lisans kararı `Vernuko.Licensing/StoreSubscription.cs` içindedir ve Linux'ta test edilir.

## Proje yapısı

| Proje | Ne |
|---|---|
| `src/Vernuko.Mobile` | Ekranlar (Avalonia 12, .NET 10), tema, telefon servisleri: uygulama içi diyaloglar, belge seçici, paylaşım. `MobileHost` uygulamayı kurar, `MobileSelfCheck` cihazda öz-denetim yapar. Windows ve Linux'ta da derlenir. |
| `src/Vernuko.Mobile.iOS` | iOS uygulaması: `AppDelegate`, Keychain, Dosyalar klasörleri, paylaşım sayfası, `Info.plist`, gizlilik bildirimi (`PrivacyInfo.xcprivacy`: veri toplanmıyor, izleme yok), StoreKit köprüsü (`StoreKit/VernukoStore.swift`, `StoreKitPurchases.cs`), uygulama simgesi. Yalnızca Mac'te Xcode ile derlenir; `Vernuko.sln`'de yok. |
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

Derleme, StoreKit köprüsünü (`StoreKit/VernukoStore.swift`) kendiliğinden derleyip uygulamaya bağlar; ayrıca bir şey kurmak gerekmez (Xcode'un Swift derleyicisi kullanılır).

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
- App Store bağlantısı (StoreKit köprüsü yanıt veriyor mu: satın alma izni, abonelik sorgusu ve ürün isteği hata vermeden dönmeli; yanıtın içeriğine bakılmaz)
- SQLite ve EF Core (veritabanı ve şema)
- kurulum sihirbazı
- kayıt yazma
- Dosyalar klasörüne şifreli yedek
- yedeği boş bir kuruluma kurtarma anahtarıyla geri yükleme ve girişi

Rapor `Documents/vernuko-self-check.json` dosyasına yazılır. CI'da `vernuko-ios-simulator` eseridir.

**iOS SDK:** Uygulama `net10.0-ios26.0` bağlamalarıyla derlenir. Avalonia.iOS da bunu hedefler, GitHub'ın macOS makinelerinde de Xcode 26 var. Varsayılan en yeni bağlamalar (27.x) Xcode 27 ister.

## Ne denendi (2026-12-10)

- **App Store aboneliği (0.18.0):**
  - Lisans kararı (çekirdek, 14 test): etkin abonelik, ücretsiz deneme ve iptal edilmiş deneme, iade, Apple'ın listelemediği abonelik, dönem sonundan sonraki 3 günlük süre, Apple'ın ödeme ek süresi, saatin geri ve ileri alınması, başka programın aboneliği, kaydın saklanıp okunması, lisans anahtarıyla birlikte kullanım.
  - Ekran ve akış, sahte bir mağazayla (11 test): satın alma ve anında etkinleşme, abonelik yokken salt-okunur açılış ve ücretsiz denemeyle açılması, iade gelince yeniden salt-okunur, Apple'ın geç bildirdiği satın alma, onay bekleyen / vazgeçilen / başarısız satın alma, geri yükleme (bulunamadı, App Store hatası, süresi dolmuş, başka programın aboneliği, satın alma kapalıyken), kimse giriş yapmadan gelen yenileme ve iade, girişte kendiliğinden tanınan abonelik, yetkisiz kullanıcı, mağazası olmayan cihaz.
  - **Sahte mağaza StoreKit'in yerini tutar; StoreKit'in gerçek yanıtları denenmedi.** Swift köprüsü Mac CI'da simülatör ve cihaz için derlenip uygulamaya bağlandı ve simülatörde yanıt verdi (aşağıda); gerçek bir Apple Hesabıyla ve gerçek bir satın almayla ilk kez TestFlight'ta çalışacak.
- **Linux, ekran testleri:** 88 test geçti (0.18.0). Sayfaların hepsi, randevu oluşturma ve taşıma, satış ve iade, alış, sayım, servis fişi işlemleri, müşteri kartı, ödeme ve paket satışı pencereleri, ayarların her bölümü ve yedek alıp paylaşma iPhone ve iPad boyutunda çalıştırıldı. Ekran görüntülerine tek tek bakıldı.
- **iOS simülatörü** (GitHub macOS, Xcode 26.6, iOS 26.5; iPhone 17 ve iPad Air 11 inç):
  - Öz-denetim iki cihazda da 9/9 adım geçti (0.18.0). Yeni "App Store bağlantısı (StoreKit)" adımı da geçti: abonelik sorgusu ve ürün isteği hata vermeden döndü (iPhone'da 7,5 sn, iPad'de 7,0 sn). Simülatörde Apple Hesabı ve tanımlı ürün olmadığı için bu adım yalnızca köprünün çalıştığını gösterir, satın almayı değil.
  - Üç demonun giriş ekranı ve sayfaları gerçek iOS çiziminde açıldı: randevular, müşteriler, satış, ürünler, servis fişleri, ayarlar.
- **Cihaz derlemesi (ios-arm64, AOT, imzasız):** CI'da geçiyor.
- **Bulunup düzeltilenler:**
  - iOS 26.0 bağlamalarıyla NuGet, SkiaSharp'ın platformdan bağımsız sürümünü seçiyor. Bu sürüm `libSkiaSharp`'ı çıplak adıyla arıyordu ve uygulama açılışta duruyordu. `Main.cs` adı uygulama paketindeki framework'e yönlendiriyor.
  - Aynı saniyede alınan iki yedekten yenisinin silinmesi düzeltildi.
  - .NET 10.0.16 çalışma zamanı paketiyle simülatör derlemesi imza adımında duruyordu: paketteki `libmono-component-hot_reload.dylib` dosyasının kendi imzası yüzünden `codesign` "timestamps differ by 182 seconds" hatasını veriyordu (10.0.15'te yoktu). Derleme artık paketlenen `.dylib` dosyalarının eski imzasını uygulama imzalanmadan önce kaldırıyor (`_VernukoRemoveLibrarySignatures`); uygulama sonra bütün olarak imzalanır.

**Denenmedi:**
- Gerçek bir satın alma ya da sandbox satın alması (App Store Connect'te abonelik ürünleri gerekir). StoreKit'in gerçek bir Apple Hesabıyla verdiği yanıtlar, yenileme ve iadenin cihaza ulaşması, internet yokken davranış bu yüzden denenmedi.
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

**7. Çalıştırın:** Actions › "iPhone/iPad TestFlight" › Run workflow.
1. Derleme birkaç dakika sürer.
2. Derleme App Store Connect › TestFlight'ta işlendikten sonra şifreleme (ihracat) sorusunu yanıtlayın.
3. Kendinizi dahili test kullanıcısı olarak ekleyin.
4. iPhone/iPad'e TestFlight uygulamasını kurup Vernuko'yu yükleyin.

Her çalıştırmada derleme numarası kendiliğinden artar.

**Satın almayı TestFlight'ta denemek için** App Store Connect'te abonelik ürünlerinin oluşturulmuş olması yeter ("App Store'a çıkmadan önce", 4. adım). Site ya da sunucu ayarı gerekmez.

TestFlight'taki satın almalar ücretsizdir (sandbox) ve dönemler kısadır: Apple yıllık aboneliği sandbox'ta yaklaşık bir saatte yeniler ve birkaç yenilemeden sonra kendiliğinden bitirir. Bu beklenen davranıştır; yenilemenin ve bitişin uygulamaya yansıdığını görmek için iyi bir fırsattır.

## App Store'a çıkmadan önce

1. **Apple Developer hesabı** (yıllık ücretli) ve App Store Connect'te uygulama kaydı.
2. **Paket kimliği:** Hesapta kaydedilen kimlik GitHub'da `IOS_BUNDLE_ID` değişkenine yazılır. TestFlight derlemesi onu kullanır; Keychain erişim grubu da kendiliğinden ona uyar.
3. **İmza ve yükleme:** "TestFlight'a yükleme" bölümündeki adımlar.
4. **Satın alma:** Uygulama hazır ("Satın alma (App Store)"); site ya da sunucu kurulumu gerekmez. App Store Connect'te yapılacaklar:
   - **Abonelikler:** Uygulamanın sayfası › Monetization › Subscriptions. **Her program için ayrı bir abonelik grubu** oluşturun (üç grup) ve her gruba kendi ürününü ekleyin: kimlikler yukarıdaki tabloda, süre 1 yıl, fiyat sizin seçiminiz. Her birine Türkçe görünen ad ve açıklama yazın.
   - **Ücretsiz deneme:** Her aboneliğin sayfasında Subscription Prices › Introductory Offers › **+**: tüm ülkeler, tür **Free**, süre **1 Week**.
   - **Satış hazırlığı:** Paid Apps sözleşmesini onaylayın; banka ve vergi bilgilerini girin.
   - **Yayın derlemesi:** Gizlilik politikası adresi GitHub değişkeninde olmalı (`VERNUKO_PRIVACY_POLICY_URL`).
   - In-App Purchase anahtarı ve `wp-config.php` adımı **artık yok**: satın almayı sunucu değil, cihazdaki StoreKit doğrular.
5. **Gizlilik etiketi (App Privacy):** **"Data Not Collected"** seçin. Uygulama Vernuko'ya hiçbir veri göndermez: işletmenin kayıtları cihazda kalır, abonelik cihazda Apple'ın StoreKit'iyle denetlenir. Uygulamadaki gizlilik bildirimi (`PrivacyInfo.xcprivacy`) aynı şekilde yazıldı. (İşletmenin kendi SMS/WhatsApp sağlayıcısına gönderdiği mesajlar işletmenin kendi hesabıyla gider; Vernuko onları görmez.)
6. **İnceleme notu (App Review Information › Notes):**

   > Vernuko works offline; all business data stays on the device and the app has no server. Complete the short setup (any business name, an admin user and password of your choice). Without a subscription the app is read-only; start the free trial in Settings (Ayarlar) › Lisans › "Ücretsiz denemeyi başlat" with a sandbox account. The subscription is verified on the device with StoreKit; no account or sign-in is needed.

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
| Gizlilik politikası adresi | Herkese açık bir sayfa olmalı; App Store Connect bu alanı zorunlu tutar. Sitedeki KVKK sayfası (`/kvkk-aydinlatma-metni/`; GitHub'daki `VERNUKO_PRIVACY_POLICY_URL` ile aynı) kullanılabilir. Metin, temanın 1.3.3 taslağındaki gibi iPhone/iPad uygulamasının bize veri göndermediğini söylemeli. Uygulama bu sayfaya yalnızca bağlantı verir; lisans için siteye bağlanmaz. |
| Destek adresi | Herkese açık bir sayfa olmalı (App Store Connect zorunlu tutar): sitedeki Destek sayfası (`/destek/`; tema 1.4.0'ın kurulum düğmesi oluşturur, satıcı bilgilerini gösterir) |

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
