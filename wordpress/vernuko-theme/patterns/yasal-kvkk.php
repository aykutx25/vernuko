<?php
/**
 * Title: Yasal taslak: KVKK aydınlatma metni (satış sitesi)
 * Slug: vernuko/yasal-kvkk
 * Categories: vernuko
 * Description: Satın alma formunun gerçekte topladığı verilere göre başlıkları hazır taslak. Hukuk danışmanınıza tamamlatın.
 *
 * The lists follow how the site sells when the page is created: WooCommerce's checkout form and what "Payment Plugins
 * for Stripe WooCommerce" 4.0.22 sends to Stripe (its source, read 2026-12-12), or the license plugin's own form.
 */
$vernuko_magaza = function_exists('vernuko_magaza_modu') && vernuko_magaza_modu();
?>
<!-- wp:heading {"level":1} -->
<h1 class="wp-block-heading">KVKK aydınlatma metni</h1>
<!-- /wp:heading -->

<!-- wp:paragraph {"className":"vk-uyari"} -->
<p class="vk-uyari">Taslak: başlıklar ve veri listesi bu sitenin satın alma formuna göre hazırlandı; hukuki değerlendirme içermez. Yayımlamadan önce hukuk danışmanınıza tamamlatın.</p>
<!-- /wp:paragraph -->

<!-- wp:heading -->
<h2 class="wp-block-heading">Veri sorumlusu</h2>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p>[Ticari unvan], [açık adres], [MERSİS numarası]. İletişim: [e-posta].</p>
<!-- /wp:paragraph -->

<!-- wp:heading -->
<h2 class="wp-block-heading">İşlenen veriler</h2>
<!-- /wp:heading -->

<!-- wp:list -->
<ul class="wp-block-list"><!-- wp:list-item -->
<?php if ($vernuko_magaza) : ?>
<li>Satın alırken: ad soyad, e-posta, fatura adresi (ülke, il, ilçe, posta kodu); isterseniz telefon ve sipariş notu. Siparişle birlikte IP adresiniz ve tarayıcı bilginiz kaydedilir.</li>
<?php else : ?>
<li>Satın alırken: ad soyad, e-posta, cep telefonu, fatura adresi ve şehir; isterseniz firma unvanı, vergi dairesi, VKN veya T.C. kimlik numarası.</li>
<?php endif; ?>
<!-- /wp:list-item -->

<!-- wp:list-item -->
<?php if ($vernuko_magaza) : ?>
<li>Ödeme sırasında: sipariş numarası, tutar ve ödeme sağlayıcısının işlem numarası. Kart bilgileri bu siteye gelmez; ödeme sayfasında doğrudan Stripe'ın alanına girilir.</li>
<?php else : ?>
<li>Ödeme sırasında: sipariş numarası, tutar, ödeme sağlayıcısının işlem numarası ve IP adresi. Kart bilgileri bu siteye gelmez; doğrudan ödeme sağlayıcısına girilir.</li>
<?php endif; ?>
<!-- /wp:list-item -->

<!-- wp:list-item -->
<li>Windows programında lisans kullanırken: lisans anahtarı, bilgisayarın tek yönlü özetlenmiş kimliği ve bilgisayara verdiğiniz ad, son doğrulama zamanı.</li>
<!-- /wp:list-item -->

<!-- wp:list-item -->
<li>iPhone/iPad uygulaması bize hiçbir veri göndermez. Abonelik App Store'dan alınır ve cihazın üzerinde Apple tarafından doğrulanır; ödeme, kart ve Apple hesabı bilgileri Apple'da kalır. Apple bize satışları, kişiyi tanıtmayan toplu raporlar olarak bildirir.</li>
<!-- /wp:list-item --></ul>
<!-- /wp:list -->

<!-- wp:heading -->
<h2 class="wp-block-heading">Amaç ve hukuki sebep</h2>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p>[Sözleşmenin kurulması ve ifası, faturalandırma ve vergi yükümlülükleri, lisansın doğrulanması — hukuk danışmanınızla tamamlayın.]</p>
<!-- /wp:paragraph -->

<!-- wp:heading -->
<h2 class="wp-block-heading">Aktarılan taraflar</h2>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<?php if ($vernuko_magaza) : ?>
<p>[Ödeme sağlayıcısı: Stripe. Kart bilgileri ödeme sayfasında doğrudan Stripe'a girilir ve bu siteye ulaşmaz. Ödeme için Stripe'a ad soyad, e-posta, girdiyseniz telefon, fatura adresi, sipariş numarası, tutar, aldığınız ürünün adı, IP adresiniz ve tarayıcı bilginiz iletilir; Stripe sahteciliği önlemek için sepet ve ödeme sayfalarında kendi çerezlerini de kullanır. Stripe ve satıcı şirket yurt dışındadır: yurt dışına aktarım bölümünü hukuk danışmanınızla tamamlayın.], [e-posta gönderim hizmeti], [muhasebeci], [barındırma firması ve sunucunun bulunduğu ülke].</p>
<?php else : ?>
<p>[Ödeme sağlayıcısı: Stripe. Ödeme için Stripe'a sipariş numarası, e-posta adresiniz ve paketin adı iletilir; kart bilgileri Stripe'ın kendi sayfasında girilir ve bu siteye ulaşmaz. Stripe ve satıcı şirket yurt dışındadır: yurt dışına aktarım bölümünü hukuk danışmanınızla tamamlayın.], [e-posta gönderim hizmeti], [muhasebeci], [barındırma firması ve sunucunun bulunduğu ülke].</p>
<?php endif; ?>
<!-- /wp:paragraph -->

<!-- wp:heading -->
<h2 class="wp-block-heading">Saklama süresi ve haklarınız</h2>
<!-- /wp:heading -->

<!-- wp:paragraph -->
<p>[Saklama süreleri.] KVKK'nın 11. maddesindeki haklarınız için [başvuru yolu] adresine yazabilirsiniz.</p>
<!-- /wp:paragraph -->

<!-- wp:paragraph {"fontSize":"kucuk","textColor":"gri"} -->
<p class="has-gri-color has-text-color has-kucuk-font-size">Not: Vernuko programına girdiğiniz müşteri kayıtları bu siteye gönderilmez; onların veri sorumlusu programı kullanan işletmedir.</p>
<!-- /wp:paragraph -->
