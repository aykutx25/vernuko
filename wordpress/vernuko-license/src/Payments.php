<?php
/**
 * Ödeme sağlayıcıları — resmi belgelerden (okunma: 2026-11-13):
 *  - iyzico Checkout Form: docs.iyzico.com (cf-initialize, cf-retrieve, hmacsha256-auth, response-signature-validation)
 *    ve github.com/iyzico/iyzipay-php (IyziAuthV2Generator). Kimlik: "IYZWSv2 " + base64("apiKey:…&randomKey:…&signature:"
 *    + hex(HMAC-SHA256(secret, randomKey + yol + gövde))). Sonuç imzası: HMAC-SHA256(secret, paymentStatus:paymentId:
 *    currency:basketId:conversationId:paidPrice:price:token), fiyatlarda sondaki sıfırlar atılır.
 *  - PayTR iFrame API: dev.paytr.com/iframe-api (1. ve 2. adım). paytr_token = base64(HMAC-SHA256(merchant_key,
 *    merchant_id.user_ip.merchant_oid.email.payment_amount.user_basket.no_installment.max_installment.currency.test_mode
 *    + merchant_salt)); bildirim hash = base64(HMAC-SHA256(merchant_key, merchant_oid.merchant_salt.status.total_amount)),
 *    yanıt yalnızca "OK"; aynı bildirim tekrar gelebilir.
 *  - Stripe Checkout (Stripe'ın kendi ödeme sayfası; okunma: 2026-12-12): docs.stripe.com/api/checkout/sessions
 *    (create, retrieve, object), docs.stripe.com/checkout/fulfillment ve docs.stripe.com/webhooks (verify-manually).
 *    Kimlik: "Authorization: Bearer <gizli anahtar>"; gövde form-encoded. Tutar en küçük birimdedir (TRY: kuruş).
 *    Oturumun payment_status alanı "paid" olmadan lisans verilmez. Webhook imzası: Stripe-Signature başlığındaki
 *    t ve v1 değerleri; v1 = hex(HMAC-SHA256(whsec_…, t + "." + ham gövde)); saat farkı en çok 5 dakika.
 * Lisans YALNIZCA sağlayıcının doğrulanmış onayıyla verilir; tarayıcı yönlendirmesi tek başına bir şey kanıtlamaz.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

namespace Vernuko\License;

/** HTTP: both return array{0:int,1:string} (status, body); status 0 when the server could not be reached. */
interface Http
{
    public function post(string $url, array $headers, string|array $body): array;

    public function get(string $url, array $headers): array;
}

/**
 * A provider's value from wp-config: really set, or empty / still the filler of a sample line ("...", "xxxx-xxxx",
 * "your-merchant-key", "<key>")? With a filler as the key anyone could sign a payment notification, so a provider
 * with such values counts as not set up.
 */
final class Configured
{
    private const FILLERS = ['changeme', 'placeholder', 'buraya', 'example', 'ornek'];

    /** The trimmed value, or null. $secret: also at least 8 characters and not one character repeated. */
    public static function value(mixed $value, bool $secret = false): ?string
    {
        $v = is_int($value) ? (string) $value : (is_string($value) ? trim($value) : '');
        $plain = strtolower((string) preg_replace('/[^A-Za-z0-9]+/', '', $v));
        if ($plain === '' || strpbrk($v, '<>') !== false || str_starts_with($plain, 'your')) {
            return null;
        }
        foreach (self::FILLERS as $filler) {
            if (str_contains($plain, $filler)) {
                return null;
            }
        }
        if ($secret && (strlen($v) < 8 || count(array_unique(str_split($plain))) === 1)) {
            return null;
        }
        return $v;
    }
}

final class Iyzico
{
    public const LIVE = 'https://api.iyzipay.com';
    /** Belgedeki imza örneklerindeki sunucu; ilk test ödemesinde doğrulanmalı. */
    public const SANDBOX = 'https://sandbox-api.iyzipay.com';
    private const INIT = '/payment/iyzipos/checkoutform/initialize/auth/ecom';
    private const DETAIL = '/payment/iyzipos/checkoutform/auth/ecom/detail';

    public function __construct(private readonly Http $http, private readonly string $apiKey, private readonly string $secretKey, private readonly string $baseUrl = self::LIVE)
    {
    }

