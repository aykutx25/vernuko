<?php
/**
 * Title: Sayfa: destek
 * Slug: vernuko/destek
 * Categories: vernuko
 * Description: Destek sayfası: satıcının iletişim bilgileri (Görünüm › Vernuko kurulumu'ndan okunur), yazarken eklenecekler ve sık sorulanlar. App Store'un istediği destek adresi olarak da kullanılır.
 */
?>
<!-- wp:heading {"level":1} -->
<h1 class="wp-block-heading">Destek</h1>
<!-- /wp:heading -->

<!-- wp:paragraph {"style":{"typography":{"fontSize":"1.25rem"}}} -->
<p style="font-size:1.25rem">Kurulum, lisans, yedekleme ve kullanımla ilgili sorularınız için bize yazın.</p>
<!-- /wp:paragraph -->

<!-- wp:shortcode -->
[vernuko_iletisim]
<!-- /wp:shortcode -->

<!-- wp:heading {"style":{"spacing":{"margin":{"top":"3rem"}}}} -->
<h2 class="wp-block-heading" style="margin-top:3rem">Yazarken ekleyin</h2>
<!-- /wp:heading -->

<!-- wp:list -->
<ul class="wp-block-list"><!-- wp:list-item -->
<li>Hangi program: Vernuko Randevu, Vernuko Stok ya da Vernuko Teknik Servis.</li>
<!-- /wp:list-item -->

<!-- wp:list-item -->
<li>Hangi cihaz: Windows bilgisayar, iPhone ya da iPad.</li>
<!-- /wp:list-item -->

<!-- wp:list-item -->
<li>Ne yaparken oldu ve ekranda ne yazıyordu. Ekran görüntüsü işimizi kolaylaştırır; müşterilerinizin bilgisi görünüyorsa üstünü kapatın.</li>
<!-- /wp:list-item --></ul>
<!-- /wp:list -->

<!-- wp:paragraph {"className":"vk-uyari"} -->
<p class="vk-uyari">Parolanızı, kurtarma anahtarınızı ve yedek dosyanızı kimseye göndermeyin. Destek için bunlara ihtiyacımız olmaz.</p>
<!-- /wp:paragraph -->

<!-- wp:heading {"style":{"spacing":{"margin":{"top":"3rem"}}}} -->
<h2 class="wp-block-heading" style="margin-top:3rem">Sık sorulanlar</h2>
<!-- /wp:heading -->

<!-- wp:heading {"level":3} -->
<h3 class="wp-block-heading">Lisans anahtarımı bulamıyorum</h3>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p><a href="<?php echo esc_url(wp_make_link_relative(home_url('/lisanslarim/'))); ?>">Lisanslarım</a> sayfasına satın alırken yazdığınız e-posta adresini girin. Gelen bağlantıyla anahtarınızı, bitiş tarihini ve anahtarın bağlı olduğu bilgisayarları görürsünüz.</p>
<!-- /wp:paragraph -->

<!-- wp:heading {"level":3} -->
<h3 class="wp-block-heading">Bilgisayarım değişti ya da bozuldu</h3>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p>Eski bilgisayarı <a href="<?php echo esc_url(wp_make_link_relative(home_url('/lisanslarim/'))); ?>">Lisanslarım</a> sayfasından kaldırın, sonra anahtarı yeni bilgisayarda girin. Kayıtlarınızı yeni bilgisayara yedekten geri yüklersiniz: kurulumun ilk ekranında <strong>Yedekten geri yükle</strong>'yi seçin.</p>
<!-- /wp:paragraph -->

<!-- wp:heading {"level":3} -->
<h3 class="wp-block-heading">Kayıtlarım nerede duruyor?</h3>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p>Kendi bilgisayarınızda ya da telefonunuzda. Bizde bir kopyası yoktur; bu yüzden kaybolan bir kaydı biz geri getiremeyiz. Yedeklemeyi açık tutun ve kurtarma anahtarınızı güvenli bir yerde saklayın.</p>
<!-- /wp:paragraph -->

<!-- wp:heading {"level":3} -->
<h3 class="wp-block-heading">iPhone ve iPad aboneliği</h3>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p>iPhone ve iPad uygulamasının aboneliği App Store'dan alınır ve Apple Hesabınıza bağlıdır. İptal etmek ya da yenilemeyi kapatmak için cihazınızda <strong>Ayarlar › adınız › Abonelikler</strong> bölümünü açın. İade taleplerine Apple bakar: <a href="https://reportaproblem.apple.com">reportaproblem.apple.com</a>. Windows lisansı bu siteden alınır ve iPhone/iPad aboneliğinden ayrıdır.</p>
<!-- /wp:paragraph -->
