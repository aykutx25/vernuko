<?php
/**
 * App Store (iPhone/iPad) satın almaları — WordPress'ten bağımsız. Uygulama StoreKit'le satılan yıllık aboneliğin işlem
 * numarasını gönderir (POST …/v1/appstore); sunucu işlemi Apple'ın App Store Server API'sinden sorar, doğrular ve
 * masaüstünün v1/activate'ten aldığı imzalı Vernuko lisans belgesinin aynısını döndürür. Sunucuya yalnızca işlem
 * numarası, özetlenmiş cihaz kimliği ve program gelir; Apple hesabı, ad, e-posta gelmez.
 *
 * Apple belgeleri (okunma 2026-12-02, developer.apple.com/documentation/appstoreserverapi):
 *  - Get Transaction Info: GET /inApps/v1/transactions/{transactionId} → {"signedTransactionInfo": JWS}; 404 = işlem yok
 *    (sandbox işlemleri yalnızca sandbox adresinde bulunur), 400 geçersiz numara, 401 JWT geçersiz, 429/5xx tekrar dene.
 *  - Get All Subscription Statuses (okunma 2026-12-03): GET /inApps/v1/subscriptions/{transactionId} (müşterinin herhangi
 *    bir işlemi; originalTransactionId de olur) → {"environment", "bundleId", "data": [{"subscriptionGroupIdentifier",
 *    "lastTransactions": [{"originalTransactionId", "status", "signedTransactionInfo": JWS, "signedRenewalInfo": JWS}]}]};
 *    hata kodları yukarıdakiyle aynı. Buradan yalnızca Apple'ın imzaladığı alanlar kullanılır (aboneliğin son işlemi:
 *    productId, expiresDate, revocationDate); imzasız "status" alanına bakılmaz.
 *  - Sunucular: api.storekit.apple.com ve api.storekit-sandbox.apple.com (2026-05-05'ten beri önerilen; eski
 *    api.storekit[-sandbox].itunes.apple.com da çalışıyor).
 *  - JWT: başlık {alg ES256, kid, typ JWT}; gövde {iss, iat, exp (iat'ten en çok 60 dk sonra), aud "appstoreconnect-v1", bid}.
 *  - JWSTransactionDecodedPayload: transactionId, originalTransactionId, bundleId, productId, type, expiresDate (ms),
 *    revocationDate, isUpgraded, environment ("Production"/"Sandbox"), signedDate (ms) …
 *
 * Ne doğrulanır:
 *  - Yanıt Apple'ın sunucusundan TLS ile, bizim ES256 JWT'mizle kimliği doğrulanmış isteğe gelir (WordPress HTTP API
 *    sertifikayı doğrular).
 *  - signedTransactionInfo'nun ES256 imzası, x5c başlığındaki yaprak sertifikanın anahtarıyla.
 *  - Zincir: yaprak ← ara sertifika ← Apple Root CA - G3. Kök bu dosyaya gömülüdür ve x5c'deki kök bayt bayt aynı olmalı;
 *    her imza openssl_x509_verify ile; üç sertifikanın geçerlilik tarihleri (signedDate anında, Apple'ın kütüphanesi gibi);
 *    ara sertifika CA, yaprak CA değil; Apple'ın işaret uzantıları (yaprak 1.2.840.113635.100.6.11.1, ara
 *    1.2.840.113635.100.6.2.1); yaprak anahtarı P-256.
 *  - İçerik: istenen işlem numarası, sorulan sunucunun ortamı, bundleId, tür (otomatik yenilenen abonelik), ürün
 *    kimliği, iade/iptal (revocationDate), yükseltme (isUpgraded), bitiş tarihi.
 * Ne doğrulanmaz: sertifika iptal durumu (OCSP/CRL); Apple'ın kendi kütüphanesi de bunu yalnızca isteğe bağlı yapar.
 *
 * Uygulama bir daha işlem göndermese de lisans Apple'la aynı kalır: v1/refresh (ve v1/appstore) lisans başına en çok
 * 24 saatte bir aboneliğin son durumunu sorar (AppStoreSales::sync) — iade/iptal lisansı durdurur, yenileme süreyi
 * uzatır, abonelik grubun başka bir programına geçtiyse bırakılan programın lisansı biter. Apple'a ulaşılamazsa hiçbir
 * şey değişmez, sonraki istekte yeniden sorulur.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

namespace Vernuko\License;

/** Apple's App Store Server API: asks for a transaction or a subscription's state and checks Apple's signature on the answer. */
final class AppStore
{
    public const PRODUCTION = 'https://api.storekit.apple.com';
    public const SANDBOX = 'https://api.storekit-sandbox.apple.com';
    public const AUTO_RENEWABLE = 'Auto-Renewable Subscription';
    /** Apple accepts at most 60 minutes; a request needs seconds. */
    public const TOKEN_TTL = 600;
    /** Seconds one request to Apple may take ($get's third argument). The app waits 20 seconds for its own answer. */
    public const TIMEOUT = 15;
    /** The same for the daily re-check: it runs inside v1/refresh, which must still answer when Apple is slow. */
    public const RECHECK_TIMEOUT = 8;