    /** From wp-config values; null when a key is empty or a sample's filler (see Configured). */
    public static function fromSettings(Http $http, mixed $apiKey, mixed $secretKey, string $baseUrl = self::LIVE): ?self
    {
        $apiKey = Configured::value($apiKey, true);
        $secretKey = Configured::value($secretKey, true);
        return $apiKey === null || $secretKey === null ? null : new self($http, $apiKey, $secretKey, $baseUrl);
    }

    /** "4990.00" → "4990", 4990.5 → "4990.5" (iyzico's format for prices and their signatures). */
    public static function price(int|float|string $value): string
    {
        $s = is_int($value) ? (string) $value : number_format((float) $value, 8, '.', '');
        return str_contains($s, '.') ? rtrim(rtrim($s, '0'), '.') : $s;
    }

    public static function kurusToPrice(int $kurus): string
    {
        return self::price(number_format($kurus / 100, 2, '.', ''));
    }

    public function authorization(string $path, string $body, string $randomKey): string
    {
        $signature = bin2hex(hash_hmac('sha256', $randomKey . $path . $body, $this->secretKey, true));
        return 'IYZWSv2 ' . base64_encode('apiKey:' . $this->apiKey . '&randomKey:' . $randomKey . '&signature:' . $signature);
    }

    /**
     * Starts the hosted payment page. Returns the page URL to send the customer to and iyzico's token for this
     * payment (kept with the order, so the result can be asked again if the customer never comes back).
     * $identityNumber: the buyer's T.C. kimlik no if known (iyzico requires a value).
     * @return array{url:string,token:string}
     */
    public function initialize(array $order, Plan $plan, string $callbackUrl, string $identityNumber): array
    {
        [$first, $last] = self::splitName($order['customer_name']);
        $address = ['contactName' => $order['customer_name'], 'city' => $order['city'], 'country' => 'Turkey', 'address' => $order['address']];
        $price = self::kurusToPrice((int) $order['amount']);
        $body = json_encode([
            'locale' => 'tr',
            'conversationId' => $order['id'],
            'price' => $price,
            'paidPrice' => $price,
            'currency' => 'TRY',
            'basketId' => $order['id'],
            'paymentGroup' => 'PRODUCT',
            'callbackUrl' => $callbackUrl,
            'buyer' => [
                'id' => substr(hash('sha256', $order['email']), 0, 20), 'name' => $first, 'surname' => $last, 'identityNumber' => $identityNumber,
                'email' => $order['email'], 'gsmNumber' => $order['phone'], 'registrationAddress' => $order['address'], 'city' => $order['city'],
                'country' => 'Turkey', 'ip' => $order['ip'],
            ],
            'shippingAddress' => $address,
            'billingAddress' => $address,
            'basketItems' => [['id' => $plan->id, 'name' => $plan->name, 'category1' => 'Yazılım', 'itemType' => 'VIRTUAL', 'price' => $price]],
        ], JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR);

        $r = $this->call(self::INIT, $body);
        if (($r['status'] ?? '') !== 'success' || !is_string($r['paymentPageUrl'] ?? null) || !is_string($r['token'] ?? null)) {
            throw new Error(502, 'pay.iyzico', 'iyzico ödeme sayfası açılamadı: ' . (is_string($r['errorMessage'] ?? null) ? $r['errorMessage'] : 'bilinmeyen yanıt'));
        }
        if (isset($r['signature']) && !hash_equals(hash_hmac('sha256', $r['conversationId'] . ':' . $r['token'], $this->secretKey), (string) $r['signature'])) {
            throw new Error(502, 'pay.iyzico_signature', 'iyzico yanıtının imzası doğrulanamadı.');
        }
        return ['url' => $r['paymentPageUrl'], 'token' => $r['token']];
    }

