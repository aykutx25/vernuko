<?php
/**
 * Kendi satış sistemi (WooCommerce gerekmez): satın alma sayfası, Stripe/iyzico/PayTR dönüşleri, e-postalar,
 * "Lisanslarım" (e-posta bağlantısıyla giriş), dış satış bağlantısı ve yönetici ekranı (Siparişler, Paketler).
 *
 * wp-config.php sabitleri (yalnızca kullandığınız sağlayıcınınkiler):
 *   VERNUKO_STRIPE_SECRET_KEY (sk_… ya da rk_…), VERNUKO_STRIPE_WEBHOOK_SECRET (whsec_…, isteğe bağlı)
 *   VERNUKO_IYZICO_API_KEY, VERNUKO_IYZICO_SECRET_KEY, VERNUKO_IYZICO_SANDBOX (true/false)
 *   VERNUKO_PAYTR_MERCHANT_ID, VERNUKO_PAYTR_MERCHANT_KEY, VERNUKO_PAYTR_MERCHANT_SALT, VERNUKO_PAYTR_TEST (true/false)
 *   VERNUKO_LICENSE_SALES_SECRET  (dış satış sistemi için, en az 32 karakter)
 * Boş ya da örnek satırdan kalma ("...", "your-api-key") anahtarlı sağlayıcı kapalı sayılır (Payments.php, Configured).
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

namespace Vernuko\License;

final class WpHttp implements Http
{
    public function post(string $url, array $headers, string|array $body): array
    {
        $r = wp_remote_post($url, ['headers' => $headers, 'body' => $body, 'timeout' => 30]);
        if (is_wp_error($r)) {
            return [0, ''];
        }
        return [(int) wp_remote_retrieve_response_code($r), (string) wp_remote_retrieve_body($r)];
    }

    public function get(string $url, array $headers): array
    {
        $r = wp_remote_get($url, ['headers' => $headers, 'timeout' => 30]);
        if (is_wp_error($r)) {
            return [0, ''];
        }
        return [(int) wp_remote_retrieve_response_code($r), (string) wp_remote_retrieve_body($r)];
    }
}

final class Checkout
{
    private const OPT_PLANS = 'vernuko_plans';
    private const OPT_SETTINGS = 'vernuko_sales_settings';
    private const COOKIE_ORDERS = 'vk_orders';
    private const COOKIE_SESSION = 'vk_session';
    /** The daily WP-Cron job: see housekeeping(). */
    public const CRON_HOOK = 'vernuko_license_housekeeping';

    public static function boot(): void
    {
        add_action('init', [self::class, 'schedule']);
        add_action(self::CRON_HOOK, [self::class, 'housekeeping']);
        add_shortcode('vernuko_satin_al', [self::class, 'checkoutShortcode']);
        add_shortcode('vernuko_lisanslarim', [self::class, 'licensesShortcode']);
        add_shortcode('vernuko_indir', [self::class, 'downloadShortcode']);
        add_action('template_redirect', [self::class, 'noCache'], 0);
        add_action('template_redirect', [self::class, 'handlePost']);
        add_action('rest_api_init', [self::class, 'routes']);
        add_action('admin_menu', [self::class, 'adminMenu'], 20);
        add_action('admin_post_vernuko_sales', [self::class, 'adminAction']);
    }

    // ------------------------------------------------------------ configuration

    /** @return array<string,Plan> */
    public static function plans(): array
    {
        $out = [];
        foreach ((array) get_option(self::OPT_PLANS, []) as $id => $a) {
            if (is_array($a)) {
                $out[(string) $id] = Plan::fromArray((string) $id, $a);
            }
        }
        return $out;
    }

    public static function settings(): array
    {
        return wp_parse_args((array) get_option(self::OPT_SETTINGS, []), ['terms_url' => '', 'privacy_url' => '', 'licenses_url' => '', 'renew_url' => '', 'buy_url' => '']);
    }

    /** @return array<string,string> provider key => label, only the configured ones */
    public static function providers(): array
    {
        $p = [];
        if (self::stripe() !== null) {
            $p['stripe'] = 'Kredi/banka kartı (Stripe)';
        }
        if (self::iyzico() !== null) {
            $p['iyzico'] = 'Kredi/banka kartı (iyzico)';
        }
        if (self::paytr() !== null) {
            $p['paytr'] = 'Kredi/banka kartı (PayTR)';
        }
        return $p;
    }

    /** @return string[] names of the configured providers that run in test mode: their payments are not real */
    public static function testProviders(): array
    {
        return array_keys(array_filter([
            'Stripe' => self::stripe()?->testMode() === true,
            'iyzico' => self::iyzico() !== null && defined('VERNUKO_IYZICO_SANDBOX') && VERNUKO_IYZICO_SANDBOX,
            'PayTR' => self::paytr() !== null && defined('VERNUKO_PAYTR_TEST') && VERNUKO_PAYTR_TEST,
        ]));
    }

    /** A wp-config constant, or null when it is not defined. */
    private static function setting(string $name): mixed
    {
        return defined($name) ? constant($name) : null;
    }

    private static function stripe(): ?Stripe
    {
        return Stripe::fromSettings(new WpHttp(), self::setting('VERNUKO_STRIPE_SECRET_KEY'), self::setting('VERNUKO_STRIPE_WEBHOOK_SECRET'),
            defined('VERNUKO_STRIPE_BASE_URL') ? (string) VERNUKO_STRIPE_BASE_URL : Stripe::API); // override only for tests
    }

    private static function iyzico(): ?Iyzico
    {
        $base = defined('VERNUKO_IYZICO_BASE_URL') ? (string) VERNUKO_IYZICO_BASE_URL : (defined('VERNUKO_IYZICO_SANDBOX') && VERNUKO_IYZICO_SANDBOX ? Iyzico::SANDBOX : Iyzico::LIVE);
        return Iyzico::fromSettings(new WpHttp(), self::setting('VERNUKO_IYZICO_API_KEY'), self::setting('VERNUKO_IYZICO_SECRET_KEY'), $base);
    }

    private static function paytr(): ?Paytr
    {
        return Paytr::fromSettings(new WpHttp(), self::setting('VERNUKO_PAYTR_MERCHANT_ID'), self::setting('VERNUKO_PAYTR_MERCHANT_KEY'), self::setting('VERNUKO_PAYTR_MERCHANT_SALT'),
            defined('VERNUKO_PAYTR_TEST') && VERNUKO_PAYTR_TEST, defined('VERNUKO_PAYTR_TOKEN_URL') ? (string) VERNUKO_PAYTR_TOKEN_URL : Paytr::TOKEN_URL); // override only for tests
    }

    /** @return string[] providers whose constants are in wp-config but empty or still a sample's filler (they stay off) */
    private static function unusableProviders(): array
    {
        return array_keys(array_filter([
            'Stripe' => defined('VERNUKO_STRIPE_SECRET_KEY') && self::stripe() === null,
            'iyzico' => (defined('VERNUKO_IYZICO_API_KEY') || defined('VERNUKO_IYZICO_SECRET_KEY')) && self::iyzico() === null,
            'PayTR' => (defined('VERNUKO_PAYTR_MERCHANT_ID') || defined('VERNUKO_PAYTR_MERCHANT_KEY') || defined('VERNUKO_PAYTR_MERCHANT_SALT')) && self::paytr() === null,
        ]));
    }

    private static function orders(): ?Orders
    {
        $issuer = Plugin::issuer();
        global $wpdb;
        return $issuer === null ? null : new Orders(new WpDb($wpdb), $issuer);
    }

    // ------------------------------------------------------------ checkout page

    /**
     * [vernuko_satin_al plan="yillik"] — one plan's checkout. Without plan="…" the page serves every plan: the plan
     * comes from the address (?paket=yillik, used by the theme's price receipt), and without one a plan list is shown.
     */
    public static function checkoutShortcode($atts): string
    {
        $atts = shortcode_atts(['plan' => ''], (array) $atts);
        $plans = self::plans();
        $orders = self::orders();
        if ($orders === null) {
            return '<p>Satış henüz yapılandırılmadı.</p>';
        }

        // Returning from the payment page (needs no plan).
        $orderId = sanitize_text_field(wp_unslash($_GET['vernuko_order'] ?? ''));
        if ($orderId !== '') {
            return self::orderStatus($orders, $orderId);
        }

        $planId = $atts['plan'] !== '' ? (string) $atts['plan'] : sanitize_key(wp_unslash($_GET['paket'] ?? ''));
        $plan = $plans[$planId] ?? null;
        if ($plan === null) {
            return $atts['plan'] !== '' ? '<p>' . esc_html('Paket bulunamadı: ' . $atts['plan']) . '</p>' : self::planList($plans);
        }

        self::styles();
        // Several [vernuko_satin_al] on one page (a pricing page): the result of a submit belongs to that plan's form only.
        $state = $GLOBALS['vernuko_checkout_state'] ?? null;
        if (!is_array($state) || ($state['plan'] ?? '') !== $plan->id) {
            $state = null;
        }
        if (is_array($state) && isset($state['paytr_token'])) {
            $frame = 'vernuko-paytr-' . sanitize_html_class($plan->id);
            return '<script src="https://www.paytr.com/js/iframeResizer.min.js"></script><iframe src="https://www.paytr.com/odeme/guvenli/' . esc_attr($state['paytr_token']) . '" id="' . esc_attr($frame) . '" title="PayTR güvenli ödeme" frameborder="0" scrolling="no" style="width:100%;min-height:600px;border:0"></iframe><script>iFrameResize({},"#' . esc_js($frame) . '");</script>';
        }

        $providers = self::providers();
        if (!$providers) {
            return '<p>Ödeme yöntemi henüz yapılandırılmadı.</p>';
        }
        $s = self::settings();
        // "Yenile" on the licenses page posts the key to renew (never in the address); ?anahtar= is the link of 1.5.0 and before.
        $renewKey = $_POST['vk_renew_key'] ?? $_GET['anahtar'] ?? '';
        $renewKey = is_string($renewKey) ? $renewKey : '';
        // Form fields carry a "vk_" prefix: names like "name" are WordPress query variables (they would open a 404).
        $v = static fn (string $k) => esc_attr(wp_unslash($_POST['vk_' . $k] ?? ($k === 'license_key' ? $renewKey : '')));
        // Values typed into this plan's form come back after an error; other plans' forms stay empty.
        if ($state === null) {
            $v = static fn (string $k) => esc_attr(wp_unslash($k === 'license_key' ? $renewKey : ''));
        }
        $html = '<form method="post" class="vernuko-checkout">';
        if (is_array($state) && isset($state['error'])) {
            $html .= '<div class="vernuko-error" role="alert">' . esc_html($state['error']) . '</div>';
        }
        $html .= '<p class="vernuko-product">' . esc_html($plan->productName()) . ($plan->kind === 'renewal' ? ', yenileme' : '') . '</p>';
        $html .= '<h3>' . esc_html($plan->name) . ' — ' . esc_html($plan->priceText()) . '</h3>';
        $html .= '<p>' . esc_html($plan->summary() . ($plan->edition !== 'Standart' ? ', ' . $plan->edition : '')) . '</p>';
        $html .= self::nonceField('vernuko_checkout_' . $plan->id) . '<input type="hidden" name="vernuko_plan" value="' . esc_attr($plan->id) . '">';
        if ($plan->kind === 'renewal') {
            $html .= self::field('license_key', 'Yenilenecek lisans anahtarı', $v('license_key'), 'VRNK-XXXXX-XXXXX-XXXXX-XXXXX', true);
        }
        $html .= self::field('name', 'Ad soyad', $v('name'), '', true) . self::field('email', 'E-posta (anahtar buraya gönderilir)', $v('email'), '', true, 'email')
            . self::field('phone', 'Cep telefonu', $v('phone'), '0532 123 45 67', true, 'tel') . self::field('company', 'Firma unvanı (faturada görünür)', $v('company'))
            . self::field('tax_office', 'Vergi dairesi', $v('tax_office')) . self::field('tax_number', 'VKN / TCKN', $v('tax_number'))
            . self::field('address', 'Fatura adresi', $v('address'), '', true) . self::field('city', 'Şehir', $v('city'), '', true);
        $html .= '<fieldset class="vernuko-choices"><legend>Ödeme yöntemi</legend>';
        $first = true;
        foreach ($providers as $key => $label) {
            $html .= '<label><input type="radio" name="vk_provider" value="' . esc_attr($key) . '"' . ($first ? ' checked' : '') . '> ' . esc_html($label) . '</label>';
            $first = false;
        }
        $html .= '</fieldset>';
        $terms = $s['terms_url'] ? '<a href="' . esc_url($s['terms_url']) . '" target="_blank">Ön bilgilendirme formunu ve mesafeli satış sözleşmesini</a>' : 'Ön bilgilendirme formunu ve mesafeli satış sözleşmesini';
        $privacy = $s['privacy_url'] ? '<a href="' . esc_url($s['privacy_url']) . '" target="_blank">KVKK aydınlatma metnini</a>' : 'KVKK aydınlatma metnini';
        $html .= '<div class="vernuko-choices"><label><input type="checkbox" name="vk_terms" value="1" required> <span>' . $terms . ' okudum, kabul ediyorum.</span></label>';
        $html .= '<label><input type="checkbox" name="vk_privacy" value="1" required> <span>' . $privacy . ' okudum.</span></label></div>';
        $html .= '<p><button type="submit" class="wp-element-button vernuko-button">Ödemeye geç</button></p></form>';
        return $html;
    }

    /** @param array<string,Plan> $plans */
    private static function planList(array $plans): string
    {
        self::styles();
        $order = array_flip(array_keys(Products::all()));
        $sorted = array_values(array_filter($plans, static fn (Plan $p) => $p->priceKurus > 0));
        usort($sorted, static fn (Plan $a, Plan $b) => [$order[$a->product] ?? 99, $a->kind === 'renewal', $a->priceKurus] <=> [$order[$b->product] ?? 99, $b->kind === 'renewal', $b->priceKurus]);
        if (!$sorted) {
            return '<p>Satışta paket yok.</p>';
        }
        // One program: a plain list (as before). Several: one list per program, under its name.
        $grouped = count(array_unique(array_map(static fn (Plan $p) => $p->product, $sorted))) > 1;
        $html = '<p>Bir paket seçin:</p>';
        $current = null;
        foreach ($sorted as $p) {
            if ($p->product !== $current) {
                $html .= ($current === null ? '' : '</ul>') . ($grouped ? '<h3 class="vernuko-plan-group">' . esc_html($p->productName()) . '</h3>' : '') . '<ul class="vernuko-plan-list">';
                $current = $p->product;
            }
            $detail = ($p->kind === 'renewal' ? 'Yenileme, ' : '') . $p->priceText() . ', ' . $p->summary();
            $html .= '<li><a href="' . esc_url(add_query_arg('paket', $p->id, remove_query_arg(['paket', 'vernuko_order', 'durum', 'vk_n'], self::currentUrl()))) . '"><b>' . esc_html($p->name) . '</b><span>' . esc_html($detail) . '</span></a></li>';
        }
        return $html . '</ul>';
    }

    /**
     * The newest installer of a program in VERNUKO_LICENSE_RELEASES_DIR (the Velopack output folder that also feeds
     * updates; Randevu in the folder itself, the other programs in a sub-folder named after them).
     * @return array{path:string,name:string,size:int,version:?string}|null
     */
    public static function installer(string $product = Products::RANDEVU): ?array
    {
        if (!defined('VERNUKO_LICENSE_RELEASES_DIR') || !Products::valid($product)) {
            return null;
        }
        $dir = Products::releaseDir((string) VERNUKO_LICENSE_RELEASES_DIR, $product);
        $files = glob($dir . '/*-Setup.exe') ?: [];
        if (!$files) {
            return null;
        }
        usort($files, static fn ($a, $b) => filemtime($b) <=> filemtime($a));
        $version = null;
        if (is_file($dir . '/releases.win.json')) {
            $feed = json_decode((string) file_get_contents($dir . '/releases.win.json'), true);
            foreach ((array) ($feed['Assets'] ?? []) as $asset) {
                $v = is_array($asset) ? (string) ($asset['Version'] ?? '') : '';
                if ($v !== '' && ($version === null || version_compare($v, $version, '>'))) {
                    $version = $v;
                }
            }
        }
        return ['path' => $files[0], 'name' => basename($files[0]), 'size' => (int) filesize($files[0]), 'version' => $version];
    }

    /** [vernuko_indir urun="vernuko-stok"] — the trial download button (the installer is public; updates stay license-gated). */
    public static function downloadShortcode($atts = []): string
    {
        self::styles();
        $atts = shortcode_atts(['urun' => Products::RANDEVU], $atts, 'vernuko_indir');
        $product = Products::valid((string) $atts['urun']) ? (string) $atts['urun'] : Products::RANDEVU;
        $i = self::installer($product);
        if ($i === null) {
            $folder = $product === Products::RANDEVU ? 'o klasöre' : 'o klasördeki <code>' . esc_html($product) . '/</code> alt klasörüne';
            return current_user_can('manage_options')
                ? '<p class="vernuko-note">' . esc_html(Products::name($product)) . ' indirme düğmesi için wp-config.php\'de <code>VERNUKO_LICENSE_RELEASES_DIR</code> sabitini tanımlayın ve ' . $folder . ' kurulum dosyasını (<code>…-Setup.exe</code>) koyun.</p>'
                : '<p>' . esc_html(Products::name($product)) . ' kurulum dosyası henüz yayınlanmadı.</p>';
        }
        $mb = $i['size'] / 1048576;
        $size = number_format($mb, $mb < 10 ? 1 : 0, ',', '.') . ' MB';
        $url = rest_url(Plugin::REST_NAMESPACE . '/indir');
        if ($product !== Products::RANDEVU) {
            $url = add_query_arg('urun', $product, $url);
        }
        return '<div class="vernuko-indir"><a class="wp-element-button vernuko-button" href="' . esc_url($url) . '">Windows için indir</a>'
            . '<small>' . esc_html(Products::name($product) . ', ' . ($i['version'] !== null ? 'sürüm ' . $i['version'] . ', ' : '') . $size) . '</small></div>';
    }

    /** GET /wp-json/vernuko/v1/indir[?urun=vernuko-stok] — streams the newest installer of that program. */
    public static function downloadInstaller(\WP_REST_Request $request)
    {
        $product = sanitize_key((string) ($request->get_param('urun') ?? ''));
        $i = Products::valid($product) || $product === '' ? self::installer($product === '' ? Products::RANDEVU : $product) : null;
        if ($i === null) {
            return new \WP_REST_Response(['code' => 'download.not_found', 'message' => 'Kurulum dosyası yayınlanmadı.'], 404);
        }
        nocache_headers();
        header('Content-Type: application/octet-stream');
        header('Content-Disposition: attachment; filename="' . str_replace('"', '', $i['name']) . '"');
        header('Content-Length: ' . $i['size']);
        header('X-Content-Type-Options: nosniff');
        readfile($i['path']);
        exit;
    }

    private static function field(string $name, string $label, string $value, string $placeholder = '', bool $required = false, string $type = 'text'): string
    {
        return '<p class="vernuko-field"><label><span>' . esc_html($label) . ($required ? ' *' : '') . '</span><input type="' . esc_attr($type) . '" name="vk_' . esc_attr($name) . '" value="' . $value . '" placeholder="' . esc_attr($placeholder) . '"' . ($required ? ' required' : '') . '></label></p>';
    }

    /**
     * A nonce without an id attribute: wp_nonce_field() always writes id="_vknonce", which repeats when the page has
     * several forms (two plans, one "Kaldır" per computer).
     */
    private static function nonceField(string $action): string
    {
        return '<input type="hidden" name="_vknonce" value="' . esc_attr(wp_create_nonce($action)) . '">';
    }

    /** Minimal, theme-friendly look (inherits the theme's font and colours; a theme can override .vernuko-*). */
    private static function styles(): void
    {
        static $done = false;
        if ($done) {
            return;
        }
        $done = true;
        wp_register_style('vernuko-license', false, [], null);
        wp_enqueue_style('vernuko-license');
        wp_add_inline_style('vernuko-license', '
.vernuko-checkout,.vernuko-licenses{max-width:640px}
.vernuko-field{margin:0 0 1em}
.vernuko-field label>span{display:block;margin-bottom:.3em;font-weight:500}
.vernuko-checkout input[type=text],.vernuko-checkout input[type=email],.vernuko-checkout input[type=tel],.vernuko-licenses input[type=email]{box-sizing:border-box;width:100%;padding:.6em .75em;font:inherit;border:1px solid #8c8f94;border-radius:6px;background:#fff;color:inherit}
.vernuko-checkout input:focus,.vernuko-licenses input:focus{outline:2px solid currentColor;outline-offset:1px}
.vernuko-choices{border:0;padding:0;margin:0 0 1em}
.vernuko-choices legend{font-weight:600;margin-bottom:.4em;padding:0}
.vernuko-choices label{display:flex;gap:.5em;align-items:flex-start;margin:.35em 0;line-height:1.4}
.vernuko-choices input{margin-top:.25em;flex:none}
.vernuko-button,.vernuko-licenses button{cursor:pointer;padding:.7em 1.4em;font:inherit;border-radius:6px}
.vernuko-error{color:#b00020;border:1px solid currentColor;border-radius:6px;padding:.6em .8em;margin:0 0 1em}
.vernuko-note{border-radius:6px;padding:.6em .8em;margin:0 0 1em;background:rgba(0,0,0,.05)}
.vernuko-card{border:1px solid #ddd;border-radius:8px;padding:14px;margin:0 0 16px}
.vernuko-card code{font-size:1.1em;word-break:break-all}
.vernuko-device{display:flex;flex-wrap:wrap;gap:.5em;align-items:center;margin:4px 0}
.vernuko-device button{padding:.35em .9em}
.vernuko-product{margin:0 0 .2em;font-size:.9em;font-weight:600;opacity:.8}
.vernuko-plan-group{margin:1.4em 0 .5em;font-size:1.1em}
');
    }

    /**
     * Pages with keys, sign-in or order results must not be stored by a page cache (WP Super Cache, LiteSpeed,
     * nginx fastcgi_cache): a cached copy of one customer's "Lisanslarım" would be served to everyone.
     */
    public static function noCache(): void
    {
        $post = get_queried_object();
        $content = $post instanceof \WP_Post ? $post->post_content : '';
        if (isset($_GET['vernuko_order']) || isset($_GET['vk_giris']) || has_shortcode($content, 'vernuko_satin_al') || has_shortcode($content, 'vernuko_lisanslarim')) {
            if (!defined('DONOTCACHEPAGE')) {
                define('DONOTCACHEPAGE', true);
            }
            nocache_headers();
        }
    }

    /** Form POST (before output, so Stripe and iyzico can be a redirect). */
    public static function handlePost(): void
    {
        if (($_SERVER['REQUEST_METHOD'] ?? '') === 'POST' && isset($_POST['vernuko_plan'])) {
            self::startPayment();
        }
        if (($_SERVER['REQUEST_METHOD'] ?? '') === 'POST' && isset($_POST['vernuko_link_email'])) {
            self::sendSignInLink();
        }
        if (($_SERVER['REQUEST_METHOD'] ?? '') === 'POST' && isset($_POST['vernuko_remove_device'])) {
            self::removeDevice();
        }
        if (isset($_GET['vk_giris'])) {
            self::signIn(sanitize_text_field(wp_unslash($_GET['vk_giris'])));
        }
    }

    private static function startPayment(): void
    {
        $planId = sanitize_key(wp_unslash($_POST['vernuko_plan']));
        $plan = self::plans()[$planId] ?? null;
        $orders = self::orders();
        $provider = sanitize_key(wp_unslash($_POST['vk_provider'] ?? ''));
        $fail = static function (string $message) use ($planId): void {
            $GLOBALS['vernuko_checkout_state'] = ['plan' => $planId, 'error' => $message];
        };
        if ($plan === null || $orders === null || !wp_verify_nonce(sanitize_text_field(wp_unslash($_POST['_vknonce'] ?? '')), 'vernuko_checkout_' . $planId)) {
            $fail('Sayfanın süresi doldu; lütfen tekrar deneyin.');
            return;
        }
        if (empty($_POST['vk_terms']) || empty($_POST['vk_privacy'])) {
            $fail('Devam etmek için sözleşmeyi ve aydınlatma metnini onaylayın.');
            return;
        }
        if (!isset(self::providers()[$provider])) {
            $fail('Ödeme yöntemi seçin.');
            return;
        }
        // Each attempt stores an order with personal data and calls the payment provider: 10 per hour per address.
        if (!Plugin::allow('checkout|' . Plugin::clientIp(), 10, HOUR_IN_SECONDS)) {
            $fail('Kısa sürede çok fazla deneme yapıldı. Lütfen bir saat sonra tekrar deneyin.');
            return;
        }
        $form = [];
        foreach (['name', 'email', 'phone', 'company', 'tax_office', 'tax_number', 'address', 'city'] as $k) {
            $form[$k] = is_string($_POST['vk_' . $k] ?? null) ? sanitize_text_field(wp_unslash($_POST['vk_' . $k])) : '';
        }
        $ip = Plugin::clientIp();
        try {
            $order = $orders->create($plan, $provider, $form, is_string($_POST['vk_license_key'] ?? null) ? (sanitize_text_field(wp_unslash($_POST['vk_license_key'])) ?: null) : null, $ip);
            $return = remove_query_arg(['vernuko_order', 'durum', 'vk_n'], self::currentUrl());
            set_transient('vk_ret_' . $order['id'], $return, 3 * DAY_IN_SECONDS);
            self::rememberOrder($order['id']);
            if ($provider === 'iyzico') {
                $identity = strlen((string) $order['tax_number']) === 11 ? (string) $order['tax_number'] : '11111111111';
                $started = self::iyzico()->initialize($order, $plan, add_query_arg('order', rawurlencode($order['id']), rest_url('vernuko/v1/pay/iyzico')), $identity);
                $orders->setProviderToken($order['id'], $started['token']);
                wp_redirect($started['url']);
                exit;
            }
            $back = add_query_arg('vernuko_order', $order['id'], $return);
            if ($provider === 'stripe') {
                $started = self::stripe()->createSession($order, $plan, add_query_arg('durum', 'ok', $back), add_query_arg('durum', 'iptal', $back));
                // From here on the order may be paid without the site hearing of it (Orders::purgeStale); the session id lets it ask.
                $orders->setProviderToken($order['id'], $started['id']);
                wp_redirect($started['url']);
                exit;
            }
            $token = self::paytr()->iframeToken($order, $plan, add_query_arg('durum', 'ok', $back), add_query_arg('durum', 'hata', $back));
            // The card form is about to be shown: from here on the order may be paid without the site hearing of it (Orders::purgeStale).
            $orders->setProviderToken($order['id'], $token);
            $GLOBALS['vernuko_checkout_state'] = ['plan' => $planId, 'paytr_token' => $token];
        } catch (Error $e) {
            $fail($e->getMessage());
        } catch (\RuntimeException $e) {
            Plugin::issuer()?->audit('order.start_error', null, mb_substr($e->getMessage(), 0, 300));
            $fail('Geçici bir sorun oluştu; ödeme başlatılmadı. Lütfen biraz sonra tekrar deneyin.');
        }
    }

    private static function orderStatus(Orders $orders, string $orderId): string
    {
        try {
            $order = $orders->find($orderId);
        } catch (Error) {
            return '<p>Sipariş bulunamadı.</p>';
        }
        $issuer = Plugin::issuer();
        if ($order['status'] === 'pending' && in_array($order['provider'], ['iyzico', 'stripe'], true) && !empty($order['provider_token']) && !get_transient('vk_iyz_chk_' . $orderId)) {
            // Back from Stripe's page, or the tab was closed before iyzico sent the customer back: ask the provider (at most every 15 s).
            set_transient('vk_iyz_chk_' . $orderId, 1, 15);
            self::ask($orders, $order);
            $order = $orders->find($orderId);
        }
        if ($order['status'] === 'paid') {
            $html = '<div class="vernuko-paid"><h3>Ödemeniz alındı, teşekkürler.</h3>';
            // The key is shown only in the browser that placed the order; it is always e-mailed too.
            if (self::isMyOrder($orderId)) {
                foreach ($issuer->orderLicenses("own:$orderId") as $l) {
                    $html .= '<p>' . esc_html(Products::name($l['product'] ?? null)) . ' lisans anahtarınız: <code style="font-size:1.2em">' . esc_html($issuer->keyFor($l['id'])) . '</code></p>';
                }
                foreach ($issuer->orderRenewals("own:$orderId") as $l) {
                    $html .= '<p>' . esc_html(Products::name($l['product'] ?? null)) . ' lisansınız ' . esc_html(wp_date('d.m.Y', (int) $l['paid_until'])) . ' tarihine kadar uzatıldı. Program bir sonraki çevrim içi kontrolde (veya Ayarlar › Lisans › Şimdi doğrula) yeni tarihi alır.</p>';
                }
            }
            return $html . '<p>Anahtar ve bilgiler <strong>' . esc_html($order['email']) . '</strong> adresine e-postayla gönderildi. Programda Ayarlar › Lisans › "Lisans anahtarı" alanına girip Etkinleştir\'e basın.</p></div>';
        }
        if (in_array($order['status'], ['failed', 'mismatch'], true) || ($_GET['durum'] ?? '') === 'hata') {
            return '<p>Ödeme tamamlanamadı. Kartınızdan para çekildiyse bizimle iletişime geçin (sipariş no: ' . esc_html($orderId) . ').</p>';
        }
        if ($order['status'] === 'refunded') {
            return '<p>Bu sipariş iade edildi.</p>';
        }
        if (($_GET['durum'] ?? '') === 'iptal') {
            // The customer pressed "back" on Stripe's page; Stripe was just asked above and has no payment for this order.
            $again = remove_query_arg(['vernuko_order', 'durum', 'vk_n'], add_query_arg('paket', (string) $order['plan_id'], self::currentUrl()));
            return '<p role="status">Ödeme tamamlanmadı.</p><p><a class="wp-element-button vernuko-button" href="' . esc_url($again) . '">Yeniden dene</a></p>';
        }
        // PayTR confirms server-to-server (Stripe and iyzico are asked again above): the page waits a while for that, then stops.
        $n = absint($_GET['vk_n'] ?? 0);
        if ($n >= 30) {
            return '<p role="status">Ödemeniz henüz doğrulanamadı. Kartınızdan para çekildiyse bizimle iletişime geçin (sipariş no: ' . esc_html($orderId) . '); ödeme onaylandığında anahtar e-postanıza gelir.</p>';
        }
        $next = esc_url(add_query_arg('vk_n', $n + 1));
        return '<p role="status">Ödemeniz doğrulanıyor… Bu sayfa kendiliğinden yenilenir. <a href="' . $next . '">Şimdi yenile</a></p><script>setTimeout(function(){location.href=' . wp_json_encode(html_entity_decode($next)) . ';},4000);</script>';
    }

    // ------------------------------------------------------------ provider returns (REST)

    public static function routes(): void
    {
        register_rest_route(Plugin::REST_NAMESPACE, '/indir', ['methods' => 'GET', 'permission_callback' => '__return_true', 'callback' => [self::class, 'downloadInstaller']]);
        register_rest_route(Plugin::REST_NAMESPACE, '/pay/iyzico', ['methods' => 'POST', 'permission_callback' => '__return_true', 'callback' => [self::class, 'iyzicoReturn']]);
        register_rest_route(Plugin::REST_NAMESPACE, '/pay/paytr', ['methods' => 'POST', 'permission_callback' => '__return_true', 'callback' => [self::class, 'paytrNotify']]);
        register_rest_route(Plugin::REST_NAMESPACE, '/pay/stripe', ['methods' => 'POST', 'permission_callback' => '__return_true', 'callback' => [self::class, 'stripeWebhook']]);
        foreach (['sales', 'sales/revoke'] as $route) {
            register_rest_route(Plugin::REST_NAMESPACE, '/' . $route, ['methods' => 'POST', 'permission_callback' => '__return_true',
                'callback' => static fn (\WP_REST_Request $r) => self::externalSale('v1/' . $route, $r)]);
        }
    }

    /** The customer's browser comes back with the token; the result is asked from iyzico and its signature checked. */
    public static function iyzicoReturn(\WP_REST_Request $request)
    {
        wp_redirect(self::iyzicoReturnUrl(sanitize_text_field((string) $request->get_param('order')), sanitize_text_field((string) $request->get_param('token'))));
        exit;
    }

    /**
     * Records the result of the order the browser came back for and returns the page to send it to. Anyone can post
     * to this address, so iyzico is asked only for an order of this site that still waits for its payment, and at
     * most 30 times a minute per address. A customer over that limit loses nothing: the order page asks again.
     */
    public static function iyzicoReturnUrl(string $orderId, string $token): string
    {
        $back = home_url('/');
        if (preg_match('/^[A-Za-z0-9_]{1,64}$/D', $orderId) !== 1) {
            return $back;
        }
        try {
            $back = (string) get_transient('vk_ret_' . $orderId) ?: $back;
            $orders = self::orders();
            if ($orders !== null && $token !== '' && Plugin::allow('pay-iyzico|' . Plugin::clientIp(), 30, 60)) {
                $order = $orders->find($orderId);
                if ($order['status'] === 'pending' && $order['provider'] === 'iyzico') {
                    self::settleIyzico($orders, $orderId, $token);
                }
            }
        } catch (Error) {
            // No such order: nothing to ask; the order page says so.
        } catch (\Throwable $e) {
            Api::log($e, 'v1/pay/iyzico');
        }
        return add_query_arg('vernuko_order', $orderId, $back);
    }

    /**
     * Asks iyzico for a payment's result (signature checked) and records it. Used when the customer returns, and
     * again from the stored token when they did not (closed the tab, a time-out) or the fraud check was pending.
     * $quiet: the daily job, where "iyzico has no result yet" is not worth an audit line.
     */
    private static function settleIyzico(Orders $orders, string $orderId, string $token, bool $quiet = false): void
    {
        $iyzico = self::iyzico();
        if ($iyzico === null) {
            return;
        }
        try {
            if ($orders->settleIyzico($iyzico, $orderId, $token, self::planOf(...), self::onPaid(...), $quiet) === 'unmatched') {
                self::unmatched('iyzico', $orderId);
            }
        } catch (\Throwable $e) {
            Api::log($e, 'iyzico');
        }
    }

    /** Asks Stripe for the result of an order's payment page and records it; as settleIyzico(). */
    private static function settleStripe(Orders $orders, string $orderId, string $sessionId, bool $quiet = false): void
    {
        $stripe = self::stripe();
        if ($stripe === null) {
            return;
        }
        try {
            if ($orders->settleStripe($stripe, $orderId, $sessionId, self::planOf(...), self::onPaid(...), $quiet) === 'unmatched') {
                self::unmatched('Stripe', $orderId);
            }
        } catch (\Throwable $e) {
            Api::log($e, 'stripe');
        }
    }

    /** Asks the order's provider (Stripe or iyzico) for the result of its started payment and records it. */
    private static function ask(Orders $orders, array $order, bool $quiet = false): void
    {
        if (empty($order['provider_token'])) {
            return;
        }
        if ($order['provider'] === 'stripe') {
            self::settleStripe($orders, (string) $order['id'], (string) $order['provider_token'], $quiet);
        } elseif ($order['provider'] === 'iyzico') {
            self::settleIyzico($orders, (string) $order['id'], (string) $order['provider_token'], $quiet);
        }
    }

    /** Stripe's webhook: events of the account, signed by Stripe. */
    public static function stripeWebhook(\WP_REST_Request $request): \WP_REST_Response
    {
        [$status, $body] = self::stripeWebhookReply((string) $request->get_body(), (string) $request->get_header('stripe_signature'));
        return new \WP_REST_Response($body, $status);
    }

    /**
     * The reply to a Stripe webhook delivery. 2xx makes Stripe stop repeating it: also for events that are not about
     * a payment page of this site, and for a payment this site cannot record (written down and the admin told
     * instead, see unmatched()). 400: the signature did not verify. 5xx: a failure on this side that a later
     * delivery gets past (Stripe repeats for up to three days).
     * @return array{0:int,1:array<string,mixed>}
     */
    public static function stripeWebhookReply(string $payload, string $signature): array
    {
        try {
            $orders = self::orders();
            $stripe = self::stripe();
            if ($orders === null || $stripe === null || !$stripe->hasWebhook()) {
                return [503, ['code' => 'pay.stripe_webhook', 'message' => 'Stripe webhook yapılandırılmadı.']];
            }
            try {
                $session = $stripe->event($payload, $signature, time());
            } catch (Error $e) {
                return [$e->status, ['code' => $e->errorCode, 'message' => $e->getMessage()]];
            }
            // The account may take other payments too (payment links, another site): only this plugin's orders are handled.
            if ($session === null || !Orders::isOrderId($session['orderId'])) {
                return [200, ['received' => true, 'handled' => false]];
            }
            if ($orders->settleStripeSession($session, null, self::planOf(...), self::onPaid(...), true) === 'unmatched') {
                self::unmatched('Stripe', $session['orderId']);
            }
            return [200, ['received' => true, 'handled' => true]];
        } catch (\Throwable $e) {
            Api::log($e, 'v1/pay/stripe');
            return [500, ['code' => 'server.error', 'message' => 'Sunucu hatası.']];
        }
    }

    /** PayTR's server notification ("Bildirim URL"): answer exactly "OK" once handled (also for repeats). */
    public static function paytrNotify(\WP_REST_Request $request)
    {
        $post = array_map(static fn ($v) => is_string($v) ? wp_unslash($v) : '', $request->get_body_params());
        header('Content-Type: text/plain; charset=utf-8');
        echo self::paytrReply($post);
        exit;
    }

    /**
     * The reply to a PayTR notification. "OK" makes PayTR stop repeating it. That is also the reply to a payment
     * this site cannot record (the order is unknown or was deleted, the amount is short): repeating it changes
     * nothing, so it is written down and the admin is told instead (unmatched()). Any other reply makes PayTR try
     * again: a bad hash, or a failure on this side (the database) that a later try gets past.
     */
    public static function paytrReply(array $post): string
    {
        try {
            $orders = self::orders();
            $paytr = self::paytr();
            if ($orders === null || $paytr === null) {
                return 'PAYTR notification failed: not configured';
            }
            try {
                $n = $paytr->notification($post);
            } catch (Error $e) {
                return $e->getMessage();
            }
            if ($orders->settlePaytr($n, self::planOf(...), self::onPaid(...)) === 'unmatched') {
                self::unmatched('PayTR', $n['orderId']);
            }
            return 'OK';
        } catch (\Throwable $e) {
            Api::log($e, 'v1/pay/paytr');
            return 'PAYTR notification failed: server error';
        }
    }

    /**
     * A provider confirmed a payment that could not be recorded (Orders::UNMATCHED): the money is with the seller
     * and nobody got a license. The orders page lists it; this e-mails the site's admin once per order (the provider
     * may repeat its notification, and the daily job asks again), with the order number only.
     */
    private static function unmatched(string $provider, string $orderId): void
    {
        $seen = 'vk_unmatched_' . md5($provider . '|' . $orderId);
        if (get_transient($seen)) {
            return;
        }
        set_transient($seen, 1, 30 * DAY_IN_SECONDS);
        wp_mail((string) get_option('admin_email'), 'Vernuko: ödeme alındı, lisans oluşturulamadı (' . $provider . ')', implode("\n", [
            "$provider, $orderId numaralı sipariş için ödeme alındığını bildirdi; ama sipariş bu sitede kaydedilemedi ve lisans OLUŞTURULMADI.",
            'Olası nedenler: sipariş bulunamadı ya da silinmiş, ödenen tutar eksik, siparişin paketi ya da yenilenecek lisans artık yok.',
            '',
            "Yapılacak: $provider panelinde bu sipariş numarasını bulun. Ödeme gerçekse müşteriye Vernuko Lisans sayfasından elle lisans oluşturun ya da parayı iade edin.",
            'Ayrıntı (tutar ve neden): ' . admin_url('admin.php?page=vernuko-orders'),
        ]));
    }

    public static function schedule(): void
    {
        if (!wp_next_scheduled(self::CRON_HOOK)) {
            wp_schedule_event(time() + HOUR_IN_SECONDS, 'daily', self::CRON_HOOK);
        }
    }

    /**
     * Once a day: asks Stripe and iyzico about payments that were started but never reported back (the customer
     * closed the tab before returning to the site), then deletes unpaid orders that are no longer needed
     * (Orders::purgeStale).
     */
    public static function housekeeping(): void
    {
        try {
            $orders = self::orders();
            $askable = array_keys(array_filter(['stripe' => self::stripe() !== null, 'iyzico' => self::iyzico() !== null]));
            $orders?->purgeStale(!$askable ? null : static function (array $order) use ($orders): void {
                self::ask($orders, $order, true);
            }, 30, $askable);
        } catch (\Throwable $e) {
            Api::log($e, 'housekeeping');
        }
    }

    private static function planOf(array $order): Plan
    {
        $plan = Orders::planFor($order, self::plans());
        if ($plan === null) {
            throw new Error(400, 'order.plan', 'Siparişin paketi artık tanımlı değil.');
        }
        return $plan;
    }

    /** First confirmation only: e-mail the key (or the new end date) to the customer. */
    private static function onPaid(array $result): void
    {
        if (!$result['granted']) {
            return;
        }
        $issuer = Plugin::issuer();
        $order = $result['order'];
        $lines = ["Merhaba {$order['customer_name']},", '', 'Vernuko siparişiniz için teşekkürler (sipariş no: ' . $order['id'] . ').', ''];
        $programs = [];
        foreach ($result['licenses'] as $l) {
            $programs[] = Products::name($l['product'] ?? null);
            $lines[] = 'Program: ' . Products::name($l['product'] ?? null);
            $lines[] = 'Lisans anahtarınız: ' . $issuer->keyFor($l['id']);
            $lines[] = 'Geçerlilik: ' . wp_date('d.m.Y', (int) $l['paid_until']) . ', ' . (int) $l['max_devices'] . ' bilgisayar';
            $lines[] = '';
        }
        foreach ($result['renewed'] as $l) {
            $programs[] = Products::name($l['product'] ?? null);
            $lines[] = Products::name($l['product'] ?? null) . ' lisansınız ' . wp_date('d.m.Y', (int) $l['paid_until']) . ' tarihine kadar uzatıldı.';
            $lines[] = '';
        }
        $lines[] = "Etkinleştirme: programda Ayarlar › Lisans › \"Lisans anahtarı\" alanına girip Etkinleştir'e basın. Anahtar yalnızca satın aldığınız programda çalışır.";
        $s = self::settings();
        if ($s['licenses_url']) {
            $lines[] = 'Lisanslarınızı görmek ve bilgisayar değiştirmek için: ' . $s['licenses_url'];
        }
        $programs = array_values(array_unique($programs));
        wp_mail($order['email'], (count($programs) === 1 ? $programs[0] : 'Vernuko') . ' lisansınız', implode("\n", $lines));
    }

    private static function externalSale(string $route, \WP_REST_Request $request): \WP_REST_Response
    {
        $issuer = Plugin::issuer();
        if ($issuer === null || !defined('VERNUKO_LICENSE_SALES_SECRET') || strlen((string) VERNUKO_LICENSE_SALES_SECRET) < 32) {
            return new \WP_REST_Response(['code' => 'sales.not_configured', 'message' => 'Dış satış bağlantısı yapılandırılmadı.'], 503);
        }
        [$status, $body] = (new ExternalSales($issuer, (string) VERNUKO_LICENSE_SALES_SECRET))->handle($route, $request->get_header('x_vernuko_signature'), $request->get_body());
        return new \WP_REST_Response($body, $status);
    }

    // ------------------------------------------------------------ "Lisanslarım" without an account

    /** [vernuko_lisanslarim] */
    public static function licensesShortcode(): string
    {
        $issuer = Plugin::issuer();
        if ($issuer === null) {
            return '<p>Lisanslar şu anda gösterilemiyor.</p>';
        }
        self::styles();
        $email = self::sessionEmail();
        if ($email === null) {
            $sent = !empty($GLOBALS['vernuko_link_sent']);
            return '<div class="vernuko-licenses">' . ($sent ? '<p class="vernuko-note" role="status">Bu e-posta adresine kayıtlı lisans varsa giriş bağlantısı gönderildi (30 dakika geçerli). Gelen kutunuzu ve istenmeyen klasörünü kontrol edin.</p>' : '')
                . '<form method="post">' . self::nonceField('vernuko_link')
                . '<p class="vernuko-field"><label><span>Lisansı satın aldığınız e-posta adresi</span><input type="email" name="vernuko_link_email" autocomplete="email" required></label></p><p><button type="submit" class="wp-element-button vernuko-button">Giriş bağlantısı gönder</button></p></form></div>';
        }
        $s = self::settings();
        $html = '<div class="vernuko-licenses"><p>' . esc_html($email) . ' adresine ait lisanslar.</p>';
        if (!empty($_GET['vk_kaldirildi'])) {
            $html .= '<p class="vernuko-note" role="status">Bilgisayar kaldırıldı; lisansı yeni bilgisayarda etkinleştirebilirsiniz.</p>';
        }
        $licenses = $issuer->licenses($email);
        $licenses = array_values(array_filter($licenses, static fn ($l) => strtolower((string) $l['customer_email']) === $email));
        if (!$licenses) {
            return $html . '<p>Bu adrese ait lisans yok.</p></div>';
        }
        foreach ($licenses as $l) {
            $key = $issuer->keyFor($l['id']);
            $active = $issuer->effectiveEnd($l) > time();
            $html .= '<div class="vernuko-card"><p class="vernuko-product">' . esc_html(Products::name($l['product'] ?? null)) . '</p><p><code>' . esc_html($key) . '</code></p>';
            $html .= '<p>' . (int) $l['max_devices'] . ' bilgisayar, ' . ($active ? 'geçerlilik ' : '<strong>süresi doldu:</strong> ') . esc_html(wp_date('d.m.Y', (int) $l['paid_until'])) . ($l['status'] === 'cancelled' ? ', iptal edildi' : '') . '</p>';
            foreach ($issuer->activations($l['id']) as $a) {
                if ($a['deactivated_at'] !== null) {
                    continue;
                }
                $html .= '<form method="post" class="vernuko-device">' . self::nonceField('vernuko_device') . '<input type="hidden" name="vernuko_remove_device" value="' . esc_attr($a['id']) . '">'
                    . '<span>' . esc_html($a['machine_label'] ?: 'Bilgisayar') . ' — son görülme ' . esc_html(wp_date('d.m.Y', (int) $a['last_seen'])) . '</span> <button type="submit" onclick="return confirm(\'Bu bilgisayardaki lisans kaldırılsın mı? Oradaki veriler silinmez; program salt-okunur olur.\')">Kaldır</button></form>';
            }
            if ($l['status'] !== 'cancelled' && ($renew = self::renewUrl((string) ($l['product'] ?? Products::RANDEVU))) !== null) {
                // Posted, not linked: a key in the address would stay in server logs, the browser's history and the Referer sent on.
                $html .= '<form method="post" action="' . esc_url($renew) . '"><input type="hidden" name="vk_renew_key" value="' . esc_attr($key) . '"><p><button type="submit" class="wp-element-button vernuko-button">Yenile</button></p></form>';
            } elseif ($l['status'] !== 'cancelled') {
                // No renewal plan of the own purchase page: the shop's renewal products, when WooCommerce sells the licenses.
                $html .= Plugin::renewalForms($l, 'wp-element-button vernuko-button');
            }
            $html .= '</div>';
        }
        return $html . '</div>';
    }

    /**
     * Where a license of that program is renewed: the program's renewal plan on the buy page; without one (or without
     * a buy page), the older single "Yenileme" page setting — for Randevu only, since it renews whatever plan it shows.
     */
    private static function renewUrl(string $product): ?string
    {
        $s = self::settings();
        foreach (self::plans() as $p) {
            if ($p->kind === 'renewal' && $p->product === $product && $p->priceKurus > 0 && $s['buy_url'] !== '') {
                return add_query_arg('paket', $p->id, $s['buy_url']);
            }
        }
        return $product === Products::RANDEVU && $s['renew_url'] !== '' ? $s['renew_url'] : null;
    }

    private static function sendSignInLink(): void
    {
        if (!wp_verify_nonce(sanitize_text_field(wp_unslash($_POST['_vknonce'] ?? '')), 'vernuko_link')) {
            return;
        }
        $email = is_string($_POST['vernuko_link_email'] ?? null) ? strtolower(sanitize_email(wp_unslash($_POST['vernuko_link_email']))) : '';
        $issuer = Plugin::issuer();
        $GLOBALS['vernuko_link_sent'] = true; // same answer whether or not the address has licenses
        // 5 per hour per address and 3 per hour per e-mail (a known customer's inbox cannot be flooded from many IPs).
        if ($issuer === null || !Validate::email($email)
            || !Plugin::allow('link-ip|' . Plugin::clientIp(), 5, HOUR_IN_SECONDS)
            || !Plugin::allow('link-mail|' . $email, 3, HOUR_IN_SECONDS)) {
            return;
        }
        $owned = array_filter($issuer->licenses($email), static fn ($l) => strtolower((string) $l['customer_email']) === $email);
        if (!$owned) {
            return;
        }
        $url = add_query_arg('vk_giris', MagicLink::create($issuer->keySecret(), $email, time()), remove_query_arg(['vk_giris', 'vk_kaldirildi'], self::currentUrl()));
        wp_mail($email, 'Vernuko lisanslarınız — giriş bağlantısı', "Lisanslarınızı görmek için 30 dakika içinde bu bağlantıyı açın:\n\n$url\n\nBu isteği siz yapmadıysanız e-postayı yok sayabilirsiniz.");
    }

    private static function signIn(string $token): void
    {
        $issuer = Plugin::issuer();
        if ($issuer === null || MagicLink::verify($issuer->keySecret(), $token, time()) === null) {
            return;
        }
        setcookie(self::COOKIE_SESSION, $token, ['expires' => time() + 1800, 'path' => COOKIEPATH ?: '/', 'secure' => is_ssl(), 'httponly' => true, 'samesite' => 'Lax']);
        wp_safe_redirect(remove_query_arg('vk_giris', self::currentUrl()));
        exit;
    }

    /** The e-mail address the visitor proved through the "Lisanslarım" sign-in link, while that session lasts. */
    public static function signedInEmail(): ?string
    {
        return self::sessionEmail();
    }

    private static function sessionEmail(): ?string
    {
        $issuer = Plugin::issuer();
        $token = isset($_COOKIE[self::COOKIE_SESSION]) ? sanitize_text_field(wp_unslash($_COOKIE[self::COOKIE_SESSION])) : '';
        return $issuer === null || $token === '' ? null : MagicLink::verify($issuer->keySecret(), $token, time());
    }

    private static function removeDevice(): void
    {
        $email = self::sessionEmail();
        $issuer = Plugin::issuer();
        if ($email === null || $issuer === null || !wp_verify_nonce(sanitize_text_field(wp_unslash($_POST['_vknonce'] ?? '')), 'vernuko_device')) {
            return;
        }
        $activationId = is_string($_POST['vernuko_remove_device'] ?? null) ? sanitize_text_field(wp_unslash($_POST['vernuko_remove_device'])) : '';
        foreach ($issuer->licenses($email) as $l) {
            if (strtolower((string) $l['customer_email']) !== $email) {
                continue;
            }
            foreach ($issuer->activations($l['id']) as $a) {
                if ($a['id'] === $activationId) {
                    $issuer->removeActivation($activationId, 'müşteri, Lisanslarım');
                    wp_safe_redirect(add_query_arg('vk_kaldirildi', '1', self::currentUrl()));
                    exit;
                }
            }
        }
    }

    // ------------------------------------------------------------ helpers

    /**
     * This page's address, built from the configured site address (never from the Host header, which a visitor
     * controls and which would end up in the e-mailed sign-in link). REQUEST_URI already contains the folder of a
     * site installed in a subfolder (example.com/blog), so that part is taken off before home_url() adds it again.
     */
    private static function currentUrl(): string
    {
        $uri = '/' . ltrim((string) wp_unslash($_SERVER['REQUEST_URI'] ?? '/'), '/');
        $base = rtrim((string) wp_parse_url(home_url('/'), PHP_URL_PATH), '/');
        if ($base !== '' && ($uri === $base || str_starts_with($uri, $base . '/') || str_starts_with($uri, $base . '?'))) {
            $uri = substr($uri, strlen($base)) ?: '/';
        }
        return home_url($uri);
    }

    private static function rememberOrder(string $orderId): void
    {
        $ids = self::myOrders();
        $ids[] = $orderId;
        $value = implode(',', array_slice(array_unique($ids), -10));
        $sig = hash_hmac('sha256', $value, wp_salt('auth'));
        setcookie(self::COOKIE_ORDERS, $value . '|' . $sig, ['expires' => time() + 7 * DAY_IN_SECONDS, 'path' => COOKIEPATH ?: '/', 'secure' => is_ssl(), 'httponly' => true, 'samesite' => 'Lax']);
        $_COOKIE[self::COOKIE_ORDERS] = $value . '|' . $sig;
    }

    /** @return string[] */
    private static function myOrders(): array
    {
        $raw = isset($_COOKIE[self::COOKIE_ORDERS]) ? sanitize_text_field(wp_unslash($_COOKIE[self::COOKIE_ORDERS])) : '';
        [$value, $sig] = array_pad(explode('|', $raw, 2), 2, '');
        return $value !== '' && hash_equals(hash_hmac('sha256', $value, wp_salt('auth')), $sig) ? explode(',', $value) : [];
    }

    private static function isMyOrder(string $orderId): bool
    {
        return in_array($orderId, self::myOrders(), true);
    }

    // ------------------------------------------------------------ admin: Siparişler, Paketler

    public static function adminMenu(): void
    {
        $cap = current_user_can('manage_woocommerce') ? 'manage_woocommerce' : 'manage_options';
        add_submenu_page('vernuko-license', 'Siparişler', 'Siparişler', $cap, 'vernuko-orders', [self::class, 'ordersPage']);
        add_submenu_page('vernuko-license', 'Paketler ve satış', 'Paketler ve satış', $cap, 'vernuko-plans', [self::class, 'plansPage']);
    }

    private static function can(): bool
    {
        return current_user_can('manage_woocommerce') || current_user_can('manage_options');
    }

    public static function ordersPage(): void
    {
        if (!self::can()) {
            wp_die('Yetkiniz yok.', 403);
        }
        $orders = self::orders();
        echo '<div class="wrap"><h1>Siparişler</h1>';
        self::notice();
        if ($orders === null) {
            echo '<p>Önce Vernuko Lisans sayfasında kurulumu tamamlayın.</p></div>';
            return;
        }
        echo self::attention();
        $month = wp_date('Y-m');
        echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">' . wp_nonce_field('vernuko_sales', '_wpnonce', true, false)
            . '<input type="hidden" name="action" value="vernuko_sales"><input type="hidden" name="op" value="csv"><input type="month" name="month" value="' . esc_attr($month) . '"> <button class="button">Muhasebe için CSV indir</button></form>';
        echo '<p>Faturalar bu eklentide kesilmez; CSV\'yi mali müşavirinize veya e-Arşiv programınıza verin.</p>';
        echo '<table class="widefat striped"><thead><tr><th>Sipariş</th><th>Tarih</th><th>Müşteri</th><th>Paket</th><th>Tutar</th><th>Ödeme</th><th>Durum</th><th></th></tr></thead><tbody>';
        $labels = ['pending' => 'Ödeme bekleniyor', 'paid' => 'Ödendi', 'failed' => 'Başarısız', 'mismatch' => 'Tutar uyuşmadı', 'refunded' => 'İade'];
        foreach ($orders->list(sanitize_text_field(wp_unslash($_GET['s'] ?? '')) ?: null) as $o) {
            echo '<tr><td><code>' . esc_html($o['id']) . '</code></td><td>' . esc_html(wp_date('d.m.Y H:i', (int) $o['created_at'])) . '</td><td>' . esc_html($o['customer_name']) . '<br><small>' . esc_html($o['email'] . ($o['company'] ? ' · ' . $o['company'] : '')) . '</small></td>';
            echo '<td>' . esc_html($o['plan_id']) . '</td><td>' . esc_html(number_format($o['amount'] / 100, 2, ',', '.')) . ' TL</td><td>' . esc_html($o['provider']) . '</td><td>' . esc_html($labels[$o['status']] ?? $o['status']) . '</td><td>';
            if ($o['status'] === 'paid') {
                echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">' . wp_nonce_field('vernuko_sales', '_wpnonce', true, false) . '<input type="hidden" name="action" value="vernuko_sales"><input type="hidden" name="op" value="refund"><input type="hidden" name="order" value="' . esc_attr($o['id']) . '"><button class="button button-small" onclick="return confirm(\'Parayı ödeme sağlayıcısının panelinden iade ettiniz mi? Lisans durdurulacak.\')">İade edildi</button></form>';
            } elseif ($o['status'] === 'pending' && in_array($o['provider'], ['iyzico', 'stripe'], true) && !empty($o['provider_token'])) {
                // The customer paid but never came back to the site: ask the provider.
                echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">' . wp_nonce_field('vernuko_sales', '_wpnonce', true, false) . '<input type="hidden" name="action" value="vernuko_sales"><input type="hidden" name="op" value="recheck"><input type="hidden" name="order" value="' . esc_attr($o['id']) . '"><button class="button button-small">' . ($o['provider'] === 'stripe' ? 'Stripe\'a sor' : 'iyzico\'ya sor') . '</button></form>';
            }
            echo '</td></tr>';
        }
        echo '</tbody></table></div>';
    }

    /**
     * The last 30 days' payments that need a person: those a provider confirmed but the site could not record
     * (Orders::UNMATCHED; a repeated notification is listed once), and, less urgent, the started payments that were
     * given up without an answer (Orders::PURGED; mostly card forms the customer left).
     */
    private static function attention(): string
    {
        $issuer = Plugin::issuer();
        $since = time() - 30 * DAY_IN_SECONDS;
        $html = '';
        $unmatched = [];
        foreach ($issuer?->auditLines([Orders::UNMATCHED], $since) ?? [] as $line) {
            $unmatched[$line['detail']] = wp_date('d.m.Y H:i', (int) $line['at']) . ' — ' . $line['detail'];
        }
        if ($unmatched) {
            $html .= '<div class="notice notice-error inline"><p><strong>Ödeme alındı, lisans oluşturulmadı (son 30 gün)</strong></p><ul style="list-style:disc;margin-left:1.5em"><li>'
                . implode('</li><li>', array_map('esc_html', $unmatched))
                . '</li></ul><p>Sipariş numarasını ödeme sağlayıcınızın panelinde arayın. Ödeme gerçekse müşteriye Vernuko Lisans sayfasından elle lisans oluşturun ya da parayı iade edin.</p></div>';
        }
        $purged = array_map(static fn (array $line): string => (string) strtok((string) $line['detail'], ':'), $issuer?->auditLines([Orders::PURGED], $since) ?? []);
        if ($purged) {
            $html .= '<div class="notice notice-info inline"><p>Son 30 günde ' . count($purged) . ' siparişin ödemesi başlatıldı ama ' . Orders::STARTED_DAYS . ' günde sonucu öğrenilemedi; bu siparişler silindi (çoğu yarıda bırakılmış ödemedir). Bir müşteri "ödedim" derse numarayı sağlayıcının panelinde arayın: '
                . esc_html(implode(', ', $purged)) . '</p></div>';
        }
        return $html;
    }

    public static function plansPage(): void
    {
        if (!self::can()) {
            wp_die('Yetkiniz yok.', 403);
        }
        $s = self::settings();
        echo '<div class="wrap"><h1>Paketler ve satış</h1>';
        self::notice();
        $providers = self::providers();
        echo '<p><strong>Ödeme yöntemleri:</strong> ' . ($providers ? esc_html(implode(', ', $providers)) : 'yapılandırılmadı (wp-config.php sabitleri, README\'ye bakın)') . '</p>';
        foreach (self::unusableProviders() as $provider) {
            echo '<div class="notice notice-error inline"><p><strong>' . esc_html($provider) . ' kapalı:</strong> wp-config.php\'deki anahtarlarından biri boş ya da örnek değer ("...", "your-api-key" gibi) görünüyor. Sağlayıcının panelindeki gerçek değerleri yazın.'
                . ($provider === 'Stripe' ? ' Stripe\'ta gizli anahtar <code>sk_</code> (ya da kısıtlı anahtar <code>rk_</code>) ile başlar; <code>pk_</code> ile başlayan yayımlanabilir anahtar ödeme başlatamaz.' : '') . '</p></div>';
        }
        foreach (self::testProviders() as $provider) {
            echo '<div class="notice notice-warning inline"><p><strong>' . esc_html($provider) . ' deneme modunda:</strong> ödemeler gerçek değil, kartlardan para çekilmez. Satışa açmadan önce canlı anahtarları yazın.</p></div>';
        }
        $stripe = self::stripe();
        if ($stripe !== null || defined('VERNUKO_STRIPE_WEBHOOK_SECRET')) {
            echo '<p>Stripe webhook adresi (Stripe panelinde Developers › Webhooks): <code>' . esc_html(rest_url('vernuko/v1/pay/stripe')) . '</code>, olaylar: <code>checkout.session.completed</code>, <code>checkout.session.async_payment_succeeded</code>, <code>checkout.session.async_payment_failed</code>, <code>checkout.session.expired</code>. Durum: '
                . ($stripe?->hasWebhook() ? 'açık.' : '<strong>kapalı</strong> (<code>VERNUKO_STRIPE_WEBHOOK_SECRET</code> tanımlı değil ya da <code>whsec_</code> ile başlamıyor). Webhook olmadan da satış çalışır: sonuç, müşteri siteye döndüğünde ve günde bir kez Stripe\'a sorulur; müşteri ödeyip sekmeyi kapatırsa anahtarı gecikebilir.') . '</p>';
        }
        if (self::paytr() !== null) {
            echo '<p>PayTR mağaza panelinde Bildirim URL: <code>' . esc_html(rest_url('vernuko/v1/pay/paytr')) . '</code></p>';
        }
        echo '<p>Dış satış sistemi: <code>' . esc_html(rest_url('vernuko/v1/sales')) . '</code> ' . (defined('VERNUKO_LICENSE_SALES_SECRET') ? '(açık)' : '(kapalı — VERNUKO_LICENSE_SALES_SECRET tanımlı değil)') . '</p>';
        $form = '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '">' . wp_nonce_field('vernuko_sales', '_wpnonce', true, false) . '<input type="hidden" name="action" value="vernuko_sales"><input type="hidden" name="op" value="save">';
        $form .= '<table class="widefat striped"><thead><tr><th>Kısa ad (kod)</th><th>Program</th><th>Ad</th><th>Fiyat (TL, KDV dahil)</th><th>Tür</th><th>Paket</th><th>Bilgisayar</th><th>Gün</th></tr></thead><tbody>';
        $rows = self::plans() + ['' => null];
        $i = 0;
        foreach ($rows as $id => $p) {
            $row = $i + 1;
            $programs = '';
            foreach (Products::all() as $pid => $label) {
                $programs .= '<option value="' . esc_attr($pid) . '"' . (($p?->product ?? Products::RANDEVU) === $pid ? ' selected' : '') . '>' . esc_html($label) . '</option>';
            }
            $form .= '<tr><td><input name="plans[' . $i . '][id]" value="' . esc_attr((string) $id) . '" placeholder="yillik" aria-label="Satır ' . $row . ': kısa ad"></td>'
                . '<td><select name="plans[' . $i . '][product]" aria-label="Satır ' . $row . ': program">' . $programs . '</select></td><td><input name="plans[' . $i . '][name]" value="' . esc_attr($p?->name ?? '') . '" aria-label="Satır ' . $row . ': ad"></td>'
                . '<td><input name="plans[' . $i . '][price]" value="' . esc_attr($p ? number_format($p->priceKurus / 100, 2, ',', '.') : '') . '" placeholder="4.990,00" style="width:100px" aria-label="Satır ' . $row . ': fiyat (TL)"></td>'
                . '<td><select name="plans[' . $i . '][kind]" aria-label="Satır ' . $row . ': tür"><option value="new">Yeni lisans</option><option value="renewal"' . ($p?->kind === 'renewal' ? ' selected' : '') . '>Yenileme</option></select></td>'
                . '<td><input name="plans[' . $i . '][edition]" value="' . esc_attr($p?->edition ?? 'Standart') . '" style="width:100px" aria-label="Satır ' . $row . ': paket"></td><td><input type="number" min="1" max="50" name="plans[' . $i . '][devices]" value="' . esc_attr((string) ($p?->devices ?? 1)) . '" style="width:60px" aria-label="Satır ' . $row . ': bilgisayar sayısı"></td>'
                . '<td><input type="number" min="1" name="plans[' . $i . '][days]" value="' . esc_attr((string) ($p?->days ?? 365)) . '" style="width:70px" aria-label="Satır ' . $row . ': gün"></td></tr>';
            $i++;
        }
        $form .= '</tbody></table><p>Kısa adı boşaltılan satır silinir. Tek paket sayfası: <code>[vernuko_satin_al plan="yillik"]</code>. Tüm paketler için tek sayfa: <code>[vernuko_satin_al]</code> (adres <code>?paket=yillik</code> ile gelirse o paket açılır). Lisanslarım: <code>[vernuko_lisanslarim]</code>. Deneme indirme düğmesi: <code>[vernuko_indir]</code> (başka program için <code>[vernuko_indir urun="vernuko-stok"]</code>). Her paket tek bir programın lisansını verir; anahtar yalnızca o programda etkinleşir. Lisanslarım\'daki "Yenile" düğmesi, lisansın programına ait "Yenileme" paketini satın alma sayfasında açar.</p>';
        $form .= '<h2>Bağlantılar</h2><table class="form-table">';
        foreach (['terms_url' => 'Mesafeli satış sözleşmesi + ön bilgilendirme sayfası', 'privacy_url' => 'KVKK aydınlatma metni sayfası', 'licenses_url' => '[vernuko_lisanslarim] sayfası', 'renew_url' => 'Eski ayar: yenileme paketinin sayfası (satın alma sayfası ve programın Yenileme paketi tanımlıysa gerekmez)', 'buy_url' => 'Satın alma sayfası (plan yazılmadan [vernuko_satin_al]; temadaki fiyat fişi buraya gönderir)'] as $k => $label) {
            $form .= '<tr><th><label for="vernuko-' . esc_attr($k) . '">' . esc_html($label) . '</label></th><td><input type="url" id="vernuko-' . esc_attr($k) . '" name="settings[' . $k . ']" value="' . esc_attr($s[$k]) . '" class="regular-text"></td></tr>';
        }
        echo $form . '</table><p><button class="button button-primary">Kaydet</button></p></form></div>';
    }

    public static function adminAction(): void
    {
        check_admin_referer('vernuko_sales');
        if (!self::can()) {
            wp_die('Yetkiniz yok.', 403);
        }
        $op = sanitize_key($_POST['op'] ?? '');
        $back = admin_url('admin.php?page=vernuko-orders');
        $notice = '';
        try {
            if ($op === 'save') {
                $plans = [];
                $old = self::plans();
                $bad = [];
                foreach ((array) ($_POST['plans'] ?? []) as $row) {
                    $id = sanitize_key(wp_unslash($row['id'] ?? ''));
                    if ($id === '') {
                        continue;
                    }
                    $price = Plan::parsePrice(sanitize_text_field(wp_unslash($row['price'] ?? '')));
                    if ($price === null) {
                        // Never guess a price: keep the old one (if any) and say so.
                        $bad[] = $id;
                        if (!isset($old[$id])) {
                            continue;
                        }
                        $price = $old[$id]->priceKurus;
                    }
                    $plans[$id] = Plan::fromArray($id, ['name' => sanitize_text_field(wp_unslash($row['name'] ?? $id)), 'price_kurus' => $price, 'kind' => sanitize_key($row['kind'] ?? 'new'),
                        'edition' => sanitize_text_field(wp_unslash($row['edition'] ?? 'Standart')), 'devices' => absint($row['devices'] ?? 1), 'days' => absint($row['days'] ?? 365), 'product' => sanitize_key(wp_unslash($row['product'] ?? ''))])->toArray();
                }
                update_option(self::OPT_PLANS, $plans, false);
                $settings = [];
                foreach (['terms_url', 'privacy_url', 'licenses_url', 'renew_url', 'buy_url'] as $k) {
                    $settings[$k] = esc_url_raw(wp_unslash($_POST['settings'][$k] ?? ''));
                }
                update_option(self::OPT_SETTINGS, $settings, false);
                $notice = $bad ? 'Kaydedildi; şu paketlerin fiyatı okunamadı, eski fiyat korundu veya paket eklenmedi: ' . implode(', ', $bad) . ' (örnek: 4.990,00)' : 'Kaydedildi.';
                $back = admin_url('admin.php?page=vernuko-plans');
            } elseif ($op === 'refund' && ($orders = self::orders()) !== null) {
                $orders->refunded(sanitize_text_field(wp_unslash($_POST['order'] ?? '')), wp_get_current_user()->user_login);
                $notice = 'Sipariş iade edildi; lisans durduruldu.';
            } elseif ($op === 'recheck' && ($orders = self::orders()) !== null) {
                $id = sanitize_text_field(wp_unslash($_POST['order'] ?? ''));
                $order = $orders->find($id);
                self::ask($orders, $order);
                $labels = ['pending' => 'hâlâ ödeme bekleniyor (' . ($order['provider'] === 'stripe' ? 'Stripe\'ta ödeme tamamlanmamış' : 'iyzico\'da tamamlanmamış veya incelemede') . ')', 'paid' => 'ödendi; lisans oluşturuldu ve e-postayla gönderildi', 'failed' => 'ödeme başarısız', 'mismatch' => 'tutar uyuşmadı'];
                $now = $orders->find($id)['status'];
                $notice = "Sipariş $id: " . ($labels[$now] ?? $now) . '.';
            } elseif ($op === 'csv' && ($orders = self::orders()) !== null) {
                // Months and dates in the site's time zone (Ayarlar › Genel): the VAT period of a sale at 01:30 on the 1st.
                $month = preg_match('/^\d{4}-\d{2}$/', (string) ($_POST['month'] ?? '')) ? (string) $_POST['month'] : wp_date('Y-m');
                $start = new \DateTimeImmutable($month . '-01 00:00:00', wp_timezone());
                nocache_headers();
                header('Content-Type: text/csv; charset=utf-8');
                header('Content-Disposition: attachment; filename="vernuko-satislar-' . $month . '.csv"');
                echo $orders->csv($start->getTimestamp(), $start->modify('+1 month')->getTimestamp(), wp_timezone());
                exit;
            }
        } catch (Error $e) {
            $notice = $e->getMessage();
        }
        set_transient('vernuko_sales_notice_' . get_current_user_id(), $notice, 300);
        wp_safe_redirect($back);
        exit;
    }

    private static function notice(): void
    {
        if ($n = get_transient('vernuko_sales_notice_' . get_current_user_id())) {
            delete_transient('vernuko_sales_notice_' . get_current_user_id());
            echo '<div class="notice notice-info"><p>' . esc_html($n) . '</p></div>';
        }
    }
}