    /** Apple Root CA - G3 (www.apple.com/certificateauthority/AppleRootCA-G3.cer), SHA-256 63:34:3A:BF:…:65:3E:91:79, valid to 2039. */
    public const APPLE_ROOT_CA_G3 = <<<'PEM'
        -----BEGIN CERTIFICATE-----
        MIICQzCCAcmgAwIBAgIILcX8iNLFS5UwCgYIKoZIzj0EAwMwZzEbMBkGA1UEAwwS
        QXBwbGUgUm9vdCBDQSAtIEczMSYwJAYDVQQLDB1BcHBsZSBDZXJ0aWZpY2F0aW9u
        IEF1dGhvcml0eTETMBEGA1UECgwKQXBwbGUgSW5jLjELMAkGA1UEBhMCVVMwHhcN
        MTQwNDMwMTgxOTA2WhcNMzkwNDMwMTgxOTA2WjBnMRswGQYDVQQDDBJBcHBsZSBS
        b290IENBIC0gRzMxJjAkBgNVBAsMHUFwcGxlIENlcnRpZmljYXRpb24gQXV0aG9y
        aXR5MRMwEQYDVQQKDApBcHBsZSBJbmMuMQswCQYDVQQGEwJVUzB2MBAGByqGSM49
        AgEGBSuBBAAiA2IABJjpLz1AcqTtkyJygRMc3RCV8cWjTnHcFBbZDuWmBSp3ZHtf
        TjjTuxxEtX/1H7YyYl3J6YRbTzBPEVoA/VhYDKX1DyxNB0cTddqXl5dvMVztK517
        IDvYuVTZXpmkOlEKMaNCMEAwHQYDVR0OBBYEFLuw3qFYM4iapIqZ3r6966/ayySr
        MA8GA1UdEwEB/wQFMAMBAf8wDgYDVR0PAQH/BAQDAgEGMAoGCCqGSM49BAMDA2gA
        MGUCMQCD6cHEFl4aXTQY2e3v9GwOAEZLuN+yRhHFD/3meoyhpmvOwgPUnPWTxnS4
        at+qIxUCMG1mihDK1A3UT82NQz60imOlM27jbdoXt2QfyFMm+YhidDkLF1vLUagM
        6BgD56KyKA==
        -----END CERTIFICATE-----
        PEM;

    public const LEAF_MARKER = '1.2.840.113635.100.6.11.1';
    public const INTERMEDIATE_MARKER = '1.2.840.113635.100.6.2.1';

    /** @var \Closure(string,array<string,string>,int):array{0:int,1:string} */
    private readonly \Closure $get;
    /** @var \Closure():int */
    private readonly \Closure $clock;
    private readonly string $rootDer;

    /**
     * $get: HTTP GET, fn(string $url, array $headers, int $timeoutSeconds): [status, body] (status 0 = no answer);
     * wp_remote_get on the site, a fake in tests. $apiBase (tests only) replaces both Apple hosts: production
     * {base}/inApps/…, sandbox {base}/sandbox/inApps/…. $rootCertificatePem (tests only) replaces Apple's root.
     * fromSettings() passes those two only in test mode.
     */
    public function __construct(
        private readonly string $issuerId,
        private readonly string $keyId,
        private readonly \OpenSSLAsymmetricKey $privateKey,
        public readonly string $bundleId,
        callable $get,
        public readonly bool $allowSandbox = true,
        private readonly ?string $apiBase = null,
        ?string $rootCertificatePem = null,
        ?callable $clock = null,
    ) {
        $details = openssl_pkey_get_details($privateKey);
        if (($details['type'] ?? null) !== OPENSSL_KEYTYPE_EC || ($details['ec']['curve_name'] ?? '') !== 'prime256v1') {
            throw new \InvalidArgumentException('App Store anahtarı (.p8) ECDSA P-256 olmalı.');
        }
        if (trim($issuerId) === '' || trim($keyId) === '' || trim($bundleId) === '') {
            throw new \InvalidArgumentException('App Store ayarları eksik.');
        }
        $root = self::pemToDer($rootCertificatePem ?? self::APPLE_ROOT_CA_G3);
        if ($root === null) {
            throw new \InvalidArgumentException('Kök sertifika okunamadı.');
        }
        $this->rootDer = $root;
        $this->get = \Closure::fromCallable($get);
        $this->clock = $clock !== null ? \Closure::fromCallable($clock) : static fn (): int => time();
    }