    /**
     * After the customer returns with the token (or later, from the stored token): asks iyzico for the result and
     * verifies its signature. review: the payment went through but iyzico's fraud check is still pending
     * (fraudStatus 0) — neither paid nor failed yet; asking again later settles it. paidKurus is what the customer
     * was charged (paidPrice), not the basket price the request named (price).
     * @return array{orderId:string,paid:bool,review:bool,paymentId:string,paidKurus:int,currency:string,reason:string}
     */
    public function retrieve(string $token): array
    {
        $r = $this->call(self::DETAIL, json_encode(['locale' => 'tr', 'token' => $token], JSON_THROW_ON_ERROR));
        if (($r['status'] ?? '') !== 'success') {
            throw new Error(502, 'pay.iyzico', 'iyzico ödeme sonucu alınamadı: ' . (is_string($r['errorMessage'] ?? null) ? $r['errorMessage'] : 'bilinmeyen yanıt'));
        }
        $fields = [(string) ($r['paymentStatus'] ?? ''), (string) ($r['paymentId'] ?? ''), (string) ($r['currency'] ?? ''), (string) ($r['basketId'] ?? ''),
            (string) ($r['conversationId'] ?? ''), self::price($r['paidPrice'] ?? '0'), self::price($r['price'] ?? '0'), (string) ($r['token'] ?? '')];
        if (!is_string($r['signature'] ?? null) || !hash_equals(hash_hmac('sha256', implode(':', $fields), $this->secretKey), $r['signature'])) {
            throw new Error(502, 'pay.iyzico_signature', 'iyzico sonucunun imzası doğrulanamadı; lisans oluşturulmadı.');
        }
        $success = strtoupper((string) $r['paymentStatus']) === 'SUCCESS';
        $fraud = (string) ($r['fraudStatus'] ?? '1');
        $paid = $success && $fraud === '1';
        return [
            'orderId' => (string) $r['basketId'],
            'paid' => $paid,
            'review' => $success && $fraud === '0',
            'paymentId' => (string) $r['paymentId'],
            'paidKurus' => (int) round((float) ($r['paidPrice'] ?? 0) * 100),
            'currency' => (string) $r['currency'],
            'reason' => $paid ? '' : 'Ödeme durumu: ' . $r['paymentStatus'] . ', fraudStatus: ' . ($r['fraudStatus'] ?? '-'),
        ];
    }

    private function call(string $path, string $body): array
    {
        $random = bin2hex(random_bytes(8)) . time();
        [$status, $response] = $this->http->post($this->baseUrl . $path, [
            'Authorization' => $this->authorization($path, $body, $random),
            'Content-Type' => 'application/json',
            'Accept' => 'application/json',
        ], $body);
        $json = json_decode($response, true);
        if (!is_array($json)) {
            throw new Error(502, 'pay.iyzico', "iyzico'ya ulaşılamadı (HTTP $status).");
        }
        return $json;
    }

    /** @return array{0:string,1:string} */
    private static function splitName(string $name): array
    {
        $parts = preg_split('/\s+/', trim($name)) ?: [$name];
        $last = count($parts) > 1 ? array_pop($parts) : '-';
        return [implode(' ', $parts), $last];
    }
}

final class Paytr
{
    public const TOKEN_URL = 'https://www.paytr.com/odeme/api/get-token';

    public function __construct(private readonly Http $http, private readonly string $merchantId, private readonly string $merchantKey, private readonly string $merchantSalt, private readonly bool $testMode = false, private readonly string $tokenUrl = self::TOKEN_URL)
    {
    }

    /** From wp-config values; null when the merchant id, key or salt is empty or a sample's filler (see Configured). */
    public static function fromSettings(Http $http, mixed $merchantId, mixed $merchantKey, mixed $merchantSalt, bool $testMode = false, string $tokenUrl = self::TOKEN_URL): ?self
    {
        $merchantId = Configured::value($merchantId);
        $merchantKey = Configured::value($merchantKey, true);
        $merchantSalt = Configured::value($merchantSalt, true);
        return $merchantId === null || $merchantKey === null || $merchantSalt === null ? null : new self($http, $merchantId, $merchantKey, $merchantSalt, $testMode, $tokenUrl);
    }

    public function token(string $hashStr): string
    {
        return base64_encode(hash_hmac('sha256', $hashStr . $this->merchantSalt, $this->merchantKey, true));
    }

