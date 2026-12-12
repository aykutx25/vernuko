<?php
/**
 * Title: Sayfa: indir
 * Slug: vernuko/indir
 * Categories: vernuko
 * Description: Deneme sürümünü indirme sayfası: indirme düğmesi (Vernuko Lisans eklentisi), gereksinimler ve kurulum adımları.
 */
$vk_yakinda = vernuko_yakinda_metni();
?>
<!-- wp:heading {"level":1} -->
<h1 class="wp-block-heading">Deneme sürümünü indirin</h1>
<!-- /wp:heading -->

<!-- wp:paragraph {"style":{"typography":{"fontSize":"1.25rem"}}} -->
<p style="font-size:1.25rem">Randevu, Stok ve Teknik Servis aynı kurulum dosyasındadır; hangisini kullanacağınızı kurulumda seçersiniz. 30 gün boyunca her şey açıktır ve kart bilgisi istenmez.</p>
<!-- /wp:paragraph -->

<!-- wp:shortcode -->
[vernuko_indir]
<!-- /wp:shortcode -->

<!-- wp:paragraph {"fontSize":"kucuk","textColor":"gri"} -->
<p class="has-gri-color has-text-color has-kucuk-font-size">Windows 10 veya 11 (64 bit) gerekir. Kurulum için yönetici izni istenmez; program kullanıcı klasörüne kurulur.<?php echo $vk_yakinda !== '' ? ' ' . esc_html($vk_yakinda) . ' sürümleri yakında.' : ''; ?></p>
<!-- /wp:paragraph -->

<!-- wp:heading {"style":{"spacing":{"margin":{"top":"3rem"}}}} -->
<h2 class="wp-block-heading" style="margin-top:3rem">Kurduktan sonra</h2>
<!-- /wp:heading -->

<!-- wp:html -->
<ol class="vk-adimlar">
	<li><div><b>Programı seçin.</b> <span>Randevu, Stok ya da Teknik Servis. Randevu'da mesleğinizi de seçersiniz; terimler ve önerilen hizmetler ona göre gelir.</span></div></li>
	<li><div><b>Yönetici hesabınızı oluşturun.</b> <span>Diğer kullanıcılar ve yetkileri programın içinden eklenir.</span></div></li>
	<li><div><b>Yedek klasörünü seçin ve kurtarma anahtarını saklayın.</b> <span>Anahtar yedekleri açmanın tek yoludur; kâğıda yazıp güvenli bir yere koyun.</span></div></li>
	<li><div><b>Satın aldığınızda lisans anahtarını girin.</b> <span>Ayarlar › Lisans bölümünde. Kayıtlarınız olduğu gibi kalır.</span></div></li>
</ol>
<!-- /wp:html -->

<!-- wp:paragraph {"style":{"spacing":{"margin":{"top":"2rem"}}}} -->
<p style="margin-top:2rem">Başka bir bilgisayardan geçiyorsanız kurulumun ilk ekranında <strong>Yedekten geri yükle</strong>'yi seçin.</p>
<!-- /wp:paragraph -->

<!-- wp:heading {"style":{"spacing":{"margin":{"top":"3rem"}}}} -->
<h2 class="wp-block-heading" style="margin-top:3rem">Programlar</h2>
<!-- /wp:heading -->

<!-- wp:html -->
<?php echo vernuko_urunler_html(); ?>
<!-- /wp:html -->