    /**
     * From wp-config constants (the site) or environment variables (tests/dev-server.php). Null when a required value is
     * missing or unusable: the endpoint then answers that App Store sales are not set up. privateKey and rootCertificate
     * may be the PEM text or the path of a file holding it.
     * apiBase and rootCertificate replace Apple's hosts and Apple's root, so whoever answers there decides what counts
     * as a purchase: they are read only when testMode is true (VERNUKO_APPSTORE_TEST_MODE; never on a live site), and a
     * replacement root only together with a replacement API base — the real Apple hosts are always checked against
     * Apple's root. warnings() tells the admin when any of this is set.
     * allowSandbox: not set = on (App Review buys in the sandbox); a value that is not clearly true or false = off.
     * @param array<string,mixed> $c issuerId, keyId, privateKey, bundleId; optional allowSandbox, testMode, apiBase, rootCertificate
     */
    public static function fromSettings(array $c, callable $get, ?callable $clock = null): ?self
    {
        foreach (['issuerId', 'keyId', 'privateKey', 'bundleId'] as $name) {
            if (!is_string($c[$name] ?? null) || trim($c[$name]) === '') {
                return null;
            }
        }
        $key = openssl_pkey_get_private(self::pemOrFile($c['privateKey']));
        if ($key === false) {
            return null;
        }
        $testMode = self::flag($c['testMode'] ?? null) === true;
        $apiBase = $testMode && is_string($c['apiBase'] ?? null) && trim($c['apiBase']) !== '' ? rtrim(trim($c['apiBase']), '/') : null;
        $root = $apiBase !== null && is_string($c['rootCertificate'] ?? null) && trim($c['rootCertificate']) !== '' ? self::pemOrFile($c['rootCertificate']) : null;
        $allowSandbox = ($c['allowSandbox'] ?? null) === null ? true : (self::flag($c['allowSandbox']) ?? false);
        try {
            return new self(trim($c['issuerId']), trim($c['keyId']), $key, trim($c['bundleId']), $get, $allowSandbox, $apiBase, $root, $clock);
        } catch (\InvalidArgumentException) {
            return null;
        }
    }

    /** A switch from wp-config or the environment, read strictly: true, false, or null when it is not clearly either. */
    public static function flag(mixed $value): ?bool
    {
        return match (true) {
            is_bool($value) => $value,
            $value === 1, $value === 0 => $value === 1,
            is_string($value) && trim($value) !== '' => filter_var($value, FILTER_VALIDATE_BOOLEAN, FILTER_NULL_ON_FAILURE),
            default => null,
        };
    }

    /**
     * What the site's admin must be told about these settings (the plugin's settings page prints it): test switches
     * that are on, test switches that are written but ignored, a sandbox setting that cannot be read.
     * @param array<string,mixed> $c as fromSettings()
     * @return string[]
     */
    public static function warnings(array $c): array
    {
        $text = static fn (string $name): ?string => is_string($c[$name] ?? null) && trim($c[$name]) !== '' ? trim($c[$name]) : null;
        $apiBase = $text('apiBase');
        $root = $text('rootCertificate');
        $out = [];
        if (self::flag($c['testMode'] ?? null) === true) {
            $out[] = 'VERNUKO_APPSTORE_TEST_MODE açık' . ($apiBase === null
                    ? ' (VERNUKO_APPSTORE_API_BASE tanımlı olmadığı için şu an bir etkisi yok)'
                    : ": App Store satın almaları Apple'a değil $apiBase adresine soruluyor" . ($root === null ? '' : " ve Apple'ın kök sertifikası yerine VERNUKO_APPSTORE_ROOT_CA'daki sertifika geçerli sayılıyor") . '; o adresi yöneten herkes lisans açtırabilir')
                . '. Bu ayar yalnızca testler içindir: canlı sitede VERNUKO_APPSTORE_TEST_MODE, VERNUKO_APPSTORE_API_BASE ve VERNUKO_APPSTORE_ROOT_CA satırlarını wp-config.php\'den kaldırın.';
        } elseif ($apiBase !== null || $root !== null) {
            $out[] = 'VERNUKO_APPSTORE_API_BASE / VERNUKO_APPSTORE_ROOT_CA tanımlı ama VERNUKO_APPSTORE_TEST_MODE açık olmadığı için yok sayılıyor: satın almalar Apple\'ın sunucularına sorulur ve Apple\'ın kök sertifikasıyla doğrulanır. Bu sabitler yalnızca testler içindir; wp-config.php\'den kaldırın.';
        }
        if (($c['allowSandbox'] ?? null) !== null && self::flag($c['allowSandbox']) === null) {
            $out[] = 'VERNUKO_APPSTORE_ALLOW_SANDBOX değeri okunamadı (true ya da false olmalı); sandbox kapalı sayılıyor. App Review ve TestFlight satın almaları sandbox\'ta yapılır: uygulama incelemedeyken bu ayar true olmalı ya da hiç yazılmamalı.';
        }
        return $out;
    }

    /** The bearer token for one request (ES256, signed with the In-App Purchase key). */
    public function token(): string
    {
        $now = ($this->clock)();
        $input = Signer::b64url(json_encode(['alg' => 'ES256', 'kid' => $this->keyId, 'typ' => 'JWT'], JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR))
            . '.' . Signer::b64url(json_encode(['iss' => $this->issuerId, 'iat' => $now, 'exp' => $now + self::TOKEN_TTL, 'aud' => 'appstoreconnect-v1', 'bid' => $this->bundleId], JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR));
        if (!openssl_sign($input, $der, $this->privateKey, OPENSSL_ALGO_SHA256)) {
            throw new \RuntimeException('App Store isteği imzalanamadı.');
        }
        return $input . '.' . Signer::b64url(Signer::derToP1363($der));
    }