    /** Step 1: returns the iframe token (the page shows https://www.paytr.com/odeme/guvenli/{token}). */
    public function iframeToken(array $order, Plan $plan, string $okUrl, string $failUrl): string
    {
        $basket = base64_encode(json_encode([[$plan->name, number_format($plan->priceKurus / 100, 2, '.', ''), 1]], JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR));
        $fields = [
            'merchant_id' => $this->merchantId,
            'user_ip' => $order['ip'],
            'merchant_oid' => $order['id'],
            'email' => $order['email'],
            'payment_amount' => (string) (int) $order['amount'],
            'user_basket' => $basket,
            'no_installment' => '0',
            'max_installment' => '0',
            'currency' => 'TL',
            'test_mode' => $this->testMode ? '1' : '0',
        ];
        $fields['paytr_token'] = $this->token(implode('', $fields));
        $fields += [
            'debug_on' => $this->testMode ? '1' : '0',
            'user_name' => mb_substr($order['customer_name'], 0, 60),
            'user_address' => mb_substr($order['address'] . ' ' . $order['city'], 0, 400),
            'user_phone' => (string) $order['phone'],
            'merchant_ok_url' => $okUrl,
            'merchant_fail_url' => $failUrl,
            'timeout_limit' => '30',
            'lang' => 'tr',
        ];
        [$status, $response] = $this->http->post($this->tokenUrl, [], $fields);
        $json = json_decode($response, true);
        if (!is_array($json) || ($json['status'] ?? '') !== 'success' || !is_string($json['token'] ?? null)) {
            throw new Error(502, 'pay.paytr', 'PayTR ödeme formu açılamadı: ' . (is_array($json) && is_string($json['reason'] ?? null) ? $json['reason'] : "HTTP $status"));
        }
        return $json['token'];
    }

    /**
     * Step 2: the notification PayTR posts to our "Bildirim URL". Verifies the hash; never trusts unsigned fields
     * for the amount (total_amount is signed; payment_amount is not).
     * @return array{orderId:string,paid:bool,totalKurus:int,currency:string,reason:string}
     */
    public function notification(array $post): array
    {
        foreach (['merchant_oid', 'status', 'total_amount', 'hash'] as $f) {
            if (!isset($post[$f]) || !is_string($post[$f])) {
                throw new Error(400, 'pay.paytr', 'PayTR bildirimi eksik.');
            }
        }
        $expected = base64_encode(hash_hmac('sha256', $post['merchant_oid'] . $this->merchantSalt . $post['status'] . $post['total_amount'], $this->merchantKey, true));
        if (!hash_equals($expected, $post['hash'])) {
            throw new Error(400, 'pay.paytr_hash', 'PAYTR notification failed: bad hash');
        }
        $currency = strtoupper((string) ($post['currency'] ?? 'TL'));
        return [
            'orderId' => $post['merchant_oid'],
            'paid' => $post['status'] === 'success',
            'totalKurus' => (int) $post['total_amount'],
            'currency' => $currency === 'TL' ? 'TRY' : $currency,
            'reason' => $post['status'] === 'success' ? '' : trim(($post['failed_reason_code'] ?? '') . ' ' . ($post['failed_reason_msg'] ?? '')),
        ];
    }
}

/**
 * Stripe Checkout: the customer pays on Stripe's own page (no Stripe script runs on this site) and comes back.
 * The result is always asked from Stripe with the secret key, or read from an event Stripe signed (the webhook).
 * Stripe is given the order number, the e-mail address and the plan's name; nothing else of the order form.
 */
final class Stripe
{
    public const API = 'https://api.stripe.com';
    /** Seconds a webhook's timestamp may differ from this server's clock (the default of Stripe's own libraries). */
    public const TOLERANCE = 300;
    /** The events of a payment page; other events of the account are acknowledged and ignored. */
    private const EVENTS = ['checkout.session.completed', 'checkout.session.async_payment_succeeded', 'checkout.session.async_payment_failed', 'checkout.session.expired'];

    public function __construct(private readonly Http $http, private readonly string $secretKey, private readonly ?string $webhookSecret = null, private readonly string $baseUrl = self::API)
    {
    }

