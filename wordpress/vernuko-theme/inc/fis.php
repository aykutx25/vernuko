<?php
/**
 * [vernuko_fis urun="vernuko-stok"] / vernuko/fis — prices as a till receipt: one program's plans, itemised, with the
 * costs other programs add on (setup, per user, commission) listed at 0. Picking a plan updates the receipt and the
 * buy button. Without urun: Vernuko Randevu.
 *
 * Where the plans come from: with WooCommerce active, the shop's license products (the button opens the shop's
 * checkout with that product, inc/magaza.php); otherwise the Vernuko Lisans plugin's plans (Paketler ve satış; the
 * button opens the plugin's purchase page).
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

defined('ABSPATH') || exit;

function vernuko_tl(int $kurus): string
{
    return number_format($kurus / 100, 2, ',', '.') . ' TL';
}

/**
 * One program's plans. price: the text to print; href: where "buy" goes ('' when there is nowhere yet).
 * @return array{plans: list<array{id:string,name:string,price:string,devices:int,days:int,edition:string,amount:float,href:string}>, zero: string, shop: bool}
 */
function vernuko_fis_verisi(string $urun = VERNUKO_RANDEVU): array
{
    if (vernuko_magaza_modu()) {
        $plans = [];
        foreach (vernuko_magaza_urunler() as $u) {
            if ($u['tur'] !== 'new' || $u['urun'] !== $urun) {
                continue; // renewals are bought from Lisanslarım; other programs have their own receipt
            }
            $plans[] = ['id' => (string) $u['id'], 'name' => vernuko_magaza_kisa_ad($u['ad'], $urun), 'price' => vernuko_magaza_fiyat_metni($u['fiyat']),
                'devices' => $u['cihaz'], 'days' => $u['gun'], 'edition' => $u['paket'], 'amount' => (float) $u['fiyat'], 'href' => vernuko_magaza_al_adresi($u['id'])];
        }
        return ['plans' => $plans, 'zero' => vernuko_magaza_fiyat_metni(0.0), 'shop' => true];
    }
    if (!class_exists('\Vernuko\License\Checkout')) {
        return ['plans' => [], 'zero' => vernuko_tl(0), 'shop' => false];
    }
    $buy = (string) (\Vernuko\License\Checkout::settings()['buy_url'] ?? '');
    $plans = [];
    foreach (\Vernuko\License\Checkout::plans() as $p) {
        if ($p->kind !== 'new' || $p->priceKurus <= 0 || ($p->product ?? VERNUKO_RANDEVU) !== $urun) {
            continue;
        }
        $plans[] = ['id' => $p->id, 'name' => $p->name, 'price' => vernuko_tl($p->priceKurus), 'devices' => $p->devices, 'days' => $p->days, 'edition' => $p->edition, 'amount' => $p->priceKurus / 100,
            'href' => $buy !== '' ? add_query_arg('paket', $p->id, $buy) : ''];
    }
    return ['plans' => $plans, 'zero' => vernuko_tl(0), 'shop' => false];
}

function vernuko_sure_metni(int $days): string
{
    // A no-break space keeps "1 yıl" together on a narrow receipt.
    if ($days % 365 === 0) {
        return ($days / 365) . "\u{00A0}yıl";
    }
    if ($days % 30 === 0) {
        return ($days / 30) . "\u{00A0}ay";
    }
    return $days . "\u{00A0}gün";
}