    /**
     * The transaction as Apple's server describes it, signature and chain checked. Asks production first; a transaction
     * Apple does not know there (404) is asked in the sandbox (App Review, TestFlight) unless the sandbox is turned off.
     * @return array<string,mixed> the JWSTransactionDecodedPayload fields
     */
    public function transaction(string $transactionId): array
    {
        [$environment, $json] = $this->ask('transactions', $transactionId, null, self::TIMEOUT);
        $tx = $this->verify(is_array($json) && is_string($json['signedTransactionInfo'] ?? null) ? $json['signedTransactionInfo'] : '');
        // The answer is about the asked transaction and comes from the asked environment (a sandbox purchase never
        // passes as a production one).
        if ((string) ($tx['transactionId'] ?? '') !== $transactionId || ($tx['environment'] ?? null) !== $environment) {
            throw self::unverified();
        }
        return $tx;
    }

    /**
     * Get All Subscription Statuses: the latest transaction of every subscription of the customer who made
     * $transactionId (any transaction of theirs, also an originalTransactionId), each with its signature and chain
     * checked. Asked in $environment only — where the license's purchase was made. Apple's unsigned fields ("status")
     * are not returned: only what Apple signed decides about a license.
     * @return array<int,array<string,mixed>> JWSTransactionDecodedPayload fields, one entry per subscription
     */
    public function subscriptions(string $transactionId, string $environment): array
    {
        if ($environment === 'Sandbox' && !$this->allowSandbox) {
            throw new Error(404, 'appstore.not_found', "Bu satın alma App Store'da bulunamadı. Satın almayı yeni yaptıysanız biraz sonra tekrar deneyin.");
        }
        [, $json] = $this->ask('subscriptions', $transactionId, $environment === 'Sandbox' ? 'Sandbox' : 'Production', self::RECHECK_TIMEOUT);
        if (!is_array($json) || !is_array($json['data'] ?? null)) {
            throw self::unverified();
        }
        $out = [];
        foreach ($json['data'] as $group) {
            if (!is_array($group) || !is_array($group['lastTransactions'] ?? null)) {
                throw self::unverified();
            }
            foreach ($group['lastTransactions'] as $last) {
                $tx = $this->verify(is_array($last) && is_string($last['signedTransactionInfo'] ?? null) ? $last['signedTransactionInfo'] : '');
                if (($tx['environment'] ?? null) !== $environment) {
                    throw self::unverified();
                }
                $out[] = $tx;
            }
        }
        return $out;
    }

    /**
     * GET /inApps/v1/{$resource}/{$id} with our bearer token. $environment null: production first, then — for what
     * Apple does not know there (404) — the sandbox, unless the sandbox is turned off.
     * @return array{0:string,1:mixed} the environment that answered, its decoded JSON
     */
    private function ask(string $resource, string $id, ?string $environment, int $timeout): array
    {
        if (preg_match('/^[0-9]{1,30}$/D', $id) !== 1) {
            throw new Error(400, 'appstore.transaction', 'App Store işlem numarası eksik veya geçersiz.');
        }
        $token = $this->token();
        $asked = $environment ?? 'Production';
        [$status, $body] = $this->request($asked, $resource, $id, $token, $timeout);
        if ($environment === null && $status === 404 && $this->allowSandbox) {
            $asked = 'Sandbox';
            [$status, $body] = $this->request($asked, $resource, $id, $token, $timeout);
        }
        match (true) {
            $status === 200 => null,
            $status === 404 => throw new Error(404, 'appstore.not_found', "Bu satın alma App Store'da bulunamadı. Satın almayı yeni yaptıysanız biraz sonra tekrar deneyin."),
            $status === 400 => throw new Error(400, 'appstore.transaction', 'App Store işlem numarası eksik veya geçersiz.'),
            $status === 401 => throw new Error(503, 'appstore.auth', 'App Store doğrulaması şu an yapılamıyor (sunucu ayarı). Lütfen destekle iletişime geçin.'),
            default => throw new Error(502, 'appstore.unavailable', "App Store'a şu an ulaşılamıyor. Biraz sonra tekrar deneyin."),
        };
        return [$asked, json_decode($body, true)];
    }

    /**
     * An Apple JWS (signedTransactionInfo; renewal info and server notifications use the same form): the ES256
     * signature with the leaf certificate of its x5c header, and that certificate's chain up to Apple's root.
     * @return array<string,mixed> the payload
     */
    public function verify(string $jws): array
    {
        $parts = explode('.', $jws);
        if (count($parts) !== 3) {
            throw self::unverified();
        }
        $header = json_decode((string) self::b64urlDecode($parts[0]), true);
        $payload = json_decode((string) self::b64urlDecode($parts[1]), true);
        $signature = self::b64urlDecode($parts[2]);
        if (!is_array($header) || !is_array($payload) || ($header['alg'] ?? null) !== 'ES256' || !is_array($header['x5c'] ?? null)
            || count($header['x5c']) !== 3 || $signature === null || strlen($signature) !== 64) {
            throw self::unverified();
        }
        $signedAt = is_int($payload['signedDate'] ?? null) ? intdiv($payload['signedDate'], 1000) : ($this->clock)();
        $leaf = $this->chain(array_values($header['x5c']), $signedAt);
        if (openssl_verify($parts[0] . '.' . $parts[1], self::p1363ToDer($signature), $leaf, OPENSSL_ALGO_SHA256) !== 1) {
            throw self::unverified();
        }
        return $payload;
    }