    /**
     * From wp-config values; null when the key is empty, a sample's filler (see Configured) or not a secret key:
     * only "sk_…" (secret) and "rk_…" (restricted) keys can start a payment, the publishable "pk_…" key cannot.
     * A webhook secret that is empty, a filler or not "whsec_…" leaves the provider on and the webhook off.
     */
    public static function fromSettings(Http $http, mixed $secretKey, mixed $webhookSecret = null, string $baseUrl = self::API): ?self
    {
        $secretKey = Configured::value($secretKey, true);
        if ($secretKey === null || preg_match('/^(sk|rk)_(test|live)_[A-Za-z0-9_]{8,}$/D', $secretKey) !== 1) {
            return null;
        }
        $webhookSecret = Configured::value($webhookSecret, true);
        if ($webhookSecret !== null && preg_match('/^whsec_[A-Za-z0-9_+\/=-]{8,}$/D', $webhookSecret) !== 1) {
            $webhookSecret = null;
        }
        return new self($http, $secretKey, $webhookSecret, $baseUrl);
    }

    /** A sandbox key ("sk_test_…"): payments are not real. */
    public function testMode(): bool
    {
        return str_contains(substr($this->secretKey, 0, 8), '_test_');
    }

    public function hasWebhook(): bool
    {
        return $this->webhookSecret !== null;
    }

    /**
     * Starts Stripe's payment page for an order. Returns the page to send the customer to and the session's id
     * (kept with the order: the result is asked with it, also when the customer never comes back).
     * @return array{id:string,url:string}
     */
    public function createSession(array $order, Plan $plan, string $successUrl, string $cancelUrl): array
    {
        $body = http_build_query([
            'mode' => 'payment',
            'success_url' => $successUrl,
            'cancel_url' => $cancelUrl,
            'client_reference_id' => $order['id'],
            'customer_email' => $order['email'],
            'locale' => 'tr',
            'line_items' => [[
                'quantity' => 1,
                'price_data' => [
                    'currency' => strtolower((string) $order['currency']),
                    'unit_amount' => (int) $order['amount'],
                    'product_data' => ['name' => mb_substr($plan->productName() . ', ' . $plan->name, 0, 250)],
                ],
            ]],
            // The order number on the session and on the payment: what the seller searches for in Stripe's dashboard.
            'metadata' => ['order' => $order['id']],
            'payment_intent_data' => ['description' => 'Vernuko sipariş ' . $order['id'], 'metadata' => ['order' => $order['id']]],
        ], '', '&');
        [$status, $response] = $this->http->post($this->baseUrl . '/v1/checkout/sessions', $this->headers() + [
            'Content-Type' => 'application/x-www-form-urlencoded',
            // A repeated request for the same order returns the same session instead of opening a second one.
            'Idempotency-Key' => 'vernuko-' . $order['id'],
        ], $body);
        $json = json_decode($response, true);
        if (!is_array($json) || !is_string($json['id'] ?? null) || !is_string($json['url'] ?? null) || !self::validSessionId($json['id'])) {
            throw new Error(502, 'pay.stripe', 'Stripe ödeme sayfası açılamadı: ' . self::errorText($json, $status));
        }
        if ($this->baseUrl === self::API && !str_starts_with($json['url'], 'https://')) {
            throw new Error(502, 'pay.stripe', 'Stripe ödeme sayfası açılamadı: beklenmeyen adres.');
        }
        return ['id' => $json['id'], 'url' => $json['url']];
    }

    /**
     * Asks Stripe for a payment page's result.
     * @return array{sessionId:string,orderId:string,state:string,paymentId:string,paidKurus:int,currency:string,reason:string} see session()
     */
    public function retrieve(string $sessionId): array
    {
        if (!self::validSessionId($sessionId)) {
            throw new Error(400, 'pay.stripe_session', 'Stripe oturum numarası geçersiz.');
        }
        [$status, $response] = $this->http->get($this->baseUrl . '/v1/checkout/sessions/' . rawurlencode($sessionId), $this->headers());
        $json = json_decode($response, true);
        if (!is_array($json) || ($json['object'] ?? '') !== 'checkout.session' || ($json['id'] ?? '') !== $sessionId) {
            throw new Error(502, 'pay.stripe', 'Stripe ödeme sonucu alınamadı: ' . self::errorText($json, $status));
        }
        return self::session($json);
    }

