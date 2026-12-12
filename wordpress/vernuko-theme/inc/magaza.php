<?php
/**
 * Mağaza modu: satış WooCommerce üzerinden.
 *
 * While WooCommerce is active the licenses are WooCommerce products (the license plugin's "Vernuko lisansı" fields on
 * the product): the price receipt lists them, its button puts exactly that product in the cart and opens the checkout,
 * and the payment is taken by whichever WooCommerce gateway the shop uses (e.g. "Payment Plugins for Stripe
 * WooCommerce"). The license plugin makes the key when the order is paid. The plugin's own purchase page is not used.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

defined('ABSPATH') || exit;

/** ?vk_al=<product id>: "buy this one". */
const VERNUKO_AL = 'vk_al';

function vernuko_magaza_var(): bool
{
    return class_exists('WooCommerce') && function_exists('wc_get_product') && function_exists('WC');
}

/** Sales go through the shop whenever WooCommerce is active. */
function vernuko_magaza_modu(): bool
{
    return (bool) apply_filters('vernuko_magaza_modu', vernuko_magaza_var());
}

/** The periods the setup page offers to create products for. */
function vernuko_magaza_donemler(): array
{
    return [
        'yillik' => ['ad' => 'Yıllık', 'gun' => 365, 'varsayilan' => '2.999,00'],
        'aylik' => ['ad' => 'Aylık', 'gun' => 30, 'varsayilan' => '399,00'],
    ];
}

/**
 * The shop's license products, longest period first.
 * $hepsi: also drafts and products without a price (the setup page shows what exists); otherwise only what a
 * visitor can buy.
 * @return list<array{id:int,ad:string,urun:string,tur:string,gun:int,cihaz:int,paket:string,fiyat:float,durum:string}>
 */
function vernuko_magaza_urunler(bool $hepsi = false): array
{
    static $onbellek = [];
    if (!vernuko_magaza_var()) {
        return [];
    }
    if (isset($onbellek[(int) $hepsi])) {
        return $onbellek[(int) $hepsi];
    }
    $idler = get_posts([
        'post_type' => 'product',
        'post_status' => $hepsi ? ['publish', 'draft', 'pending', 'private', 'future'] : 'publish',
        'numberposts' => 200,
        'fields' => 'ids',
        'orderby' => 'ID',
        'order' => 'ASC',
        'meta_query' => [['key' => '_vernuko_license', 'value' => 'yes']],
    ]);
    $urunler = [];
    foreach ($idler as $id) {
        $p = wc_get_product((int) $id);
        if (!$p instanceof WC_Product) {
            continue;
        }
        $program = (string) $p->get_meta('_vernuko_product');
        $fiyat = $p->get_price() === '' ? 0.0 : (float) wc_get_price_including_tax($p);
        if (!$hepsi && (!$p->is_purchasable() || $fiyat <= 0)) {
            continue;
        }
        $urunler[] = [
            'id' => (int) $id,
            'ad' => $p->get_name(),
            // Products saved before the plugin knew several programs carry no program: they are Randevu, as in the plugin.
            'urun' => vernuko_urun($program) !== null ? $program : VERNUKO_RANDEVU,
            'tur' => $p->get_meta('_vernuko_kind') === 'renewal' ? 'renewal' : 'new',
            'gun' => max(1, (int) ($p->get_meta('_vernuko_days') ?: 365)),
            'cihaz' => max(1, (int) ($p->get_meta('_vernuko_devices') ?: 1)),
            'paket' => (string) ($p->get_meta('_vernuko_edition') ?: 'Standart'),
            'fiyat' => $fiyat,
            'durum' => $p->get_status(),
        ];
    }
    usort($urunler, static fn (array $a, array $b) => [$b['gun'], $a['id']] <=> [$a['gun'], $b['id']]);
    return $onbellek[(int) $hepsi] = $urunler;
}

/** "Vernuko Stok – Yıllık" on the Stok receipt is "Yıllık": the receipt's heading already names the program. */
function vernuko_magaza_kisa_ad(string $ad, string $urun): string
{
    $u = vernuko_urun($urun);
    if ($u === null || mb_stripos($ad, $u['ad']) !== 0) {
        return $ad;
    }
    $kisa = (string) preg_replace('/^[\s\-–—:,·|]+/u', '', mb_substr($ad, mb_strlen($u['ad'])));
    return $kisa !== '' ? $kisa : $ad;
}

