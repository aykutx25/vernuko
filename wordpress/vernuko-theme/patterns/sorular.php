<?php
/**
 * Title: Ana sayfa: sorular
 * Slug: vernuko/sorular
 * Categories: vernuko
 * Description: Sık sorulan sorular (açılır liste).
 */
$vk_yakinda = vernuko_yakinda_metni();
$sorular = [
    ['İnternet olmadan gerçekten çalışıyor mu?', 'Evet. Kayıtlar, kasa ve yedek tamamen bu bilgisayarda çalışır. Lisans, internet olduğunda kendiliğinden yenilenir; bağlantı uzun süre hiç olmazsa (yenileme tarihinden sonra 14 gün) program salt okunur moda geçer. Kayıtlar silinmez.'],
    ['Telefonda, tablette veya Mac\'te çalışır mı?', $vk_yakinda !== ''
        ? 'Bugün Windows 10 ve 11\'de çalışır. ' . $vk_yakinda . ' sürümleri hazırlanıyor; çıktıklarında bu sitede duyurulur.'
        : 'Evet. Hangi cihazlarda çalıştığı ana sayfada yazıyor.'],
    ['Üç program aynı kurulum dosyası mı?', 'Evet. Kurulum dosyası üçü için aynıdır; hangi programı kullanacağınızı kurulumda seçersiniz. Lisanslar ayrıdır: her program kendi anahtarıyla çalışır.'],
    ['Birden fazla bilgisayarda kullanabilir miyim?', 'Evet. Bir bilgisayar ana bilgisayar olur, aynı işyeri ağındaki diğerleri ona bağlanır ve herkes aynı kayıtları görür. Kaç bilgisayar bağlanacağı lisansınızdaki sayıyla belirlenir.'],
    ['Bilgisayar bozulursa ne olur?', 'Yedekler şifrelidir ve sizin seçtiğiniz yerdedir: USB bellek, harici disk ya da OneDrive, Google Drive, Dropbox klasörünüz. Yeni bilgisayara Vernuko\'yu kurarken "yedekten geri yükle" seçilir ve kurtarma anahtarı girilir.'],
    ['Müşterilere SMS veya WhatsApp hatırlatması gider mi?', 'İsterseniz. Kendi İleti Merkezi (SMS) veya WhatsApp Business hesabınızı bağlarsınız; mesajlar oradan, onların fiyatıyla gider. Varsayılan kapalıdır; aylık sınırı siz koyarsınız.'],
    ['Fatura ya da fiş keser mi?', 'Hayır. Vernuko tahsilat ve satış kaydı tutar; mali fiş, e-Arşiv ve e-Fatura düzenlemez. Bunlar için yazar kasa POS\'unuz, fatura programınız ya da mali müşaviriniz gerekir.'],
    ['KVKK açısından ne değişiyor?', 'Kayıtlar sizin bilgisayarınızda durduğu için veri sorumlusu sizsiniz ve veriler bir yazılım firmasının sunucusuna gönderilmez. Program kişi bazında dışa aktarma ve anonimleştirme araçları sunar. Kendi aydınlatma metninizi hazırlamanız gerekir.'],
    ['Deneme bitince kayıtlarım ne olur?', 'Hiçbir şey silinmez. Program salt okunur olur; lisans anahtarını girdiğinizde aynı kayıtlarla devam edersiniz.'],
];
?>
<!-- wp:html -->
<section id="sorular" class="vk-bolum vk-sorular alignfull"><div class="vk-ic vk-sorular__izgara">
	<h2>Sorular</h2>
	<div class="vk-sorular__liste">
<?php foreach ($sorular as [$soru, $cevap]) : ?>
		<details><summary><?php echo esc_html($soru); ?></summary><p><?php echo esc_html($cevap); ?></p></details>
<?php endforeach; ?>
	</div>
</div></section>
<!-- /wp:html -->