    /** @return \OpenSSLAsymmetricKey the leaf certificate's public key, once the chain [leaf, intermediate, root] checks out */
    private function chain(array $x5c, int $at): \OpenSSLAsymmetricKey
    {
        $certs = [];
        foreach ($x5c as $b64) {
            $der = is_string($b64) ? base64_decode($b64, true) : false;
            $cert = $der === false || $der === '' ? false : openssl_x509_read(self::derToPem($der));
            $info = $cert === false ? false : openssl_x509_parse($cert);
            if ($cert === false || !is_array($info)) {
                throw self::unverified();
            }
            $certs[] = [$der, $cert, $info];
        }
        [[, $leaf, $leafInfo], [, $intermediate, $intermediateInfo], [$rootDer, $root, $rootInfo]] = $certs;
        $ok = hash_equals($this->rootDer, $rootDer)
            && openssl_x509_verify($intermediate, $root) === 1
            && openssl_x509_verify($leaf, $intermediate) === 1
            && str_contains((string) ($intermediateInfo['extensions']['basicConstraints'] ?? ''), 'CA:TRUE')
            && !str_contains((string) ($leafInfo['extensions']['basicConstraints'] ?? ''), 'CA:TRUE')
            && isset($intermediateInfo['extensions'][self::INTERMEDIATE_MARKER], $leafInfo['extensions'][self::LEAF_MARKER]);
        foreach ([$leafInfo, $intermediateInfo, $rootInfo] as $info) {
            $ok = $ok && (int) ($info['validFrom_time_t'] ?? PHP_INT_MAX) <= $at && $at <= (int) ($info['validTo_time_t'] ?? 0);
        }
        $key = $ok ? openssl_pkey_get_public($leaf) : false;
        $details = $key === false ? [] : openssl_pkey_get_details($key);
        if ($key === false || ($details['type'] ?? null) !== OPENSSL_KEYTYPE_EC || ($details['ec']['curve_name'] ?? '') !== 'prime256v1') {
            throw self::unverified();
        }
        return $key;
    }

    /** @return array{0:int,1:string} */
    private function request(string $environment, string $resource, string $id, string $token, int $timeout): array
    {
        $sandbox = $environment === 'Sandbox';
        $base = $this->apiBase !== null ? $this->apiBase . ($sandbox ? '/sandbox' : '') : ($sandbox ? self::SANDBOX : self::PRODUCTION);
        $r = ($this->get)("$base/inApps/v1/$resource/$id", ['Authorization' => 'Bearer ' . $token, 'Accept' => 'application/json'], $timeout);
        return [(int) ($r[0] ?? 0), (string) ($r[1] ?? '')];
    }

    private static function unverified(): Error
    {
        return new Error(502, 'appstore.verify', "App Store'dan gelen satın alma bilgisi doğrulanamadı. Biraz sonra tekrar deneyin; sürerse destekle iletişime geçin.");
    }

    /** JOSE r||s (32+32 bytes) → the DER form openssl_verify expects. */
    public static function p1363ToDer(string $raw): string
    {
        $int = static function (string $v): string {
            $v = ltrim($v, "\x00");
            if ($v === '' || (ord($v[0]) & 0x80) !== 0) {
                $v = "\x00" . $v;
            }
            return "\x02" . chr(strlen($v)) . $v;
        };
        $seq = $int(substr($raw, 0, 32)) . $int(substr($raw, 32, 32));
        return "\x30" . chr(strlen($seq)) . $seq;
    }

    private static function b64urlDecode(string $s): ?string
    {
        if (preg_match('/^[A-Za-z0-9_-]*$/', $s) !== 1) {
            return null;
        }
        $data = base64_decode(strtr($s, '-_', '+/') . str_repeat('=', (4 - strlen($s) % 4) % 4), true);
        return $data === false ? null : $data;
    }

    private static function derToPem(string $der): string
    {
        return "-----BEGIN CERTIFICATE-----\n" . chunk_split(base64_encode($der), 64, "\n") . "-----END CERTIFICATE-----\n";
    }

    private static function pemToDer(string $pem): ?string
    {
        if (preg_match('/-----BEGIN CERTIFICATE-----(.+?)-----END CERTIFICATE-----/s', $pem, $m) !== 1) {
            return null;
        }
        $der = base64_decode((string) preg_replace('/\s+/', '', $m[1]), true);
        return $der === false || openssl_x509_read(self::derToPem($der)) === false ? null : $der;
    }

    /** PEM text as is; otherwise the contents of the file it names. */
    private static function pemOrFile(string $value): string
    {
        $value = trim($value);
        if (!str_contains($value, '-----BEGIN') && is_file($value) && is_readable($value)) {
            return (string) file_get_contents($value);
        }
        return $value;
    }
}

/**
 * App Store purchase → Vernuko license. One license per subscription (Apple's originalTransactionId) and program,
 * 2 devices (an iPhone and an iPad), edition "App Store", source "appstore"; it ends when Apple's subscription period
 * ends. Then this device is activated exactly as v1/activate does (same seat rule, same signed document).
 * Afterwards the license follows Apple without the app's help (sync()): refund, renewal, a move to another program.
 * Stored: the license, its grant row (key "appstore:<originalTransactionId>:<program>") and audit lines with
 * transaction ids and dates. No Apple account or personal data.
 */