/** A price as the site writes it: "2.999,00 TL" in lira, the shop's own format in any other currency. */
function vernuko_magaza_fiyat_metni(float $tutar): string
{
    if (get_woocommerce_currency() === 'TRY') {
        return number_format($tutar, 2, ',', '.') . ' TL';
    }
    return trim(str_replace("\u{00A0}", ' ', html_entity_decode(wp_strip_all_tags(wc_price($tutar)), ENT_QUOTES, 'UTF-8')));
}

function vernuko_magaza_al_adresi(int $id): string
{
    return add_query_arg(VERNUKO_AL, $id, home_url('/'));
}

/**
 * The receipt's button. The cart then holds that one license, once: pressing it twice, or going back and choosing
 * another plan, never leaves two licenses to pay for. After WooCommerce has read the cart from the session (10) and
 * handled its own add-to-cart (20).
 */
add_action('wp_loaded', static function (): void {
    if (!isset($_GET[VERNUKO_AL]) || is_admin() || !vernuko_magaza_modu() || !function_exists('wc_get_checkout_url') || WC()->cart === null) {
        return;
    }
    $id = absint(wp_unslash($_GET[VERNUKO_AL]));
    $secilen = null;
    foreach (vernuko_magaza_urunler() as $u) {
        if ($u['id'] === $id && $u['tur'] === 'new') {
            $secilen = $u;
            break;
        }
    }
    nocache_headers();
    if ($secilen === null) {
        // Not a license on sale (an old link, a product taken off sale): back to the prices instead of an empty checkout.
        wp_safe_redirect(home_url('/'));
        exit;
    }
    try {
        WC()->cart->empty_cart();
        $eklendi = WC()->cart->add_to_cart($id, 1);
    } catch (\Throwable $e) {
        $eklendi = false;
    }
    wp_safe_redirect($eklendi ? wc_get_checkout_url() : wc_get_cart_url());
    exit;
}, 25);

/** The buy links change the visitor's cart; a crawler has no business following them. */
add_filter('robots_txt', static function ($cikti, $acik) {
    if (!$acik || !vernuko_magaza_modu()) {
        return $cikti;
    }
    $satir = 'Disallow: /*?' . VERNUKO_AL . "=\n";
    // Into the group WordPress and WooCommerce already write for every crawler; a second group of the same name is not read by all of them.
    $yeni = preg_replace('/^User-agent: \*\R/mi', "User-agent: *\n" . $satir, (string) $cikti, 1, $kac);
    return $kac > 0 ? $yeni : $cikti . "\nUser-agent: *\n" . $satir;
}, 20, 2);

// ------------------------------------------------------------------------------------------------ the shop's pages

/**
 * A Turkish site sells to businesses in Türkiye: the checkout's country starts there, whatever the shop's own address
 * is (the seller may be abroad). Filter vernuko_magaza_varsayilan_ulke to change it; '' leaves WooCommerce's setting.
 */
add_filter('woocommerce_customer_default_location', static function ($konum) {
    if (!str_starts_with((string) get_locale(), 'tr')) {
        return $konum;
    }
    $ulke = (string) apply_filters('vernuko_magaza_varsayilan_ulke', 'TR');
    return $ulke !== '' ? $ulke : $konum;
});

/** The site writes lira as "TL" everywhere; the shop's pages and e-mails do the same. */
add_filter('woocommerce_currency_symbol', static fn ($simge, $birim) => $birim === 'TRY' ? 'TL' : $simge, 10, 2);

/** A license has no photograph: the order summary shows the Vernuko mark instead of WooCommerce's grey placeholder. */
add_filter('woocommerce_placeholder_img_src', static fn () => get_template_directory_uri() . '/assets/img/apple-touch-icon.png');

// ------------------------------------------------------------------------------------------------ setup: settings

/** A shop that has listed and sold nothing yet. Only then may the setup page choose its currency. */
function vernuko_magaza_bos(): bool
{
    if (!vernuko_magaza_var()) {
        return false;
    }
    $urun = get_posts(['post_type' => 'product', 'post_status' => 'any', 'numberposts' => 1, 'fields' => 'ids']);
    $siparis = wc_get_orders(['limit' => 1, 'return' => 'ids', 'status' => array_keys(wc_get_order_statuses())]);
    return !$urun && !$siparis;
}