    /**
     * A Checkout Session as this plugin reads it. state: "paid" (payment_status is "paid": the money is in the
     * account); "waiting" (the page was completed with a payment method that confirms later; nothing is granted
     * yet); "failed" (the page expired unpaid, or a later confirmation failed); "open" (the customer has not
     * finished). paidKurus is amount_total, in the currency's smallest unit.
     * @return array{sessionId:string,orderId:string,state:string,paymentId:string,paidKurus:int,currency:string,reason:string}
     */
    public static function session(array $s, string $eventType = ''): array
    {
        $paymentStatus = (string) ($s['payment_status'] ?? '');
        $status = (string) ($s['status'] ?? '');
        $state = 'open';
        $reason = '';
        if ($paymentStatus === 'paid') {
            $state = 'paid';
        } elseif ($eventType === 'checkout.session.async_payment_failed') {
            [$state, $reason] = ['failed', 'Stripe: ödeme sonradan reddedildi'];
        } elseif ($status === 'expired') {
            [$state, $reason] = ['failed', 'Stripe: ödeme sayfasının süresi doldu, ödeme yapılmadı'];
        } elseif ($status === 'complete') {
            $state = 'waiting';
        }
        $intent = $s['payment_intent'] ?? null;
        $intent = is_array($intent) ? ($intent['id'] ?? null) : $intent;
        return [
            'sessionId' => (string) ($s['id'] ?? ''),
            'orderId' => is_string($s['client_reference_id'] ?? null) ? $s['client_reference_id'] : '',
            'state' => $state,
            'paymentId' => is_string($intent) && $intent !== '' ? $intent : (string) ($s['id'] ?? ''),
            'paidKurus' => is_int($s['amount_total'] ?? null) ? $s['amount_total'] : 0,
            'currency' => strtoupper((string) ($s['currency'] ?? '')),
            'reason' => $reason,
        ];
    }

    /**
     * A webhook delivery: verifies Stripe's signature over the raw body and returns the session of a payment-page
     * event (see session()), or null for any other event of the account (nothing to do).
     * @throws Error 400 when the signature is missing, wrong or older than TOLERANCE; 503 without a webhook secret
     */
    public function event(string $payload, string $signatureHeader, int $now): ?array
    {
        if ($this->webhookSecret === null) {
            throw new Error(503, 'pay.stripe_webhook', 'Stripe webhook yapılandırılmadı.');
        }
        $timestamp = null;
        $signatures = [];
        foreach (explode(',', $signatureHeader) as $part) {
            [$k, $v] = array_pad(explode('=', trim($part), 2), 2, '');
            if ($k === 't' && ctype_digit($v)) {
                $timestamp = (int) $v;
            } elseif ($k === 'v1') {
                $signatures[] = $v;
            }
        }
        if ($timestamp === null || !$signatures) {
            throw new Error(400, 'pay.stripe_signature', 'Stripe imzası eksik.');
        }
        $expected = hash_hmac('sha256', $timestamp . '.' . $payload, $this->webhookSecret);
        $valid = false;
        foreach ($signatures as $signature) {
            $valid = hash_equals($expected, $signature) || $valid;
        }
        if (!$valid) {
            throw new Error(400, 'pay.stripe_signature', 'Stripe imzası doğrulanamadı.');
        }
        if (abs($now - $timestamp) > self::TOLERANCE) {
            throw new Error(400, 'pay.stripe_signature', 'Stripe bildirimi eski; yok sayıldı.');
        }
        $event = json_decode($payload, true);
        $type = is_array($event) ? ($event['type'] ?? null) : null;
        $object = is_array($event) ? ($event['data']['object'] ?? null) : null;
        if (!is_string($type) || !in_array($type, self::EVENTS, true) || !is_array($object) || ($object['object'] ?? '') !== 'checkout.session') {
            return null;
        }
        return self::session($object, $type);
    }

    public static function validSessionId(string $id): bool
    {
        return preg_match('/^cs_[A-Za-z0-9_]{6,190}$/D', $id) === 1;
    }

    /** @return array<string,string> */
    private function headers(): array
    {
        return ['Authorization' => 'Bearer ' . $this->secretKey, 'Accept' => 'application/json'];
    }

    private static function errorText(mixed $json, int $status): string
    {
        $message = is_array($json) && is_array($json['error'] ?? null) && is_string($json['error']['message'] ?? null) ? $json['error']['message'] : '';
        return $message !== '' ? mb_substr($message, 0, 300) : ($status === 0 ? "Stripe'a ulaşılamadı." : "HTTP $status");
    }
}