final class AppStoreSales
{
    public const DEVICES = 2;
    public const EDITION = 'App Store';
    public const SOURCE = Issuer::SOURCE_APPSTORE;
    /** Seconds between two questions to Apple about one license's subscription (sync()). */
    public const CHECK_INTERVAL = 86400;
    public const DEFAULT_PRODUCTS = [
        'vernuko.randevu.yillik' => Products::RANDEVU,
        'vernuko.stok.yillik' => Products::STOK,
        'vernuko.servis.yillik' => Products::SERVIS,
    ];

    /** @var array<string,string> */
    private readonly array $products;

    /** @param array<string,string>|null $products App Store product id → Vernuko program (null: self::products()) */
    public function __construct(private readonly Db $db, private readonly Issuer $issuer, private readonly AppStore $apple, ?array $products = null)
    {
        $this->products = $products ?? self::products();
    }

    /**
     * App Store product id → Vernuko program: the defaults, or the "vernuko_license_appstore_products" filter
     * (unknown programs and malformed ids are dropped).
     * @return array<string,string>
     */
    public static function products(): array
    {
        $map = self::DEFAULT_PRODUCTS;
        if (function_exists('apply_filters')) {
            $filtered = apply_filters('vernuko_license_appstore_products', $map);
            $map = is_array($filtered) ? $filtered : $map;
        }
        $out = [];
        foreach ($map as $productId => $program) {
            if (is_string($productId) && preg_match('/^[A-Za-z0-9._-]{1,100}$/', $productId) === 1 && is_string($program) && Products::valid($program)) {
                $out[$productId] = $program;
            }
        }
        return $out;
    }

    /**
     * POST v1/appstore {transactionId, deviceHash, product?, machineLabel?}: the same reply as v1/activate.
     * $product: the program the app runs as (none: the purchased program).
     * @return array{license:string,activationId:string}
     */
    public function purchase(?string $transactionId, ?string $deviceHash, ?string $product = null, ?string $machineLabel = null): array
    {
        if ($transactionId === null || preg_match('/^[0-9]{1,30}$/D', $transactionId) !== 1) {
            throw new Error(400, 'appstore.transaction', 'App Store işlem numarası eksik veya geçersiz.');
        }
        $this->issuer->requireDevice($deviceHash);
        $wanted = $product === null || $product === '' ? null : Products::requested($product);

        $tx = $this->apple->transaction($transactionId);
        if (($tx['bundleId'] ?? null) !== $this->apple->bundleId) {
            throw new Error(403, 'appstore.bundle', 'Bu satın alma başka bir uygulamaya ait.');
        }
        if (($tx['type'] ?? null) !== AppStore::AUTO_RENEWABLE) {
            throw new Error(400, 'appstore.type', 'Bu satın alma bir Vernuko aboneliği değil.');
        }
        $program = $this->products[(string) ($tx['productId'] ?? '')] ?? null;
        if ($program === null) {
            throw new Error(400, 'appstore.product', 'Bu App Store ürünü bir Vernuko lisansı değil.');
        }
        $original = (string) ($tx['originalTransactionId'] ?? '');
        $expiresMs = $tx['expiresDate'] ?? null;
        $expires = is_int($expiresMs) || is_float($expiresMs) ? intdiv((int) $expiresMs, 1000) : 0;
        if (preg_match('/^[0-9]{1,30}$/D', $original) !== 1 || $expires <= 0) {
            throw new Error(502, 'appstore.verify', "App Store'dan gelen satın alma bilgisi eksik.");
        }
        $ref = 'appstore:' . $original . ':' . $program;

        // A refund is applied whichever program's app sends it.
        if (isset($tx['revocationDate'])) {
            $stopped = $this->revoke($ref, $expires, $transactionId);
            throw new Error(403, 'appstore.revoked', 'Bu App Store satın alması Apple tarafından iade edildi veya iptal edildi.' . ($stopped ? ' Bu aboneliğin lisansı durduruldu; verileriniz silinmez.' : ''));
        }
        if ($wanted !== null && $wanted !== $program) {
            throw new Error(409, 'license.wrong_product', 'Bu satın alma ' . Products::name($program) . ' içindir; ' . Products::name($wanted) . ' için kullanılamaz.');
        }
        $grant = $this->grantRow($ref);
        if (($tx['isUpgraded'] ?? false) === true) {
            // Apple says the subscription went on as another product: where it is now decides what this license is worth.
            if ($grant !== null && $grant['reverted_at'] === null) {
                $this->sync($this->issuer->license((string) $grant['license_ids']), true);
            }
            throw new Error(409, 'appstore.upgraded', 'Bu abonelik başka bir Vernuko aboneliğiyle değiştirildi; yeni aboneliğin satın alma bilgisiyle tekrar deneyin.');
        }
        // An ended period grants nothing; a license a later period already extended is still activated below.
        $licenseId = $expires > $this->issuer->now()
            ? $this->record($ref, $program, $expires, $transactionId, $original, (string) ($tx['environment'] ?? ''))
            : ($grant['license_ids'] ?? null);
        if ($licenseId === null) {
            throw new Error(403, 'appstore.expired', 'App Store aboneliğinin süresi ' . gmdate('d.m.Y', $expires) . ' tarihinde doldu. Verileriniz silinmez; aboneliği yeniledikten sonra tekrar deneyin.');
        }
        $licenseId = (string) $licenseId;
        // The transaction the app holds need not be the subscription's last word: a later period may be refunded, or
        // the subscription may be on another program now. Without this an old transaction would get around both.
        $this->sync($this->issuer->license($licenseId));

        try {
            return $this->issuer->activate($this->issuer->keyFor($licenseId), $deviceHash, $machineLabel, $program);
        } catch (Error $e) {
            if ($e->errorCode === 'license.seats') {
                $freeAt = $this->issuer->staleSeatFreeAt($licenseId);
                throw new Error(409, 'license.seats', 'Bu App Store aboneliği ' . self::DEVICES . ' cihazda (ör. iPhone ve iPad) kullanılır ve şu an iki cihazda etkin. Kullanmadığınız cihazda lisansı kaldırın.'
                    . ($freeAt === null ? '' : ' Cihaz elinizde değilse (kayboldu, değiştirildi): hiç açılmayan cihazın yeri ' . gmdate('d.m.Y', $freeAt) . ' tarihinde kendiliğinden boşalır; o tarihten sonra burada tekrar deneyin.')
                    . ' Sorun sürerse destekle iletişime geçin.');
            }
            throw $e;
        }
    }

