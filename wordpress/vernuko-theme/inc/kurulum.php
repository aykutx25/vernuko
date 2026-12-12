<?php
/**
 * Site kurulumu (Görünüm › Vernuko kurulumu).
 *
 * One button creates the pages the theme links to and sets what the site needs; the seller's details are kept in one
 * place (the footer and the support page read them); a list says what is still missing before the site can sell.
 * Nothing existing is overwritten: a page, a setting or an address that is already there is left as it is.
 *
 * With WooCommerce active (inc/magaza.php) the sale goes through the shop: the plugin's own purchase page is not
 * created, the shop's license products are created from a small price form, and the list checks the shop instead.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

defined('ABSPATH') || exit;

const VERNUKO_SATICI_AYAR = 'vernuko_satici';
const VERNUKO_KURULUM_SAYFA = 'vernuko-kurulum';

/**
 * The pages the header, the footer and the purchase form link to.
 * @return array<string,array{baslik:string,sablon:string,desen:string}> address => title, template, pattern
 */
function vernuko_kurulum_sayfalar(): array
{
    $yasal = 'vernuko/yasal-satis';
    $sayfalar = [
        'indir' => ['baslik' => 'İndir', 'sablon' => 'page-sade', 'desen' => 'vernuko/indir'],
        'satin-al' => ['baslik' => 'Satın al', 'sablon' => 'page-sade', 'desen' => 'vernuko/satin-al'],
        'lisanslarim' => ['baslik' => 'Lisanslarım', 'sablon' => 'page-sade', 'desen' => 'vernuko/lisanslarim'],
        'destek' => ['baslik' => 'Destek', 'sablon' => 'page-sade', 'desen' => 'vernuko/destek'],
        'randevu' => ['baslik' => 'Vernuko Randevu', 'sablon' => 'page-genis', 'desen' => 'vernuko/urun-randevu'],
        'stok' => ['baslik' => 'Vernuko Stok', 'sablon' => 'page-genis', 'desen' => 'vernuko/urun-stok'],
        'teknik-servis' => ['baslik' => 'Vernuko Teknik Servis', 'sablon' => 'page-genis', 'desen' => 'vernuko/urun-teknik-servis'],
        'on-bilgilendirme-formu' => ['baslik' => 'Ön bilgilendirme formu', 'sablon' => 'page-sade', 'desen' => $yasal],
        'mesafeli-satis-sozlesmesi' => ['baslik' => 'Mesafeli satış sözleşmesi', 'sablon' => 'page-sade', 'desen' => $yasal],
        'kvkk-aydinlatma-metni' => ['baslik' => 'KVKK aydınlatma metni', 'sablon' => 'page-sade', 'desen' => 'vernuko/yasal-kvkk'],
        'cerez-politikasi' => ['baslik' => 'Çerez politikası', 'sablon' => 'page-sade', 'desen' => 'vernuko/yasal-cerez'],
    ];
    if (vernuko_magaza_modu()) {
        unset($sayfalar['satin-al']); // the shop's checkout page takes its place
    }
    return $sayfalar;
}

/** The legal pages: created as drafts of the text, to be written or approved by a lawyer. */
function vernuko_kurulum_yasal_sayfalar(): array
{
    return ['on-bilgilendirme-formu', 'mesafeli-satis-sozlesmesi', 'kvkk-aydinlatma-metni', 'cerez-politikasi'];
}

/**
 * What a page of the theme holds: a reference to the theme's pattern, not a copy of it. The page then follows the
 * theme: new features, a new price strip or a new design arrive with a theme update, without editing the page.
 * (Editing the page in the block editor turns the reference into the owner's own copy, as they would expect.)
 * The legal pages are the exception: their text is the seller's, so they are created as a copy to edit.
 */
function vernuko_kurulum_sayfa_icerigi(string $adres): string
{
    $s = vernuko_kurulum_sayfalar()[$adres] ?? null;
    if ($s === null) {
        return '';
    }
    $desen = WP_Block_Patterns_Registry::get_instance()->get_registered($s['desen']);
    if (!is_array($desen) || trim((string) ($desen['content'] ?? '')) === '') {
        return '';
    }
    if (in_array($adres, vernuko_kurulum_yasal_sayfalar(), true)) {
        return trim((string) $desen['content']);
    }
    return '<!-- wp:pattern {"slug":"' . $s['desen'] . '"} /-->';
}

/**
 * Pages that exist but hold an older copy of the theme's content (created by an earlier version of the theme, or
 * edited by hand). The legal pages are never listed.
 * @return array<string,WP_Post> address => page
 */
function vernuko_kurulum_eski_sayfalar(): array
{
    $eski = [];
    foreach (array_keys(vernuko_kurulum_sayfalar()) as $adres) {
        if (in_array($adres, vernuko_kurulum_yasal_sayfalar(), true)) {
            continue;
        }
        $sayfa = vernuko_kurulum_sayfa($adres);
        $guncel = vernuko_kurulum_sayfa_icerigi($adres);
        if ($sayfa === null || $guncel === '' || trim($sayfa->post_content) === $guncel) {
            continue;
        }
        // A copy that still equals the theme's pattern shows the current content; nothing to tell the owner.
        $desen = WP_Block_Patterns_Registry::get_instance()->get_registered(vernuko_kurulum_sayfalar()[$adres]['desen']);
        if (is_array($desen) && trim($sayfa->post_content) === trim((string) ($desen['content'] ?? ''))) {
            continue;
        }
        $eski[$adres] = $sayfa;
    }
    return $eski;
}

/**
 * Replaces the listed pages' content with the theme's current one. The earlier text stays in the page's revisions.
 * @return array{yapilan:list<string>,hata:list<string>}
 */
function vernuko_kurulum_sayfalari_guncelle(): array
{
    $adlar = [];
    $hata = [];
    $sayfalar = vernuko_kurulum_sayfalar();
    foreach (vernuko_kurulum_eski_sayfalar() as $adres => $sayfa) {
        $sonuc = wp_update_post(wp_slash([
            'ID' => $sayfa->ID,
            'post_content' => vernuko_kurulum_sayfa_icerigi($adres),
            'meta_input' => ['_wp_page_template' => $sayfalar[$adres]['sablon']],
        ]), true);
        if (is_wp_error($sonuc)) {
            $hata[] = sprintf('"%s" sayfası güncellenemedi: %s', $sayfa->post_title, $sonuc->get_error_message());
            continue;
        }
        $adlar[] = $sayfa->post_title;
    }
    return ['yapilan' => $adlar ? [count($adlar) . ' sayfa temanın güncel içeriğine geçirildi: ' . implode(', ', $adlar) . '. Eski hâlleri sayfaların "Revizyonlar" bölümünde duruyor.'] : [], 'hata' => $hata];
}