/** The currencies the setup page offers. */
function vernuko_magaza_para_birimleri(): array
{
    return ['TRY' => 'Türk lirası (TL)', 'GBP' => 'İngiliz sterlini (£)', 'EUR' => 'Avro (€)', 'USD' => 'ABD doları ($)'];
}

/**
 * What the setup button would still set in the shop: the page the checkout's "terms" line links to and the privacy
 * page (WordPress points that at its own unpublished sample page).
 * @return list<string> 'sozlesme' | 'gizlilik' | 'basliklar' | 'izleme'
 */
function vernuko_magaza_ayar_eksikleri(): array
{
    if (!vernuko_magaza_modu()) {
        return [];
    }
    $eksik = [];
    $yayinda = static fn (int $id): bool => $id > 0 && get_post_status($id) === 'publish';
    if (!$yayinda((int) get_option('woocommerce_terms_page_id'))) {
        $eksik[] = 'sozlesme';
    }
    if (!$yayinda((int) get_option('wp_page_for_privacy_policy'))) {
        $eksik[] = 'gizlilik';
    }
    if (vernuko_magaza_ingilizce_basliklar()) {
        $eksik[] = 'basliklar';
    }
    // Offered once: an owner who switches it back on afterwards has decided so (the readiness list then says what it means).
    if (vernuko_magaza_izleme_acik() && !get_option('vernuko_magaza_izleme_kapatildi')) {
        $eksik[] = 'izleme';
    }
    if (vernuko_magaza_kart_ayarsiz()) {
        $eksik[] = 'kart';
    }
    return $eksik;
}

/** The card option of "Payment Plugins for Stripe WooCommerce" (gateway stripe_cc), or null. */
function vernuko_magaza_kart_gecidi(): ?object
{
    if (!function_exists('stripe_wc') || !vernuko_magaza_var()) {
        return null;
    }
    try {
        $g = WC()->payment_gateways()->payment_gateways()['stripe_cc'] ?? null;
    } catch (\Throwable $e) {
        return null;
    }
    return is_object($g) && method_exists($g, 'get_option_key') && method_exists($g, 'update_option') ? $g : null;
}

/**
 * The Stripe plugin's checkout block reads the card option's SAVED settings and nothing else (measured with 4.0.22):
 * until that settings page has been saved once, the option shows at checkout without a title and without the
 * plugin's own defaults (payment form, card icons). True while the title is missing from the saved settings.
 */
function vernuko_magaza_kart_ayarsiz(): bool
{
    $g = vernuko_magaza_kart_gecidi();
    if ($g === null) {
        return false;
    }
    $kayit = get_option((string) $g->get_option_key(), null);
    return !is_array($kayit) || trim((string) ($kayit['title_text'] ?? '')) === '';
}

/** The title customers see next to the card option. */
function vernuko_magaza_kart_basligi(): string
{
    return (string) apply_filters('vernuko_magaza_kart_basligi', str_starts_with((string) get_locale(), 'tr') ? 'Kredi / banka kartı' : 'Credit / debit card');
}

/**
 * WooCommerce's "order attribution": on by default, it writes sbjs_* cookies for every visitor on the first page (where
 * they came from, the campaign, the browser) to show the source next to an order. The site says it does not track.
 */
function vernuko_magaza_izleme_acik(): bool
{
    return vernuko_magaza_var() && get_option('woocommerce_feature_order_attribution_enabled', 'yes') === 'yes';
}

/**
 * The shop's own pages whose title stayed English on a Turkish site (WooCommerce made them before its translation
 * arrived): page id => Turkish title. Only a title that still is WooCommerce's English original.
 * @return array<int,string>
 */
function vernuko_magaza_ingilizce_basliklar(): array
{
    if (!str_starts_with((string) get_locale(), 'tr') || !function_exists('wc_get_page_id')) {
        return [];
    }
    $basliklar = [];
    foreach (['shop' => ['Shop', 'Mağaza'], 'cart' => ['Cart', 'Sepet'], 'checkout' => ['Checkout', 'Ödeme'], 'myaccount' => ['My account', 'Hesabım']] as $sayfa => [$ingilizce, $turkce]) {
        $id = (int) wc_get_page_id($sayfa);
        if ($id > 0 && get_the_title($id) === $ingilizce) {
            $basliklar[$id] = $turkce;
        }
    }
    return $basliklar;
}