    /**
     * Brings an App Store license up to date with Apple without the app sending anything (v1/refresh and purchase()):
     * a refund or revocation stops it, a renewal moves its end, and when the subscription went on as another program
     * of its group the program it left ends. Apple is asked at most once per CHECK_INTERVAL per license ($force: now).
     * When Apple cannot be asked, or its answer does not verify, nothing changes and the next call asks again: an
     * outage never locks a paying customer out.
     */
    public function sync(array $license, bool $force = false): void
    {
        if (($license['source'] ?? null) !== self::SOURCE) {
            return;
        }
        $sandbox = !empty($license['sandbox']);
        $due = $force || (int) ($license['store_checked_at'] ?? 0) <= $this->issuer->now() - self::CHECK_INTERVAL;
        // A sandbox license is only known to Apple's sandbox host; with the sandbox turned off it just runs out.
        $original = $due && ($this->apple->allowSandbox || !$sandbox) ? $this->subscriptionOf((string) $license['id']) : null;
        if ($original === null) {
            return;
        }
        try {
            $latest = $this->latest($original, $sandbox ? 'Sandbox' : 'Production');
        } catch (\RuntimeException) {
            return;
        }
        if ($latest !== null) {
            $this->apply($original, $latest);
        }
    }

    /**
     * Apple's latest transaction of the subscription, or null when Apple's (verified) answer does not hold a
     * subscription of this app with that originalTransactionId.
     * @return array<string,mixed>|null
     */
    private function latest(string $original, string $environment): ?array
    {
        foreach ($this->apple->subscriptions($original, $environment) as $tx) {
            if ((string) ($tx['originalTransactionId'] ?? '') === $original && ($tx['bundleId'] ?? null) === $this->apple->bundleId && ($tx['type'] ?? null) === AppStore::AUTO_RENEWABLE) {
                return $tx;
            }
        }
        return null;
    }

    /**
     * $latest (Apple's latest transaction of the subscription) applied to every license the subscription has had: one
     * per program it was ever on. Only the program of $latest can be paid for now.
     */
    private function apply(string $original, array $latest): void
    {
        $id = (string) ($latest['transactionId'] ?? '');
        $transactionId = preg_match('/^[0-9]{1,30}$/D', $id) === 1 ? $id : '?';
        $expiresMs = $latest['expiresDate'] ?? null;
        $expires = is_int($expiresMs) || is_float($expiresMs) ? intdiv((int) $expiresMs, 1000) : 0;
        $program = $this->products[(string) ($latest['productId'] ?? '')] ?? null;
        $this->db->transaction(function () use ($original, $latest, $transactionId, $expires, $program): void {
            foreach ($this->subscriptionGrants($original) as $grant) {
                $ref = (string) $grant['grant_key'];
                $own = substr($ref, strlen("appstore:$original:"));
                $live = $grant['reverted_at'] === null;
                if ($program === null) {
                    // Not a product this site sells (yet): no reason to stop anything; the license runs out by itself.
                } elseif ($program !== $own) {
                    if ($live) {
                        $this->issuer->revokeOrder($ref, 'App Store: abonelik ' . Products::name($program) . " programına geçti (Apple'daki son işlem $transactionId); bu programın lisansı bitti");
                    }
                } elseif (isset($latest['revocationDate'])) {
                    if ($live) {
                        $this->issuer->revokeOrder($ref, "App Store: Apple işlemi $transactionId iade etti/iptal etti");
                    }
                } elseif ($expires > $this->issuer->now()) {
                    $this->record($ref, $own, $expires, $transactionId, $original, (string) ($latest['environment'] ?? ''));
                }
                $this->db->execute('UPDATE {licenses} SET store_checked_at = ? WHERE id = ?', [$this->issuer->now(), (string) $grant['license_ids']]);
            }
        });
    }