/** [vernuko_fis urun="…"] */
function vernuko_fis_shortcode($atts = []): string
{
    $atts = shortcode_atts(['urun' => VERNUKO_RANDEVU], is_array($atts) ? $atts : [], 'vernuko_fis');
    $urun = vernuko_urun((string) $atts['urun']) !== null ? (string) $atts['urun'] : VERNUKO_RANDEVU;
    $u = vernuko_urun($urun);
    $v = vernuko_fis_verisi($urun);
    if (!$v['plans']) {
        if (!current_user_can('manage_options')) {
            return '<p>' . esc_html($u['ad']) . ' henüz satışta değil.</p>';
        }
        return $v['shop']
            ? '<p class="vk-uyari">' . esc_html($u['ad']) . ' fiyatları burada görünecek: <a href="' . esc_url(vernuko_kurulum_adres()) . '">Vernuko kurulumu</a> sayfasındaki "Mağaza ürünleri" bölümünden lisans ürünlerini oluşturun. (Bu notu yalnızca yöneticiler görür.)</p>'
            : '<p class="vk-uyari">' . esc_html($u['ad']) . ' fiyatları burada görünecek: Vernuko Lisans eklentisini etkinleştirip <em>Paketler ve satış</em> sayfasında programı "' . esc_html($u['ad']) . '" olan en az bir "Yeni lisans" paketi tanımlayın.</p>';
    }

    $first = $v['plans'][0];
    $secenekler = '';
    foreach ($v['plans'] as $i => $p) {
        $secenekler .= '<label class="vk-fis__secenek"><input type="radio" name="vk-paket-' . esc_attr($urun) . '" value="' . esc_attr($p['id']) . '"' . ($i === 0 ? ' checked' : '')
            . ' data-ad="' . esc_attr($p['name']) . '" data-fiyat="' . esc_attr($p['price']) . '" data-sure="' . esc_attr(vernuko_sure_metni($p['days'])) . '"'
            . ' data-cihaz="' . (int) $p['devices'] . '" data-href="' . esc_url($p['href']) . '">'
            . '<span class="vk-fis__secenek-ad">' . esc_html($p['name']) . '</span>'
            . '<span class="vk-fis__secenek-ayrinti">' . esc_html($p['price']) . ', ' . (int) $p['devices'] . ' bilgisayar, ' . esc_html(vernuko_sure_metni($p['days'])) . '</span>'
            . '</label>';
    }

    $buy = $first['href'];
    $sifir = esc_html($v['zero']);
    wp_enqueue_script('vernuko-fis');

    return '<div class="vk-fis" data-vk-fis>'
        . (count($v['plans']) > 1 ? '<fieldset class="vk-fis__secim"><legend>Paket seçin</legend>' . $secenekler . '</fieldset>' : '')
        . '<div class="vk-fis__kagit">'
        . '<p class="vk-fis__ust"><span>' . esc_html($u['ad']) . '</span><span>Fiyat dökümü</span></p>'
        . '<dl class="vk-fis__kalemler">'
        . '<div><dt>Lisans: <span data-fis="ad">' . esc_html($first['name']) . '</span>, <span data-fis="sure">' . esc_html(vernuko_sure_metni($first['days'])) . '</span></dt><dd data-fis="fiyat">' . esc_html($first['price']) . '</dd></div>'
        . '<div><dt>Bilgisayar sayısı</dt><dd data-fis="cihaz">' . (int) $first['devices'] . '</dd></div>'
        . '<div><dt>Kurulum ve ilk ayar</dt><dd>' . $sifir . '</dd></div>'
        . '<div><dt>Kullanıcı başına ücret</dt><dd>' . $sifir . '</dd></div>'
        . '<div><dt>' . esc_html($u['fis']['komisyon']) . '</dt><dd>' . $sifir . '</dd></div>'
        . '<div><dt>' . esc_html($u['fis']['sinir']) . '</dt><dd>yok</dd></div>'
        . '<div><dt>SMS, WhatsApp</dt><dd>kendi hesabınızdan</dd></div>'
        . '</dl>'
        . '<p class="vk-fis__toplam"><span>Toplam, KDV dahil</span><strong data-fis="fiyat">' . esc_html($first['price']) . '</strong></p>'
        . '</div>'
        . ($buy !== ''
            ? '<p class="vk-fis__dugme"><a class="wp-element-button" data-fis="href" rel="nofollow" href="' . esc_url($buy) . '">Bu paketi satın al</a></p>'
            : (current_user_can('manage_options') ? '<p class="vk-uyari">Satın al düğmesi için eklentinin <em>Paketler ve satış</em> sayfasına "Satın alma sayfası" adresini girin.</p>' : ''))
        . '</div>';
}
