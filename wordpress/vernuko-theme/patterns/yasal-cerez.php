<?php
/**
 * Title: Yasal taslak: çerez politikası
 * Slug: vernuko/yasal-cerez
 * Categories: vernuko
 * Description: Bu temanın ve Vernuko Lisans eklentisinin gerçekte kullandığı çerezlere göre hazırlanmış taslak. Yayımlamadan önce hukuk danışmanınıza okutun.
 *
 * The text follows how the site sells when the page is created: with WooCommerce and "Payment Plugins for Stripe
 * WooCommerce" (measured 2026-12-12 with WooCommerce 11.3.2 and the Stripe plugin 4.0.22: Stripe's script and cookies
 * only on the cart and checkout pages, WooCommerce's cart cookies only once something is in the cart), or with the
 * license plugin's own purchase page.
 */
$vernuko_magaza = function_exists('vernuko_magaza_modu') && vernuko_magaza_modu();
?>
<!-- wp:heading {"level":1} -->
<h1 class="wp-block-heading">Çerez politikası</h1>
<!-- /wp:heading -->

<!-- wp:paragraph {"className":"vk-uyari"} -->
<p class="vk-uyari">Taslak: bu metni yayımlamadan önce hukuk danışmanınıza okutun ve köşeli parantezleri doldurun. Siteye analiz, reklam veya canlı destek aracı eklerseniz bu metni ve gerekiyorsa açık rıza akışını güncelleyin.</p>
<!-- /wp:paragraph -->

<!-- wp:paragraph -->
<?php if ($vernuko_magaza) : ?>
<p>Bu site ziyaretçileri izlemek, reklam göstermek veya istatistik toplamak için çerez kullanmaz. Yazı tipleri de sitenin kendi sunucusundan yüklenir. Sepet ve ödeme sayfaları dışında ziyaretiniz üçüncü bir şirkete bildirilmez; o iki sayfada kart ödemesini alan Stripe'ın betiği yüklenir ve Stripe, sahteciliği önlemek için kendi çerezlerini kullanır.</p>
<?php else : ?>
<p>Bu site ziyaretçileri izlemek, reklam göstermek veya istatistik toplamak için çerez kullanmaz. Yazı tipleri de sitenin kendi sunucusundan yüklenir; ziyaretiniz üçüncü bir şirkete bildirilmez. Kart ödemesi Stripe'ın kendi sayfasında yapılır; o sayfadaki çerezler Stripe'ındır.</p>
<?php endif; ?>
<!-- /wp:paragraph -->

<!-- wp:heading -->
<h2 class="wp-block-heading">Kullanılan çerezler</h2>
<!-- /wp:heading -->

<!-- wp:html -->
<table class="vk-meslek">
	<thead><tr><th scope="col">Çerez</th><th scope="col">Ne zaman</th><th scope="col">Ne işe yarar</th><th scope="col">Süre</th></tr></thead>
	<tbody>
<?php if ($vernuko_magaza) : ?>
		<tr><th scope="row">wp_woocommerce_session_*</th><td data-baslik="Ne zaman">Satın al düğmesine basınca</td><td data-baslik="Ne işe yarar">Sepetinizi ve ödeme adımını hatırlamak</td><td data-baslik="Süre">2 gün</td></tr>
		<tr><th scope="row">woocommerce_cart_hash, woocommerce_items_in_cart</th><td data-baslik="Ne zaman">Satın al düğmesine basınca</td><td data-baslik="Ne işe yarar">Sepetin dolu olduğunu ve değişip değişmediğini bilmek</td><td data-baslik="Süre">Oturum</td></tr>
		<tr><th scope="row">__stripe_mid, __stripe_sid</th><td data-baslik="Ne zaman">Sepet ve ödeme sayfalarında</td><td data-baslik="Ne işe yarar">Stripe'ın kart ödemesinde sahteciliği önlemesi</td><td data-baslik="Süre">1 yıl, 30 dakika</td></tr>
		<tr><th scope="row">m (m.stripe.com)</th><td data-baslik="Ne zaman">Sepet ve ödeme sayfalarında</td><td data-baslik="Ne işe yarar">Stripe'ın kendi alan adındaki sahtecilik önleme çerezi</td><td data-baslik="Süre">400 gün</td></tr>
<?php else : ?>
		<tr><th scope="row">vk_orders</th><td data-baslik="Ne zaman">Satın alma başlatınca</td><td data-baslik="Ne işe yarar">Ödeme sonucu sayfasında anahtarı yalnızca siparişi veren tarayıcıya göstermek</td><td data-baslik="Süre">7 gün</td></tr>
<?php endif; ?>
		<tr><th scope="row">vk_session</th><td data-baslik="Ne zaman">Lisanslarım bağlantısını açınca</td><td data-baslik="Ne işe yarar">Lisanslarınızı ve bilgisayarlarınızı göstermek</td><td data-baslik="Süre">30 dakika</td></tr>
		<tr><th scope="row">wordpress_*, wp-settings-*</th><td data-baslik="Ne zaman">Yalnızca site hesabıyla giriş yapınca</td><td data-baslik="Ne işe yarar">Oturumun açık kalması</td><td data-baslik="Süre">Oturum veya 14 gün</td></tr>
	</tbody>
</table>
<!-- /wp:html -->

<!-- wp:paragraph -->
<?php if ($vernuko_magaza) : ?>
<p>Bu çerezler hizmetin çalışması için zorunludur ve yalnızca ilgili işlemi yaptığınızda oluşur. Sepetin bir kopyası tarayıcınızın yerel deposunda da tutulur. Tarayıcı ayarlarından silebilirsiniz; bu durumda sepet boşalır ve Lisanslarım sayfası yeniden giriş ister. Stripe'ın çerezleri için Stripe'ın çerez politikasına bakın: [bağlantı].</p>
<?php else : ?>
<p>Bu çerezler hizmetin çalışması için zorunludur ve yalnızca ilgili işlemi yaptığınızda oluşur. Tarayıcı ayarlarından silebilirsiniz; bu durumda satın alma sonucu ve Lisanslarım sayfası yeniden giriş ister.</p>
<?php endif; ?>
<!-- /wp:paragraph -->

<!-- wp:paragraph -->
<p>Sorularınız için: [E-posta]. Son güncelleme: [tarih].</p>
<!-- /wp:paragraph -->
