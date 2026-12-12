<?php
/**
 * Title: Alt bölüm
 * Slug: vernuko/alt
 * Categories: vernuko
 * Inserter: false
 */
$vk_yakinda = vernuko_yakinda_metni();
?>
<!-- wp:group {"tagName":"footer","className":"vk-alt vk-koyu","layout":{"type":"constrained"}} -->
<footer class="wp-block-group vk-alt vk-koyu"><!-- wp:html -->
<div class="vk-alt__izgara alignwide">
	<div class="vk-alt__marka">
		<a class="vk-logo" href="<?php echo esc_url(home_url('/')); ?>"><img src="<?php echo esc_url(get_template_directory_uri() . '/assets/img/vernuko-logo-beyaz.svg'); ?>" alt="Vernuko, ana sayfa" width="174" height="30"></a>
		<p>Randevu, stok ve teknik servis programları. Windows 10 ve 11'de çalışır<?php echo $vk_yakinda !== '' ? '; ' . esc_html($vk_yakinda) . ' sürümleri yakında' : ''; ?>.</p>
		<p>Bu site sizi izlemez: analiz, reklam ve dış yazı tipi yok. Yalnızca satın alma ve Lisanslarım için gereken çerezler kullanılır; kart ödemesini Stripe alır.</p>
	</div>
	<nav aria-label="Programlar">
		<h2>Programlar</h2>
		<ul>
<?php foreach (vernuko_urunler() as $vk_urun) : ?>
			<li><a href="<?php echo esc_url(home_url($vk_urun['sayfa'])); ?>"><?php echo esc_html($vk_urun['ad']); ?></a></li>
<?php endforeach; ?>
			<li><a href="<?php echo esc_url(home_url('/indir/')); ?>">Deneme sürümünü indir</a></li>
		</ul>
	</nav>
	<nav aria-label="Vernuko">
		<h2>Vernuko</h2>
		<ul>
			<li><a href="<?php echo esc_url(home_url('/#fiyat')); ?>">Fiyat</a></li>
			<li><a href="<?php echo esc_url(home_url('/#sorular')); ?>">Sorular</a></li>
			<li><a href="<?php echo esc_url(home_url('/lisanslarim/')); ?>">Lisanslarım</a></li>
			<li><a href="<?php echo esc_url(home_url('/destek/')); ?>">Destek</a></li>
		</ul>
	</nav>
	<nav aria-label="Yasal">
		<h2>Yasal</h2>
		<ul>
			<li><a href="<?php echo esc_url(home_url('/on-bilgilendirme-formu/')); ?>">Ön bilgilendirme formu</a></li>
			<li><a href="<?php echo esc_url(home_url('/mesafeli-satis-sozlesmesi/')); ?>">Mesafeli satış sözleşmesi</a></li>
			<li><a href="<?php echo esc_url(home_url('/kvkk-aydinlatma-metni/')); ?>">KVKK aydınlatma metni</a></li>
			<li><a href="<?php echo esc_url(home_url('/cerez-politikasi/')); ?>">Çerez politikası</a></li>
		</ul>
	</nav>
	<div>
		<h2>Satıcı</h2>
		<p class="vk-alt__satici"><?php echo vernuko_satici_alt_html(); // Görünüm › Vernuko kurulumu › Satıcı bilgileri ?></p>
	</div>
	<p class="vk-alt__son">© <?php echo esc_html(wp_date('Y')); ?> Vernuko. Program açık kaynaktır (AGPL-3.0).</p>
</div>
<!-- /wp:html --></footer>
<!-- /wp:group -->