/** @return list<string> what was set, one line each */
function vernuko_magaza_ayarla(): array
{
    $yapilan = [];
    $eksik = vernuko_magaza_ayar_eksikleri();
    $sayfa = static function (string $adres): int {
        $s = vernuko_kurulum_sayfa($adres);
        return $s !== null && $s->post_status === 'publish' ? (int) $s->ID : 0;
    };
    if (in_array('sozlesme', $eksik, true) && ($id = $sayfa('on-bilgilendirme-formu')) > 0) {
        update_option('woocommerce_terms_page_id', $id);
        $yapilan[] = 'Mağazanın "Şartlar ve koşullar" sayfası Ön bilgilendirme formu yapıldı (ödeme sayfasındaki onay satırı oraya bağlanır).';
    }
    if (in_array('gizlilik', $eksik, true) && ($id = $sayfa('kvkk-aydinlatma-metni')) > 0) {
        update_option('wp_page_for_privacy_policy', $id);
        $yapilan[] = 'Gizlilik politikası sayfası KVKK aydınlatma metni yapıldı.';
    }
    if (in_array('izleme', $eksik, true)) {
        update_option('woocommerce_feature_order_attribution_enabled', 'no');
        update_option('vernuko_magaza_izleme_kapatildi', 1, false);
        $yapilan[] = 'WooCommerce\'in "sipariş ilişkilendirme" özelliği kapatıldı: her ziyaretçiye geliş kaynağını kaydeden çerezler artık yazılmaz.';
    }
    if (in_array('kart', $eksik, true) && ($g = vernuko_magaza_kart_gecidi()) !== null) {
        // The gateway's own call: what its settings page does on "Save", with its defaults and this title.
        try {
            $g->update_option('title_text', vernuko_magaza_kart_basligi());
            if (!vernuko_magaza_kart_ayarsiz()) {
                $yapilan[] = 'Stripe eklentisinin kart seçeneği kaydedildi: ödeme sayfasında "' . vernuko_magaza_kart_basligi() . '" başlığıyla görünür (kaydedilmeden başlığı boş çıkıyordu). Öteki ayarları eklentinin kendi varsayılanlarıdır.';
            }
        } catch (\Throwable $e) {
            // The readiness list keeps saying so.
        }
    }
    if (in_array('basliklar', $eksik, true)) {
        foreach (vernuko_magaza_ingilizce_basliklar() as $id => $turkce) {
            wp_update_post(['ID' => $id, 'post_title' => $turkce]);
        }
        $yapilan[] = 'Mağazanın İngilizce kalmış sayfa başlıkları Türkçe yapıldı (Sepet, Ödeme, Hesabım, Mağaza); adresleri değişmedi.';
    }
    return $yapilan;
}

// ------------------------------------------------------------------------------------------------ setup: products

/** "2.999,00", "2999", "399,5", "399.50" → 2999.0 …; null when it is not a price. */
function vernuko_magaza_fiyat_oku(string $metin): ?float
{
    $m = preg_replace('/[\s\x{00A0}]|TL|₺/u', '', $metin);
    if ($m === '' || $m === null || !preg_match('/^\d[\d.,]*$/', $m)) {
        return null;
    }
    if (str_contains($m, ',')) {
        $m = str_replace(',', '.', str_replace('.', '', $m)); // 2.999,00: dots group thousands
    } elseif (preg_match('/^\d{1,3}(\.\d{3})+$/', $m)) {
        $m = str_replace('.', '', $m); // 2.999
    }
    return is_numeric($m) && (float) $m > 0 ? round((float) $m, 2) : null;
}

/** Existing license products (any status but the trash): "program|days|kind" => product id. */
function vernuko_magaza_var_olanlar(): array
{
    $var = [];
    foreach (vernuko_magaza_urunler(true) as $u) {
        $var[$u['urun'] . '|' . $u['gun'] . '|' . $u['tur']] ??= $u['id'];
    }
    return $var;
}

