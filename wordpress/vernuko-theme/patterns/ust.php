<?php
/**
 * Title: Üst bölüm
 * Slug: vernuko/ust
 * Categories: vernuko
 * Inserter: false
 */
$vk_logo = '<a class="vk-logo" href="' . esc_url(home_url('/')) . '"><img src="' . esc_url(get_template_directory_uri() . '/assets/img/vernuko-logo-beyaz.svg') . '" alt="Vernuko, ana sayfa" width="174" height="30"></a>';
$vk_menu = [];
foreach (vernuko_urunler() as $vk_urun) {
    $vk_menu[] = [$vk_urun['kisa'], home_url($vk_urun['sayfa'])];
}
$vk_menu[] = ['Fiyat', home_url('/#fiyat')];
$vk_menu[] = ['Sorular', home_url('/#sorular')];
$vk_menu[] = ['Lisanslarım', home_url('/lisanslarim/')];
?>
<!-- wp:group {"tagName":"header","className":"vk-ust vk-koyu","layout":{"type":"constrained"}} -->
<header class="wp-block-group vk-ust vk-koyu"><!-- wp:group {"align":"wide","className":"vk-ust__ic","layout":{"type":"flex","flexWrap":"nowrap","justifyContent":"space-between"}} -->
<div class="wp-block-group alignwide vk-ust__ic"><!-- wp:html -->
<?php echo $vk_logo; ?>
<!-- /wp:html -->

<!-- wp:html -->
<nav class="vk-ust__menu" aria-label="Site">
<?php foreach ($vk_menu as [$vk_ad, $vk_adres]) : ?>
	<a href="<?php echo esc_url($vk_adres); ?>"><?php echo esc_html($vk_ad); ?></a>
<?php endforeach; ?>
	<a class="vk-dugme vk-dugme--sari" href="<?php echo esc_url(home_url('/indir/')); ?>">Deneme sürümünü indir</a>
</nav>
<!-- /wp:html -->

<!-- wp:navigation {"overlayMenu":"always","icon":"menu","overlayBackgroundColor":"murekkep","overlayTextColor":"beyaz","className":"vk-ust__telefon","ariaLabel":"Site menüsü","layout":{"type":"flex","justifyContent":"left"}} -->
<?php foreach ($vk_menu as [$vk_ad, $vk_adres]) : ?>
<!-- wp:navigation-link {"label":"<?php echo esc_attr($vk_ad); ?>","url":"<?php echo esc_url($vk_adres); ?>","kind":"custom","isTopLevelLink":true} /-->
<?php endforeach; ?>
<!-- wp:navigation-link {"label":"Deneme sürümünü indir","url":"<?php echo esc_url(home_url('/indir/')); ?>","kind":"custom","isTopLevelLink":true,"className":"vk-menu-indir"} /-->
<!-- /wp:navigation --></div>
<!-- /wp:group --></header>
<!-- /wp:group -->