/** The addresses the license plugin's purchase form and "Lisanslarım" link to (its option: vernuko_sales_settings). */
function vernuko_kurulum_eklenti_adresleri(): array
{
    $adresler = [
        'terms_url' => '/on-bilgilendirme-formu/',
        'privacy_url' => '/kvkk-aydinlatma-metni/',
        'licenses_url' => '/lisanslarim/',
        'buy_url' => '/satin-al/',
    ];
    if (vernuko_magaza_modu()) {
        unset($adresler['buy_url']);
    }
    return $adresler;
}

function vernuko_kurulum_eklenti_var(): bool
{
    return class_exists('\Vernuko\License\Checkout');
}

/** A page of the list that exists (any status but the trash), or null. */
function vernuko_kurulum_sayfa(string $adres): ?WP_Post
{
    $sayfa = get_page_by_path($adres, OBJECT, 'page');
    return $sayfa instanceof WP_Post && $sayfa->post_status !== 'trash' ? $sayfa : null;
}

/**
 * What the setup button would still do. Empty when everything is in place.
 * @return array{sayfalar:list<string>,baglanti:bool,saat:bool,adresler:list<string>,magaza:list<string>}
 */
function vernuko_kurulum_eksikler(): array
{
    $sayfalar = [];
    foreach (array_keys(vernuko_kurulum_sayfalar()) as $adres) {
        if (vernuko_kurulum_sayfa($adres) === null) {
            $sayfalar[] = $adres;
        }
    }
    $adresler = [];
    if (vernuko_kurulum_eklenti_var()) {
        $ayar = (array) get_option('vernuko_sales_settings', []);
        foreach (array_keys(vernuko_kurulum_eklenti_adresleri()) as $anahtar) {
            if (trim((string) ($ayar[$anahtar] ?? '')) === '') {
                $adresler[] = $anahtar;
            }
        }
    }
    // The shop's terms and privacy pages: only what the button can set (the page is published, or is about to be created).
    $hedef = ['sozlesme' => 'on-bilgilendirme-formu', 'gizlilik' => 'kvkk-aydinlatma-metni'];
    $magaza = array_values(array_filter(vernuko_magaza_ayar_eksikleri(), static function (string $ne) use ($hedef): bool {
        if (!isset($hedef[$ne])) {
            return true;
        }
        $sayfa = vernuko_kurulum_sayfa($hedef[$ne]);
        return $sayfa === null || $sayfa->post_status === 'publish';
    }));
    return [
        'sayfalar' => $sayfalar,
        'magaza' => $magaza,
        'baglanti' => (string) get_option('permalink_structure') === '',
        // Untouched since the installation: WordPress starts at UTC. Orders and the accounting file use the site's time.
        'saat' => (string) get_option('timezone_string') === '' && (float) get_option('gmt_offset') === 0.0,
        'adresler' => $adresler,
    ];
}

function vernuko_kurulum_tamam(array $eksik): bool
{
    return !$eksik['sayfalar'] && !$eksik['baglanti'] && !$eksik['saat'] && !$eksik['adresler'] && !$eksik['magaza'];
}

/**
 * Creates what is missing. Existing pages and settings are not touched.
 * @return array{yapilan:list<string>,hata:list<string>} what was done and what could not be done, one line each
 */
function vernuko_kurulum_uygula(): array
{
    $yapilan = [];
    $hata = [];
    $eksik = vernuko_kurulum_eksikler();

    if ($eksik['baglanti']) {
        global $wp_rewrite;
        $wp_rewrite->set_permalink_structure('/%postname%/');
        $yapilan[] = 'Kalıcı bağlantılar "Yazı adı" yapıldı.';
    }
    if ($eksik['saat']) {
        update_option('timezone_string', 'Europe/Istanbul');
        $yapilan[] = 'Saat dilimi İstanbul yapıldı.';
    }

    $sayfalar = vernuko_kurulum_sayfalar();
    $olusan = [];
    foreach ($eksik['sayfalar'] as $adres) {
        $s = $sayfalar[$adres];
        $icerik = vernuko_kurulum_sayfa_icerigi($adres);
        if ($icerik === '') {
            $hata[] = sprintf('"%s" sayfası oluşturulamadı: %s deseni bulunamadı.', $s['baslik'], $s['desen']);
            continue;
        }
        $id = wp_insert_post(wp_slash([
            'post_type' => 'page',
            'post_status' => 'publish',
            'post_title' => $s['baslik'],
            'post_name' => $adres,
            'post_content' => $icerik,
            'comment_status' => 'closed',
            'ping_status' => 'closed',
            'meta_input' => ['_wp_page_template' => $s['sablon']],
        ]), true);
        if (is_wp_error($id)) {
            $hata[] = sprintf('"%s" sayfası oluşturulamadı: %s', $s['baslik'], $id->get_error_message());
            continue;
        }
        $olusan[] = $s['baslik'];
    }
    if ($olusan) {
        $yapilan[] = count($olusan) . ' sayfa oluşturuldu: ' . implode(', ', $olusan) . '.';
    }

    if ($eksik['adresler']) {
        $ayar = (array) get_option('vernuko_sales_settings', []);
        $adresler = vernuko_kurulum_eklenti_adresleri();
        $yazilan = 0;
        foreach ($eksik['adresler'] as $anahtar) {
            // Only an address whose page exists: a link to a missing page would be worse than no link.
            if (vernuko_kurulum_sayfa(trim($adresler[$anahtar], '/')) !== null) {
                $ayar[$anahtar] = home_url($adresler[$anahtar]);
                $yazilan++;
            }
        }
        if ($yazilan > 0) {
            update_option('vernuko_sales_settings', $ayar, false);
            $yapilan[] = vernuko_magaza_modu() ? 'Lisans eklentisine sayfa adresleri yazıldı (Lisanslarım, ön bilgilendirme, KVKK).' : 'Lisans eklentisine sayfa adresleri yazıldı (satın alma, Lisanslarım, ön bilgilendirme, KVKK).';
        }
    }

    if ($eksik['magaza']) {
        $yapilan = array_merge($yapilan, vernuko_magaza_ayarla());
    }

    if ($eksik['baglanti'] || $olusan) {
        // Writes .htaccess where the server uses one. The rules it stores are incomplete, though: changing the permalink
        // structure in this request dropped what other plugins registered at "init" (WooCommerce's "order-received",
        // the account pages). Emptying the stored rules makes WordPress rebuild them, complete, on the next request.
        flush_rewrite_rules();
        delete_option('rewrite_rules');
    }
    return ['yapilan' => $yapilan, 'hata' => $hata];
}