/**
 * Creates the missing license products: for each program and period with a price, the license itself and its
 * renewal (hidden from the catalogue; it is bought with the "Yenile" button). Existing products are not touched.
 * @param array<string,array<string,string>> $fiyatlar program => period => price as typed
 * @return array{yapilan:list<string>,hata:list<string>}
 */
function vernuko_magaza_urunleri_olustur(array $fiyatlar, string $paraBirimi = ''): array
{
    $yapilan = [];
    $hata = [];
    if (!vernuko_magaza_var()) {
        return ['yapilan' => [], 'hata' => ['WooCommerce etkin değil.']];
    }
    $istenen = [];
    foreach (vernuko_urunler() as $program => $u) {
        foreach (vernuko_magaza_donemler() as $kisa => $donem) {
            $metin = trim((string) ($fiyatlar[$program][$kisa] ?? ''));
            if ($metin === '') {
                continue;
            }
            $fiyat = vernuko_magaza_fiyat_oku($metin);
            if ($fiyat === null) {
                $hata[] = sprintf('%s, %s: "%s" bir fiyat değil. Örnek: 2.999,00', $u['ad'], $donem['ad'], $metin);
                continue;
            }
            $istenen[] = [$program, $u, $donem, $fiyat];
        }
    }
    if (!$istenen) {
        return ['yapilan' => [], 'hata' => $hata ?: ['Fiyat girilmedi; ürün oluşturulmadı.']];
    }

    if ($paraBirimi !== '' && isset(vernuko_magaza_para_birimleri()[$paraBirimi]) && vernuko_magaza_bos() && get_option('woocommerce_currency') !== $paraBirimi) {
        update_option('woocommerce_currency', $paraBirimi);
        $yapilan[] = 'Mağazanın para birimi ' . $paraBirimi . ' yapıldı.';
        if ($paraBirimi === 'TRY') {
            update_option('woocommerce_currency_pos', 'right_space');
            update_option('woocommerce_price_thousand_sep', '.');
            update_option('woocommerce_price_decimal_sep', ',');
            update_option('woocommerce_price_num_decimals', 2);
        }
    }

    $var = vernuko_magaza_var_olanlar();
    $olusan = [];
    foreach ($istenen as [$program, $u, $donem, $fiyat]) {
        foreach (['new', 'renewal'] as $tur) {
            if (isset($var[$program . '|' . $donem['gun'] . '|' . $tur])) {
                continue;
            }
            try {
                $p = new WC_Product_Simple();
                $p->set_name($u['ad'] . ' – ' . $donem['ad'] . ($tur === 'renewal' ? ' yenileme' : ''));
                $p->set_status('publish');
                $p->set_catalog_visibility($tur === 'renewal' ? 'hidden' : 'visible');
                $p->set_virtual(true);
                $p->set_regular_price(wc_format_decimal($fiyat));
                $p->set_reviews_allowed(false);
                $p->set_short_description($tur === 'renewal'
                    ? sprintf('%s lisansınızı %d gün uzatır. Lisanslarım sayfasındaki "Yenile" düğmesiyle alınır.', $u['ad'], $donem['gun'])
                    : sprintf('%s lisansı: 1 bilgisayar, %d gün. Lisans anahtarı ödeme tamamlanınca e-postayla gönderilir.', $u['ad'], $donem['gun']));
                foreach (['_vernuko_license' => 'yes', '_vernuko_product' => $program, '_vernuko_kind' => $tur, '_vernuko_edition' => 'Standart', '_vernuko_devices' => 1, '_vernuko_days' => $donem['gun']] as $alan => $deger) {
                    $p->update_meta_data($alan, $deger);
                }
                if ($p->save() > 0) {
                    $olusan[] = $p->get_name();
                } else {
                    $hata[] = $p->get_name() . ' oluşturulamadı.';
                }
            } catch (\Throwable $e) {
                $hata[] = $u['ad'] . ' – ' . $donem['ad'] . ' oluşturulamadı: ' . $e->getMessage();
            }
        }
    }
    $yapilan[] = $olusan ? count($olusan) . ' ürün oluşturuldu: ' . implode(', ', $olusan) . '.' : 'Girilen fiyatların ürünleri zaten var; yeni ürün oluşturulmadı. Fiyatı değiştirmek için ürünü Ürünler listesinden düzenleyin.';
    return ['yapilan' => $yapilan, 'hata' => $hata];
}