    /**
     * First purchase: a new license ending at Apple's date. Later (a renewal, or the same transaction again): the end
     * moves to Apple's date if that is later, never earlier. A new paid period after a refund, or after the
     * subscription came back from another program, reactivates the license.
     * A license that appears or comes back while another program's license of the same subscription is still running
     * is marked as not yet checked with Apple (store_checked_at NULL): the next sync() asks at once which of the two
     * the subscription pays for.
     */
    private function record(string $ref, string $program, int $expires, string $transactionId, string $original, string $environment): string
    {
        $work = function () use ($ref, $program, $expires, $transactionId, $original, $environment): string {
            $grant = $this->grantRow($ref);
            $alone = array_filter($this->subscriptionGrants($original), static fn (array $g) => $g['grant_key'] !== $ref && $g['reverted_at'] === null) === [];
            if ($grant === null) {
                $days = max(1, (int) ceil(($expires - $this->issuer->now()) / 86400));
                $sandbox = $environment === 'Sandbox';
                $name = $sandbox ? 'App Store deneme alımı (Sandbox)' : 'App Store müşterisi';
                $this->issuer->grant($ref, $ref, null, 'new', self::EDITION, self::DEVICES, $days, 1, null, $name, null, null, self::SOURCE, $program);
                $licenseId = (string) $this->grantRow($ref)['license_ids'];
                // Apple's period end to the second (grant() counts whole days). The sandbox mark shortens the tolerance
                // (Issuer::effectiveEnd) and shows in the admin list.
                $this->db->execute('UPDATE {licenses} SET paid_until = ?, note = ?, sandbox = ?, store_checked_at = ? WHERE id = ?',
                    [$expires, "App Store originalTransactionId $original ($environment)", $sandbox ? 1 : 0, $alone ? $this->issuer->now() : null, $licenseId]);
                $this->issuer->audit('appstore.purchase', $licenseId, "App Store $environment: işlem $transactionId, dönem sonu " . gmdate('Y-m-d H:i', $expires) . ' UTC');
                return $licenseId;
            }
            $licenseId = (string) $grant['license_ids'];
            if ($grant['reverted_at'] !== null) {
                $this->db->execute('UPDATE {grants} SET reverted_at = NULL WHERE grant_key = ?', [$ref]);
                if (!$alone) {
                    $this->db->execute('UPDATE {licenses} SET store_checked_at = NULL WHERE id = ?', [$licenseId]);
                }
                $this->issuer->audit('appstore.reactivated', $licenseId, "App Store: yeni ödenmiş dönem, lisans yeniden açıldı (işlem $transactionId)");
            }
            $this->issuer->extendUntil($licenseId, $expires, "App Store işlem $transactionId");
            return $licenseId;
        };
        try {
            return $this->db->transaction($work);
        } catch (Error $e) {
            throw $e;
        } catch (\RuntimeException) {
            // The same new purchase sent twice at once (StoreKit's purchase result and its update listener): the other
            // request created the license first (unique grant key); this one uses it.
            return $this->db->transaction($work);
        }
    }

    /**
     * A refunded/revoked transaction stops the subscription's license (Issuer::revokeOrder) when it paid for the latest
     * known period; a refund of an older period leaves a later paid one alone. True when the license is now stopped.
     */
    private function revoke(string $ref, int $expires, string $transactionId): bool
    {
        return $this->db->transaction(function () use ($ref, $expires, $transactionId): bool {
            $grant = $this->grantRow($ref);
            if ($grant === null) {
                return false;
            }
            if ($grant['reverted_at'] !== null) {
                return true;
            }
            if ($expires >= (int) $this->issuer->license((string) $grant['license_ids'])['paid_until']) {
                $this->issuer->revokeOrder($ref, "App Store: Apple işlemi $transactionId iade etti/iptal etti");
                return true;
            }
            return false;
        });
    }

    /** @return array{license_ids:string,reverted_at:mixed}|null */
    private function grantRow(string $ref): ?array
    {
        return $this->db->rows('SELECT license_ids, reverted_at FROM {grants} WHERE grant_key = ?', [$ref])[0] ?? null;
    }

    /**
     * The grant rows of one subscription: one per program it has been on.
     * @return array<int,array{grant_key:string,license_ids:string,reverted_at:mixed}>
     */
    private function subscriptionGrants(string $original): array
    {
        return $this->db->rows('SELECT grant_key, license_ids, reverted_at FROM {grants} WHERE grant_key LIKE ? ORDER BY grant_key', ["appstore:$original:%"]);
    }

    /** The subscription (Apple's originalTransactionId) a license belongs to, from its grant key; null when it has none. */
    private function subscriptionOf(string $licenseId): ?string
    {
        $row = $this->db->rows('SELECT grant_key FROM {grants} WHERE license_ids = ? AND grant_key LIKE ?', [$licenseId, 'appstore:%'])[0] ?? null;
        return $row !== null && preg_match('/^appstore:([0-9]{1,30}):/', (string) $row['grant_key'], $m) === 1 ? $m[1] : null;
    }
}