// ------------------------------------------------------------------------------------------------ seller details

/** @return array<string,array{0:string,1:string}> field => label, hint */
function vernuko_satici_alanlar(): array
{
    return [
        'unvan' => ['Ticari unvan', 'Şirketin tam adı; faturanızda yazan ad (ör. Örnek Yazılım Ltd).'],
        'adres' => ['Açık adres', 'Şirketin kayıtlı adresi, ülkesiyle birlikte.'],
        'sicil' => ['Şirket sicil numarası', 'İngiltere şirketinde Companies House numarası ve kayıt yeri (ör. 12345678, England and Wales); Türkiye\'de MERSİS numarası. Yoksa boş bırakın.'],
        'vergi' => ['Vergi numarası', 'İngiltere şirketinde VAT numarası (ör. GB 123 4567 89); Türkiye\'de vergi dairesi ve numarası. Yoksa boş bırakın.'],
        'eposta' => ['E-posta', 'Müşterilerin size yazacağı adres. Sitede herkese görünür.'],
        'telefon' => ['Telefon', 'Sitede herkese görünür.'],
    ];
}

/** @return array<string,string> every field, empty when not given */
function vernuko_satici(): array
{
    $kayit = (array) get_option(VERNUKO_SATICI_AYAR, []);
    $s = [];
    foreach (array_keys(vernuko_satici_alanlar()) as $alan) {
        $s[$alan] = is_string($kayit[$alan] ?? null) ? trim($kayit[$alan]) : '';
    }
    return $s;
}

function vernuko_satici_eposta_html(string $eposta): string
{
    return '<a href="' . esc_url('mailto:' . antispambot($eposta)) . '">' . esc_html(antispambot($eposta)) . '</a>';
}

function vernuko_satici_telefon_html(string $telefon): string
{
    $numara = preg_replace('/[^0-9+]/', '', $telefon);
    return $numara === '' ? esc_html($telefon) : '<a href="' . esc_url('tel:' . $numara) . '">' . esc_html($telefon) . '</a>';
}

/** The footer's "Satıcı" lines. Until the details are entered, the placeholders say what belongs there. */
function vernuko_satici_alt_html(): string
{
    $s = vernuko_satici();
    $satirlar = [];
    foreach ($s as $alan => $deger) {
        if ($deger === '') {
            continue;
        }
        $satirlar[] = match ($alan) {
            'eposta' => vernuko_satici_eposta_html($deger),
            'telefon' => vernuko_satici_telefon_html($deger),
            'sicil' => 'Şirket sicil no: ' . esc_html($deger),
            'vergi' => 'Vergi no: ' . esc_html($deger),
            default => esc_html($deger),
        };
    }
    return $satirlar ? implode('<br>', $satirlar) : '[Ticari unvan]<br>[Açık adres]<br>[Şirket sicil numarası]<br>[Vergi numarası]<br>[E-posta]<br>[Telefon]';
}

/** [vernuko_iletisim]: how to reach the seller (the support page). */
function vernuko_iletisim_shortcode(): string
{
    $s = vernuko_satici();
    $satirlar = [];
    if ($s['eposta'] !== '') {
        $satirlar[] = '<div><dt>E-posta</dt><dd>' . vernuko_satici_eposta_html($s['eposta']) . '</dd></div>';
    }
    if ($s['telefon'] !== '') {
        $satirlar[] = '<div><dt>Telefon</dt><dd>' . vernuko_satici_telefon_html($s['telefon']) . '</dd></div>';
    }
    if ($s['adres'] !== '') {
        $satirlar[] = '<div><dt>Adres</dt><dd>' . esc_html(trim($s['unvan'] . ', ' . $s['adres'], ', ')) . '</dd></div>';
    }
    if (!$satirlar) {
        return current_user_can('manage_options')
            ? '<p class="vk-uyari">İletişim bilgisi girilmedi; ziyaretçiler bu sayfada size nasıl ulaşacağını göremez. <a href="' . esc_url(vernuko_kurulum_adres()) . '">Vernuko kurulumu</a> sayfasında satıcı bilgilerini girin. (Bu notu yalnızca yöneticiler görür.)</p>'
            : '';
    }
    return '<dl class="vk-iletisim">' . implode('', $satirlar) . '</dl>';
}

add_action('init', static function (): void {
    add_shortcode('vernuko_iletisim', 'vernuko_iletisim_shortcode');
});

// ------------------------------------------------------------------------------------------------ readiness list

/**
 * What a site needs before it sells, each with its state.
 * @return list<array{durum:string,ad:string,not:string,adres:string,etiket:string}> durum: tamam | eksik | uyari
 */