// ------------------------------------------------------------------------------------------------ setup: readiness

/**
 * How the shop takes payment. With "Payment Plugins for Stripe WooCommerce": its keys and mode.
 * @return array{durum:string,not:string,adres:string,etiket:string}
 */
function vernuko_magaza_odeme_durumu(): array
{
    $ayarlar = admin_url('admin.php?page=wc-settings&tab=checkout');
    $acik = [];
    try {
        foreach (WC()->payment_gateways()->payment_gateways() as $g) {
            if (($g->enabled ?? 'no') === 'yes') {
                $acik[(string) $g->id] = wp_strip_all_tags((string) ($g->get_method_title() ?: $g->get_title()));
            }
        }
    } catch (\Throwable $e) {
        return ['durum' => 'uyari', 'not' => 'Ödeme yöntemleri okunamadı: ' . $e->getMessage(), 'adres' => $ayarlar, 'etiket' => 'Ödemeler'];
    }

    if (function_exists('wc_stripe_get_secret_key') && function_exists('wc_stripe_mode')) {
        $stripe = admin_url('admin.php?page=wc-settings&tab=checkout&section=stripe_api');
        try {
            $mod = (string) wc_stripe_mode();
            $anahtar = (string) wc_stripe_get_secret_key($mod) !== '' && (string) wc_stripe_get_publishable_key($mod) !== '';
        } catch (\Throwable $e) {
            return ['durum' => 'uyari', 'not' => 'Stripe eklentisinin ayarları okunamadı: ' . $e->getMessage(), 'adres' => $stripe, 'etiket' => 'Stripe ayarları'];
        }
        $kart = array_filter(array_keys($acik), static fn (string $id): bool => str_starts_with($id, 'stripe_'));
        if (!$anahtar) {
            return ['durum' => 'eksik', 'not' => 'Payment Plugins for Stripe WooCommerce kurulu ama Stripe hesabına bağlı değil (' . ($mod === 'live' ? 'canlı' : 'deneme') . ' modunun anahtarları boş). Stripe ayarlarında hesabınızı bağlayın; önce deneme modunda bir satış yapın.', 'adres' => $stripe, 'etiket' => 'Stripe ayarları'];
        }
        if (!$kart) {
            return ['durum' => 'eksik', 'not' => 'Stripe hesabı bağlı ama Stripe\'ın ödeme yöntemlerinden hiçbiri açık değil. Ödemeler sayfasında "Stripe Kredi Kartı" yöntemini etkinleştirin.', 'adres' => $ayarlar, 'etiket' => 'Ödemeler'];
        }
        if (isset($acik['stripe_cc']) && vernuko_magaza_kart_ayarsiz()) {
            return ['durum' => 'eksik', 'not' => 'Stripe eklentisinin kart seçeneği hiç kaydedilmemiş: ödeme sayfasında başlığı boş görünür. Yukarıdaki "Sayfaları oluştur ve ayarları yap" düğmesi bunu yapar; ya da kart ayarları sayfasında "Değişiklikleri kaydet"e bir kez basın.', 'adres' => admin_url('admin.php?page=wc-settings&tab=checkout&section=stripe_cc'), 'etiket' => 'Kart ayarları'];
        }
        if ($mod !== 'live') {
            return ['durum' => 'uyari', 'not' => 'Stripe deneme modunda: gerçek ödeme alınmaz, kartlardan para çekilmez. Deneme satışı başarılı olunca Stripe ayarlarında modu "Canlı" yapın.', 'adres' => $stripe, 'etiket' => 'Stripe ayarları'];
        }
        return ['durum' => 'tamam', 'not' => 'Stripe canlı modda. Açık yöntemler: ' . implode(', ', $acik) . '.', 'adres' => '', 'etiket' => ''];
    }

    if ($acik) {
        return ['durum' => 'uyari', 'not' => 'Açık ödeme yöntemleri: ' . implode(', ', $acik) . '. Kartla ödeme için "Payment Plugins for Stripe WooCommerce" eklentisi kurulu değil.', 'adres' => admin_url('plugin-install.php?s=woo-stripe-payment&tab=search&type=term'), 'etiket' => 'Eklentiyi kur'];
    }
    return ['durum' => 'eksik', 'not' => 'Açık ödeme yöntemi yok; ödeme sayfası sipariş alamaz. Eklentiler › Yeni ekle\'den "Payment Plugins for Stripe WooCommerce" eklentisini kurup Stripe hesabınıza bağlayın.', 'adres' => admin_url('plugin-install.php?s=woo-stripe-payment&tab=search&type=term'), 'etiket' => 'Eklentiyi kur'];
}

