<?php
/**
 * Title: Ödeme sayfası üst bölümü
 * Slug: vernuko/odeme-ust
 * Categories: vernuko
 * Inserter: false
 */
$vk_cart = function_exists('wc_get_cart_url') ? wc_get_cart_url() : home_url('/');
?>
<!-- wp:group {"tagName":"header","className":"vk-ust vk-ust--odeme vk-koyu","layout":{"type":"constrained"}} -->
<header class="wp-block-group vk-ust vk-ust--odeme vk-koyu"><!-- wp:group {"align":"wide","className":"vk-ust__ic","layout":{"type":"flex","flexWrap":"nowrap","justifyContent":"space-between"}} -->
<div class="wp-block-group alignwide vk-ust__ic"><!-- wp:html -->
<a class="vk-logo" href="<?php echo esc_url(home_url('/')); ?>"><img src="<?php echo esc_url(get_template_directory_uri() . '/assets/img/vernuko-logo-beyaz.svg'); ?>" alt="Vernuko, ana sayfa" width="174" height="30"></a>
<!-- /wp:html -->

<!-- wp:html -->
<a class="vk-ust__geri" href="<?php echo esc_url($vk_cart); ?>">Sepete dön</a>
<!-- /wp:html --></div>
<!-- /wp:group --></header>
<!-- /wp:group -->