function vernuko_kurulum_hazirlik(): array
{
    $liste = [];
    $ekle = static function (string $durum, string $ad, string $not, string $adres = '', string $etiket = '') use (&$liste): void {
        $liste[] = ['durum' => $durum, 'ad' => $ad, 'not' => $not, 'adres' => $adres, 'etiket' => $etiket];
    };
    $eklenti = vernuko_kurulum_eklenti_var();
    $eksik = vernuko_kurulum_eksikler();

    $https = wp_parse_url(home_url(), PHP_URL_SCHEME) === 'https';
    $ekle($https ? 'tamam' : 'eksik', 'Güvenli bağlantı (https)',
        $https ? 'Site adresi https ile başlıyor.' : 'Site adresi http ile başlıyor. Ödeme sağlayıcıları ve program https ister: barındırma panelinden SSL sertifikasını açın, sonra Ayarlar › Genel\'de iki adresi de https yapın.',
        $https ? '' : admin_url('options-general.php'), 'Ayarlar › Genel');

    $ekle($eksik['sayfalar'] ? 'eksik' : 'tamam', 'Sayfalar',
        $eksik['sayfalar'] ? count($eksik['sayfalar']) . ' sayfa eksik. Yukarıdaki düğme oluşturur.' : 'Menülerin bağlandığı sayfaların hepsi var.');

    $eski = vernuko_kurulum_eski_sayfalar();
    if ($eski) {
        $ekle('uyari', 'Sayfaların içeriği', 'Şu sayfalar temanın güncel içeriğini göstermiyor: ' . implode(', ', array_map(static fn (WP_Post $p): string => $p->post_title, $eski))
            . '. Yukarıdaki "Bu sayfaları güncel içeriğe geçir" düğmesi değiştirir. Sayfayı bilerek elle düzenlediyseniz bir şey yapmanız gerekmez.');
    }

    $taslak = [];
    foreach (array_keys(vernuko_kurulum_sayfalar()) as $adres) {
        $sayfa = vernuko_kurulum_sayfa($adres);
        if ($sayfa !== null && $sayfa->post_status !== 'publish') {
            $taslak[] = $sayfa->post_title;
        }
    }
    if ($taslak) {
        $ekle('eksik', 'Yayımlanmamış sayfalar', 'Şu sayfalar var ama ziyaretçiye kapalı: ' . implode(', ', $taslak) . '. Sayfalar listesinden yayımlayın.', admin_url('edit.php?post_type=page'), 'Sayfalar');
    }

    $s = vernuko_satici();
    $satici = $s['unvan'] !== '' && $s['adres'] !== '' && $s['eposta'] !== '';
    $ekle($satici ? 'tamam' : 'eksik', 'Satıcı bilgileri',
        $satici ? 'Alt bölümde ve Destek sayfasında görünüyor.' : 'En az ticari unvan, adres ve e-posta girilmeli. Aşağıdaki formu doldurun.');

    $yasal = [];
    foreach (vernuko_kurulum_yasal_sayfalar() as $adres) {
        $sayfa = vernuko_kurulum_sayfa($adres);
        if ($sayfa !== null && str_contains($sayfa->post_content, 'vk-uyari')) {
            $yasal[] = $sayfa->post_title;
        }
    }
    $ekle($yasal ? 'eksik' : ($eksik['sayfalar'] ? 'uyari' : 'tamam'), 'Yasal metinler',
        $yasal ? 'Şu sayfalar hâlâ taslak: ' . implode(', ', $yasal) . '. Metni hukuk danışmanınız yazmalı ya da onaylamalı; sonra sayfadaki sarı "Taslak" notunu silin.'
            : ($eksik['sayfalar'] ? 'Sayfalar oluşturulunca denetlenir.' : 'Sayfalarda "Taslak" notu kalmamış.'),
        $yasal ? admin_url('edit.php?post_type=page') : '', 'Sayfalar');

    if (!$eklenti) {
        $ekle('eksik', 'Vernuko Lisans eklentisi', 'Kurulu ya da etkin değil. Satın alma, Lisanslarım ve indirme bu eklentidedir: Eklentiler › Yeni ekle › Eklenti yükle ile vernuko-license.zip dosyasını yükleyip etkinleştirin.', admin_url('plugin-install.php?tab=upload'), 'Eklenti yükle');
        return vernuko_kurulum_hazirlik_son($liste);
    }
    $ekle('tamam', 'Vernuko Lisans eklentisi', 'Etkin.');

    $anahtar = \Vernuko\License\Plugin::issuer() !== null;
    $ekle($anahtar ? 'tamam' : 'eksik', 'Lisans imza anahtarları',
        $anahtar ? 'wp-config.php dosyasında tanımlı. Bir kopyasını parola yöneticinizde saklayın: kaybolursa satılmış lisanslar yenilenemez.'
            : 'Vernuko Lisans sayfasında "Anahtarları oluştur"a basın ve gösterilen üç satırı wp-config.php dosyasına yapıştırın.',
        admin_url('admin.php?page=vernuko-license'), 'Vernuko Lisans');

    if (vernuko_magaza_modu()) {
        vernuko_magaza_hazirlik($ekle);
    } else {
        $yeni = array_filter(\Vernuko\License\Checkout::plans(), static fn ($p) => $p->kind === 'new' && $p->priceKurus > 0);
        $ekle($yeni ? 'tamam' : 'eksik', 'Paketler ve fiyatlar',
            $yeni ? count($yeni) . ' "Yeni lisans" paketi tanımlı. Fiyat fişi bunları gösterir.' : 'Fiyatı olan bir "Yeni lisans" paketi yok; fiyat fişi ve satın alma sayfası boş kalır. Her program için bir "Yeni lisans" ve bir "Yenileme" paketi girin.',
            admin_url('admin.php?page=vernuko-plans'), 'Paketler ve satış');

        $saglayici = \Vernuko\License\Checkout::providers();
        // Lisans eklentisi 1.6.0 deneme modundaki sağlayıcıları kendisi söyler; eskisinde iki sabite bakılır.
        $deneme = method_exists(\Vernuko\License\Checkout::class, 'testProviders')
            ? \Vernuko\License\Checkout::testProviders()
            : array_keys(array_filter([
                'iyzico' => defined('VERNUKO_IYZICO_SANDBOX') && VERNUKO_IYZICO_SANDBOX && isset($saglayici['iyzico']),
                'PayTR' => defined('VERNUKO_PAYTR_TEST') && VERNUKO_PAYTR_TEST && isset($saglayici['paytr']),
            ]));
        $ekle(!$saglayici ? 'eksik' : ($deneme ? 'uyari' : 'tamam'), 'Ödeme (Stripe)',
            !$saglayici ? 'Ödeme ayarlı değil; satın alma formu ödeme alamaz. Stripe panelindeki gizli anahtarı (sk_ ile başlar) wp-config.php dosyasına VERNUKO_STRIPE_SECRET_KEY satırıyla yazın. Webhook adresi ve ayrıntılar "Paketler ve satış" sayfasında. (Eklenti iyzico ve PayTR ile de çalışır.)'
                : ($deneme ? implode(', ', $deneme) . ' deneme modunda: gerçek ödeme alınmaz, kartlardan para çekilmez. Yayına geçerken wp-config.php dosyasına canlı anahtarı (Stripe\'ta sk_live_ ile başlar) yazın.' : 'Ayarlı: ' . implode(', ', $saglayici) . '.'),
            admin_url('admin.php?page=vernuko-plans'), 'Paketler ve satış');
    }

    // Plugin 1.8.0 publishes the installer from its own "Sürümler" page; older plugins need the wp-config.php folder.
    $kurulum = \Vernuko\License\Checkout::installer();
    $surumler = class_exists('\\Vernuko\\License\\Releases');
    $ekle($kurulum !== null ? 'tamam' : 'eksik', 'Kurulum dosyası (indirme düğmesi)',
        $kurulum !== null ? $kurulum['name'] . ($kurulum['version'] ? ' (sürüm ' . $kurulum['version'] . ')' : '') . ' indirilebiliyor.' . ($surumler ? ' Yeni sürümü de Sürümler sayfasından yayınlarsınız.' : '')
            : ($surumler ? 'İndirme düğmesi çalışmaz: kurulum dosyası henüz yayınlanmadı. Sürümler sayfasında programın üç dosyasını yükleyip "Yayınla" düğmesine basın.'
                : 'İndirme düğmesi çalışmaz. Vernuko Lisans eklentisini 1.8.0 sürümüne güncelleyin; kurulum dosyası eklentinin Sürümler sayfasından yayınlanır.'),
        $surumler ? \Vernuko\License\Releases::pageUrl() : '', $surumler ? 'Sürümler' : '');

    return vernuko_kurulum_hazirlik_son($liste);
}