/** The shop's rows of the readiness list. $ekle(durum, ad, not, adres, etiket). */
function vernuko_magaza_hazirlik(callable $ekle): void
{
    $yeni = array_filter(vernuko_magaza_urunler(), static fn (array $u): bool => $u['tur'] === 'new');
    if (!$yeni) {
        $ekle('eksik', 'Mağaza ürünleri', 'Satışta lisans ürünü yok; fiyat fişi boş kalır. Aşağıdaki "Mağaza ürünleri" bölümünden oluşturun.');
    } else {
        $programlar = [];
        $yenilemesiz = [];
        $yenileme = [];
        foreach (vernuko_magaza_urunler() as $u) {
            if ($u['tur'] === 'renewal') {
                $yenileme[$u['urun'] . '|' . $u['gun']] = true;
            }
        }
        foreach ($yeni as $u) {
            $programlar[$u['urun']] = vernuko_urun($u['urun'])['kisa'] ?? $u['urun'];
            if (!isset($yenileme[$u['urun'] . '|' . $u['gun']])) {
                $yenilemesiz[] = $u['ad'];
            }
        }
        $ekle($yenilemesiz ? 'uyari' : 'tamam', 'Mağaza ürünleri',
            count($yeni) . ' lisans ürünü satışta (' . implode(', ', $programlar) . '), para birimi ' . get_woocommerce_currency() . '.'
                . ($yenilemesiz ? ' Şunların yenileme ürünü yok; süresi biten müşteri "Yenile" düğmesi göremez: ' . implode(', ', $yenilemesiz) . '.' : ' Her birinin yenileme ürünü var.'),
            admin_url('edit.php?post_type=product'), 'Ürünler');
    }

    $o = vernuko_magaza_odeme_durumu();
    $ekle($o['durum'], 'Ödeme (WooCommerce)', $o['not'], $o['adres'], $o['etiket']);

    $yakinda = get_option('woocommerce_coming_soon') === 'yes';
    $ekle($yakinda ? 'eksik' : 'tamam', 'Mağaza yayında',
        $yakinda ? 'Mağaza "Çok yakında" modunda: ziyaretçiler ödeme sayfası yerine "çok yakında" yazısını görür (yönetici olarak siz gerçek sayfayı görürsünüz). Satışa hazır olunca "Yayında" yapın.' : 'Mağaza sayfaları ziyaretçilere açık.',
        $yakinda ? admin_url('admin.php?page=wc-settings&tab=site-visibility') : '', 'Site görünürlüğü');

    $izleme = vernuko_magaza_izleme_acik();
    $ekle($izleme ? 'uyari' : 'tamam', 'Ziyaretçi çerezleri',
        $izleme ? 'WooCommerce\'in "sipariş ilişkilendirme" özelliği açık: her ziyaretçiye ilk sayfada geliş kaynağını kaydeden sbjs_ çerezleri yazılır. Alt bölümdeki "Bu site sizi izlemez" cümlesi ve çerez politikası buna uymaz; özelliği kapatın ya da o metinleri değiştirin.'
            : 'Satın alma başlamadan ziyaretçiye çerez yazılmıyor ("sipariş ilişkilendirme" kapalı).',
        $izleme ? admin_url('admin.php?page=wc-settings&tab=advanced&section=features') : '', 'WooCommerce › Gelişmiş › Özellikler');

    $eksik = array_intersect(vernuko_magaza_ayar_eksikleri(), ['sozlesme', 'gizlilik']);
    $ekle($eksik ? 'eksik' : 'tamam', 'Ödeme sayfasındaki sözleşme bağlantıları',
        $eksik ? 'Mağazanın "Şartlar ve koşullar" ya da gizlilik sayfası seçili değil. Yukarıdaki düğme, sayfalar oluşunca bunları bağlar.' : 'Şartlar ve gizlilik sayfaları seçili; ödeme sayfasındaki onay satırı onlara bağlanıyor.');
}