/** The rows that do not depend on the plugin, added last. */
function vernuko_kurulum_hazirlik_son(array $liste): array
{
    if ((string) get_option('blog_public') === '0') {
        $liste[] = ['durum' => 'uyari', 'ad' => 'Arama motorları', 'not' => 'Site arama motorlarına kapalı (Ayarlar › Okuma). Hazırlık sürerken böyle kalabilir; yayına alırken işareti kaldırın.', 'adres' => admin_url('options-reading.php'), 'etiket' => 'Ayarlar › Okuma'];
    }
    return $liste;
}

// ------------------------------------------------------------------------------------------------ admin page

function vernuko_kurulum_adres(): string
{
    return admin_url('themes.php?page=' . VERNUKO_KURULUM_SAYFA);
}

add_action('admin_menu', static function (): void {
    add_theme_page('Vernuko kurulumu', 'Vernuko kurulumu', 'manage_options', VERNUKO_KURULUM_SAYFA, 'vernuko_kurulum_sayfasi');
});

/** A reminder where the owner lands after activating the theme, until the pages exist. */
add_action('admin_notices', static function (): void {
    $ekran = function_exists('get_current_screen') ? get_current_screen() : null;
    if (!current_user_can('manage_options') || $ekran === null || !in_array($ekran->id, ['dashboard', 'themes'], true)) {
        return;
    }
    if (!vernuko_kurulum_eksikler()['sayfalar']) {
        return;
    }
    echo '<div class="notice notice-info"><p><strong>Vernuko teması etkin.</strong> Sitenin sayfaları henüz oluşturulmadı. <a href="' . esc_url(vernuko_kurulum_adres()) . '">Vernuko kurulumu</a> sayfasından tek düğmeyle oluşturabilirsiniz.</p></div>';
});

add_action('admin_post_vernuko_kurulum', static function (): void {
    if (!current_user_can('manage_options')) {
        wp_die('Yetkiniz yok.', 403);
    }
    check_admin_referer('vernuko_kurulum');
    $islem = sanitize_key($_POST['islem'] ?? '');
    $tamam = [];
    $hata = [];
    if ($islem === 'kur') {
        $sonuc = vernuko_kurulum_uygula();
        $hata = $sonuc['hata'];
        $tamam = $sonuc['yapilan'] ?: ($hata ? [] : ['Yapılacak bir şey yoktu; her şey yerinde.']);
    } elseif ($islem === 'sayfalar') {
        $sonuc = vernuko_kurulum_sayfalari_guncelle();
        $hata = $sonuc['hata'];
        $tamam = $sonuc['yapilan'] ?: ($hata ? [] : ['Sayfaların hepsi zaten temanın güncel içeriğini kullanıyor.']);
    } elseif ($islem === 'satici') {
        $yeni = [];
        $gelen = is_array($_POST['satici'] ?? null) ? $_POST['satici'] : [];
        foreach (array_keys(vernuko_satici_alanlar()) as $alan) {
            $deger = sanitize_text_field(wp_unslash((string) ($gelen[$alan] ?? '')));
            if ($alan === 'eposta' && $deger !== '' && !is_email($deger)) {
                $hata[] = 'E-posta adresi geçerli görünmüyor, eski değer korundu: ' . $deger;
                $deger = vernuko_satici()['eposta'];
            }
            $yeni[$alan] = $deger;
        }
        update_option(VERNUKO_SATICI_AYAR, $yeni, true);
        $tamam[] = $hata ? 'Diğer satıcı bilgileri kaydedildi.' : 'Satıcı bilgileri kaydedildi.';
    } elseif ($islem === 'urunler') {
        $gelen = is_array($_POST['fiyat'] ?? null) ? wp_unslash($_POST['fiyat']) : [];
        $fiyatlar = [];
        foreach ($gelen as $program => $donemler) {
            foreach (is_array($donemler) ? $donemler : [] as $donem => $metin) {
                $fiyatlar[sanitize_key((string) $program)][sanitize_key((string) $donem)] = sanitize_text_field((string) $metin);
            }
        }
        $sonuc = vernuko_magaza_urunleri_olustur($fiyatlar, strtoupper(sanitize_key((string) ($_POST['para_birimi'] ?? ''))));
        $hata = $sonuc['hata'];
        $tamam = $sonuc['yapilan'];
    } elseif ($islem === 'eposta') {
        $kime = wp_get_current_user()->user_email;
        $gitti = wp_mail($kime, 'Vernuko: deneme e-postası', "Bu e-posta sitenizden gönderildi.\n\nBunu okuyorsanız site e-posta gönderebiliyor: lisans anahtarları ve Lisanslarım giriş bağlantıları da müşterilere ulaşır.\n\n" . home_url('/'));
        if ($gitti) {
            $tamam[] = 'Deneme e-postası ' . $kime . ' adresine gönderilmek üzere sunucuya verildi. Gelen kutunuza ve gereksiz (spam) klasörüne bakın; birkaç dakika içinde gelmezse barındırma firmanızdan SMTP ayarını isteyin.';
        } else {
            $hata[] = 'Deneme e-postası gönderilemedi: sunucu e-postayı kabul etmedi. Lisans anahtarları müşteriye e-postayla gittiği için bu çözülmeden satış yapmayın; barındırma firmanızdan SMTP ayarını isteyin.';
        }
    }
    set_transient('vernuko_kurulum_mesaj_' . get_current_user_id(), ['tamam' => $tamam, 'hata' => $hata], 60);
    wp_safe_redirect(vernuko_kurulum_adres());
    exit;
});

function vernuko_kurulum_form_bas(string $islem): string
{
    return '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">' . wp_nonce_field('vernuko_kurulum', '_wpnonce', true, false)
        . '<input type="hidden" name="action" value="vernuko_kurulum"><input type="hidden" name="islem" value="' . esc_attr($islem) . '">';
}

function vernuko_kurulum_sayfasi(): void
{
    if (!current_user_can('manage_options')) {
        wp_die('Yetkiniz yok.', 403);
    }
    $eksik = vernuko_kurulum_eksikler();
    echo '<div class="wrap vk-kurulum"><h1>Vernuko kurulumu</h1>';
    echo '<style>.vk-kurulum .card{max-width:960px;padding:1px 20px 16px;margin-top:16px}.vk-kurulum td,.vk-kurulum th{vertical-align:top}.vk-kurulum .vk-durum{white-space:nowrap;font-weight:600}.vk-kurulum .vk-tamam{color:#1a7f37}.vk-kurulum .vk-eksik{color:#b32d2e}.vk-kurulum .vk-uyari{color:#996800}.vk-kurulum ul.vk-yap{list-style:disc;padding-left:1.4em}</style>';

    $anahtar = 'vernuko_kurulum_mesaj_' . get_current_user_id();
    $mesajlar = get_transient($anahtar);
    if (is_array($mesajlar)) {
        delete_transient($anahtar);
        foreach (['hata' => 'notice-error', 'tamam' => 'notice-success'] as $tur => $sinif) {
            if (!empty($mesajlar[$tur]) && is_array($mesajlar[$tur])) {
                echo '<div class="notice ' . $sinif . '"><p>' . implode('<br>', array_map('esc_html', $mesajlar[$tur])) . '</p></div>';
            }
        }
    }

    // 1. Pages and settings.
    echo '<div class="card"><h2>1. Sayfalar ve ayarlar</h2>';
    if (vernuko_magaza_modu()) {
        echo '<p>Satış <strong>WooCommerce</strong> üzerinden: fiyat fişindeki düğme mağazanın ödeme sayfasını açar, ödemeyi mağazanın ödeme yöntemi alır, lisans anahtarını Vernuko Lisans eklentisi oluşturup e-postayla gönderir.</p>';
    } else {
        echo '<div class="notice notice-warning inline"><p><strong>WooCommerce etkin değil.</strong> Satışı WooCommerce ve Stripe ile yapacaksanız sayfaları oluşturmadan önce Eklentiler › Yeni ekle\'den <a href="' . esc_url(admin_url('plugin-install.php?s=woocommerce&tab=search&type=term')) . '">WooCommerce</a> ve <a href="' . esc_url(admin_url('plugin-install.php?s=woo-stripe-payment&tab=search&type=term')) . '">Payment Plugins for Stripe WooCommerce</a> eklentilerini kurup etkinleştirin. WooCommerce olmadan site, lisans eklentisinin kendi satın alma sayfasını kullanır.</p></div>';
    }
    if (vernuko_kurulum_tamam($eksik)) {
        echo '<p><span class="vk-durum vk-tamam">✓ Hazır.</span> Sayfaların hepsi var, ayarlar yerinde.</p>';
    } else {
        echo '<p>Düğme şunları yapar. Var olan bir sayfaya ya da ayara dokunmaz.</p><ul class="vk-yap">';
        if ($eksik['sayfalar']) {
            $sayfalar = vernuko_kurulum_sayfalar();
            echo '<li>' . count($eksik['sayfalar']) . ' sayfayı oluşturur: ' . esc_html(implode(', ', array_map(static fn ($a) => $sayfalar[$a]['baslik'], $eksik['sayfalar']))) . '.</li>';
        }
        if ($eksik['baglanti']) {
            echo '<li>Kalıcı bağlantıları "Yazı adı" yapar (adresler <code>/indir/</code> gibi olur; lisans eklentisi bunu ister).</li>';
        }
        if ($eksik['saat']) {
            echo '<li>Saat dilimini İstanbul yapar (şu an UTC; siparişlerin ve muhasebe dosyasının tarihleri buna göre yazılır).</li>';
        }
        if ($eksik['adresler']) {
            echo '<li>Lisans eklentisine ' . (vernuko_magaza_modu() ? '' : 'satın alma, ') . 'Lisanslarım, ön bilgilendirme ve KVKK sayfalarının adreslerini yazar.</li>';
        }
        if (array_intersect($eksik['magaza'], ['sozlesme', 'gizlilik'])) {
            echo '<li>Mağazanın "Şartlar ve koşullar" sayfasını Ön bilgilendirme formu, gizlilik sayfasını KVKK aydınlatma metni yapar (ödeme sayfasındaki onay satırı bunlara bağlanır).</li>';
        }
        if (in_array('izleme', $eksik['magaza'], true)) {
            echo '<li>WooCommerce\'in "sipariş ilişkilendirme" özelliğini kapatır. Açıkken her ziyaretçiye, ilk sayfada, nereden geldiğini kaydeden çerezler yazılır; site ise "sizi izlemez" diyor. (Siparişlerde "kaynak" sütunu boş kalır; isterseniz WooCommerce › Ayarlar › Gelişmiş › Özellikler\'den yeniden açarsınız.)</li>';
        }
        if (in_array('kart', $eksik['magaza'], true)) {
            echo '<li>Stripe eklentisinin kart seçeneğini "' . esc_html(vernuko_magaza_kart_basligi()) . '" başlığıyla kaydeder. Eklentinin kart ayarları bir kez kaydedilmeden ödeme sayfasında seçeneğin başlığı boş görünür; öteki ayarlar eklentinin kendi varsayılanlarıdır.</li>';
        }
        if (in_array('basliklar', $eksik['magaza'], true)) {
            echo '<li>Mağazanın İngilizce kalmış sayfa başlıklarını Türkçe yapar: ' . esc_html(implode(', ', vernuko_magaza_ingilizce_basliklar())) . '. Adresleri değişmez.</li>';
        }
        echo '</ul>' . vernuko_kurulum_form_bas('kur') . '<p><button class="button button-primary button-hero">Sayfaları oluştur ve ayarları yap</button></p></form>';
        if (!vernuko_kurulum_eklenti_var()) {
            echo '<p class="description">Vernuko Lisans eklentisi etkin değil. Eklentiyi etkinleştirdikten sonra bu düğmeye bir kez daha basın: sayfa adresleri o zaman eklentiye yazılır.</p>';
        }
    }
    echo '<table class="widefat striped" style="margin-top:12px"><thead><tr><th>Sayfa</th><th>Adres</th><th>Durum</th></tr></thead><tbody>';
    foreach (vernuko_kurulum_sayfalar() as $adres => $s) {
        $sayfa = vernuko_kurulum_sayfa($adres);
        $durum = $sayfa === null ? '<span class="vk-eksik">Yok</span>'
            : ($sayfa->post_status === 'publish' ? '<span class="vk-tamam">Yayında</span> · <a href="' . esc_url((string) get_permalink($sayfa)) . '" target="_blank">Gör</a> · <a href="' . esc_url((string) get_edit_post_link($sayfa->ID)) . '">Düzenle</a>'
                : '<span class="vk-uyari">Yayımlanmamış</span> · <a href="' . esc_url((string) get_edit_post_link($sayfa->ID)) . '">Düzenle</a>');
        echo '<tr><td>' . esc_html($s['baslik']) . '</td><td><code>/' . esc_html($adres) . '/</code></td><td>' . $durum . '</td></tr>';
    }
    echo '</tbody></table><p class="description">Ana sayfa için ayrı bir sayfa gerekmez; tema kendi şablonuyla gösterir.</p>';
    $eski = vernuko_kurulum_eski_sayfalar();
    if ($eski) {
        echo '<div class="notice notice-warning inline" style="margin-top:16px"><p><strong>Şu sayfalar temanın güncel içeriğini göstermiyor:</strong> '
            . esc_html(implode(', ', array_map(static fn (WP_Post $p): string => $p->post_title, $eski))) . '.</p>'
            . '<p>Bu sayfalar temanın eski bir sürümüyle oluşturulmuş ya da elle düzenlenmiş. Düğme, içeriklerini temanın bugünkü içeriğiyle değiştirir; bundan sonra tema güncellendikçe kendiliğinden yenilenirler. '
            . 'Sayfada elle yaptığınız değişiklik varsa kaybolur; eski hâli sayfanın "Revizyonlar" bölümünden geri alınabilir. Yasal sayfalara dokunulmaz.</p>'
            . vernuko_kurulum_form_bas('sayfalar') . '<p><button class="button button-primary">Bu sayfaları güncel içeriğe geçir</button></p></form></div>';
    }
    echo '</div>';

    // 2. Seller details.
    $s = vernuko_satici();
    echo '<div class="card"><h2>2. Satıcı bilgileri</h2><p>Sitenin alt bölümünde ve Destek sayfasında görünür. Boş bıraktığınız satır gösterilmez.</p>';
    $alt = function_exists('get_block_template') ? get_block_template(get_stylesheet() . '//footer', 'wp_template_part') : null;
    if ($alt !== null && ($alt->source ?? '') === 'custom') {
        echo '<div class="notice notice-warning inline"><p>Alt bölümü Görünüm › Düzenleyici\'de değiştirmişsiniz; orada yazan metin geçerlidir ve bu form alt bölümü değiştirmez (Destek sayfası yine buradan okur).</p></div>';
    }
    echo vernuko_kurulum_form_bas('satici') . '<table class="form-table" role="presentation"><tbody>';
    foreach (vernuko_satici_alanlar() as $alan => [$etiket, $ipucu]) {
        echo '<tr><th scope="row"><label for="vk-satici-' . esc_attr($alan) . '">' . esc_html($etiket) . '</label></th><td><input class="regular-text" id="vk-satici-' . esc_attr($alan) . '" name="satici[' . esc_attr($alan) . ']" type="' . ($alan === 'eposta' ? 'email' : 'text') . '" value="' . esc_attr($s[$alan]) . '">'
            . ($ipucu !== '' ? '<p class="description">' . esc_html($ipucu) . '</p>' : '') . '</td></tr>';
    }
    echo '</tbody></table><p><button class="button button-primary">Satıcı bilgilerini kaydet</button></p></form></div>';

    // 3. The shop's products.
    $no = 3;
    if (vernuko_magaza_modu()) {
        vernuko_kurulum_urun_karti($no++);
    }

    // Readiness.
    $isaret = ['tamam' => '✓ Tamam', 'eksik' => '✗ Eksik', 'uyari' => '! Dikkat'];
    echo '<div class="card"><h2>' . $no . '. Satışa hazır mı?</h2><p>Site, aşağıdakilerin hepsi "Tamam" olunca satış yapabilir.</p><table class="widefat striped"><tbody>';
    foreach (vernuko_kurulum_hazirlik() as $satir) {
        echo '<tr><td class="vk-durum vk-' . esc_attr($satir['durum']) . '">' . esc_html($isaret[$satir['durum']]) . '</td><td><strong>' . esc_html($satir['ad']) . '</strong><br>' . esc_html($satir['not'])
            . ($satir['adres'] !== '' ? ' <a href="' . esc_url($satir['adres']) . '">' . esc_html($satir['etiket']) . ' →</a>' : '') . '</td></tr>';
    }
    echo '</tbody></table>';
    echo '<h3>E-posta gidiyor mu?</h3><p>Lisans anahtarı ve Lisanslarım giriş bağlantısı müşteriye e-postayla gider. Düğme, <strong>' . esc_html(wp_get_current_user()->user_email) . '</strong> adresine bir deneme e-postası gönderir.</p>'
        . vernuko_kurulum_form_bas('eposta') . '<p><button class="button">Deneme e-postası gönder</button></p></form>';
    echo '<p class="description">Bu liste şunlara bakmaz: kurulum dosyasının kod imzası, e-postanın gerçekten ulaşıp ulaşmadığı, ödeme sağlayıcısıyla yapılan deneme ödemesi. Yayından önce kendinize bir deneme satışı yapın.</p></div></div>';
}

/** The setup page's card for the shop's license products: what exists, and a price form for what is missing. */
function vernuko_kurulum_urun_karti(int $no): void
{
    $urunler = vernuko_magaza_urunler(true);
    $var = vernuko_magaza_var_olanlar();
    $bos = vernuko_magaza_bos();
    $birim = (string) get_option('woocommerce_currency');
    echo '<div class="card"><h2>' . $no . '. Mağaza ürünleri</h2><p>Her lisans bir WooCommerce ürünüdür. Fiyatını yazdığınız her program ve süre için iki ürün oluşturulur: lisansın kendisi ve yenilemesi (yenileme ürünü mağazada listelenmez; müşteri onu Lisanslarım sayfasındaki "Yenile" düğmesiyle alır). Var olan ürünlere dokunulmaz.</p>';

    if ($urunler) {
        $durumlar = ['publish' => 'Satışta', 'draft' => 'Taslak', 'pending' => 'İncelemede', 'private' => 'Özel', 'future' => 'Zamanlanmış'];
        echo '<table class="widefat striped"><thead><tr><th>Ürün</th><th>Program</th><th>Tür</th><th>Süre</th><th>Fiyat</th><th>Durum</th></tr></thead><tbody>';
        foreach ($urunler as $u) {
            echo '<tr><td><a href="' . esc_url((string) get_edit_post_link($u['id'])) . '">' . esc_html($u['ad']) . '</a></td><td>' . esc_html(vernuko_urun($u['urun'])['kisa'] ?? $u['urun']) . '</td><td>' . ($u['tur'] === 'renewal' ? 'Yenileme' : 'Yeni lisans')
                . '</td><td>' . (int) $u['gun'] . ' gün</td><td>' . ($u['fiyat'] > 0 ? esc_html(vernuko_magaza_fiyat_metni($u['fiyat'])) : '<span class="vk-eksik">Fiyat yok</span>') . '</td><td>' . esc_html($durumlar[$u['durum']] ?? $u['durum']) . '</td></tr>';
        }
        echo '</tbody></table>';
    }

    $satirlar = '';
    foreach (vernuko_urunler() as $program => $u) {
        $hucreler = '';
        $eksikVar = false;
        foreach (vernuko_magaza_donemler() as $kisa => $donem) {
            $tam = isset($var[$program . '|' . $donem['gun'] . '|new'], $var[$program . '|' . $donem['gun'] . '|renewal']);
            $eksikVar = $eksikVar || !$tam;
            $hucreler .= '<td>' . ($tam ? '<span class="vk-tamam">✓ Var</span>'
                : '<input type="text" inputmode="decimal" class="small-text" style="width:8em" name="fiyat[' . esc_attr($program) . '][' . esc_attr($kisa) . ']" value="' . esc_attr($urunler ? '' : $donem['varsayilan']) . '" placeholder="' . esc_attr($donem['varsayilan']) . '" aria-label="' . esc_attr($u['ad'] . ', ' . $donem['ad'] . ' fiyat') . '">') . '</td>';
        }
        if ($eksikVar) {
            $satirlar .= '<tr><th scope="row">' . esc_html($u['ad']) . '</th>' . $hucreler . '</tr>';
        }
    }
    if ($satirlar === '') {
        echo '<p><span class="vk-durum vk-tamam">✓ Hazır.</span> Üç programın yıllık ve aylık ürünleri var. Fiyat değiştirmek ya da bir ürünü satıştan kaldırmak için <a href="' . esc_url(admin_url('edit.php?post_type=product')) . '">Ürünler</a> listesini kullanın.</p></div>';
        return;
    }
    // The suggested prices are filled in only the first time: a box the owner emptied then is not offered filled again.
    echo '<h3>Eksik ürünleri oluştur</h3><p>' . ($urunler ? 'Satmak istediğiniz programın ve sürenin fiyatını yazın; boş kutu için ürün oluşturulmaz.' : 'Satmayacağınız programın ya da sürenin kutusunu boşaltın.') . ' Fiyatlar KDV dahil yazılır; sonradan Ürünler listesinden değiştirilebilir.</p>' . vernuko_kurulum_form_bas('urunler');
    if ($bos) {
        echo '<p><label>Para birimi <select name="para_birimi">';
        foreach (vernuko_magaza_para_birimleri() as $kod => $ad) {
            echo '<option value="' . esc_attr($kod) . '"' . selected($kod, 'TRY', false) . '>' . esc_html($ad) . '</option>';
        }
        echo '</select></label> <span class="description">Mağazada henüz ürün ve sipariş yok; para birimi buradan seçilir (şu an ' . esc_html($birim) . ').</span></p>';
    } else {
        echo '<p>Para birimi: <strong>' . esc_html($birim) . '</strong> <span class="description">(mağazanın ayarı; WooCommerce › Ayarlar › Genel\'den değişir)</span></p>';
    }
    echo '<table class="widefat" style="max-width:560px"><thead><tr><th>Program</th>';
    foreach (vernuko_magaza_donemler() as $donem) {
        echo '<th>' . esc_html($donem['ad']) . ' (' . (int) $donem['gun'] . ' gün)</th>';
    }
    echo '</tr></thead><tbody>' . $satirlar . '</tbody></table><p><button class="button button-primary">Ürünleri oluştur</button></p></form></div>';
}
