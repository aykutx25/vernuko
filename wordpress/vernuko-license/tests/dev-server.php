<?php
/**
 * Test/geliştirme sunucusu: eklentinin uç noktalarını WordPress olmadan sunar (php -S ... dev-server.php).
 * Adres yapısı WordPress'tekiyle aynı: /wp-json/vernuko/v1/... Yalnızca testler içindir; sitede kullanılmaz.
 *
 * Ortam değişkenleri: VK_DB (SQLite dosyası), VK_KEY (özel anahtar PEM dosyası), VK_SECRET (anahtar sırrı),
 * VK_CLOCK (saat dosyası: içinde unix zamanı; yoksa gerçek saat), VK_RELEASES (güncelleme dosyaları klasörü).
 *
 * App Store (POST /wp-json/vernuko/v1/appstore; v1/refresh de App Store lisansını günde bir Apple'a sorar), wp-config'teki
 * VERNUKO_APPSTORE_* sabitlerinin karşılıkları. İlk dördü yoksa uç nokta 503 appstore.not_configured döner. Bu sunucu
 * yalnızca test içindir: test modu (VERNUKO_APPSTORE_TEST_MODE) burada hep açıktır, yani VK_APPSTORE_API_BASE ve
 * VK_APPSTORE_ROOT_CA yazıldıysa kullanılır.
 *   VK_APPSTORE_ISSUER_ID     Issuer ID
 *   VK_APPSTORE_KEY_ID        In-App Purchase anahtarının Key ID'si (JWT "kid")
 *   VK_APPSTORE_PRIVATE_KEY   .p8 dosyasının yolu (ya da PEM metni): ECDSA P-256, PKCS#8 "BEGIN PRIVATE KEY"
 *   VK_APPSTORE_BUNDLE_ID     uygulamanın bundle id'si (JWT "bid", işlemdeki bundleId bununla karşılaştırılır)
 *   VK_APPSTORE_ALLOW_SANDBOX isteğe bağlı; "0"/"false" sandbox'ı kapatır (varsayılan açık)
 *   VK_APPSTORE_API_BASE      sahte Apple sunucusu, ör. http://127.0.0.1:8124 — üretim istekleri {base}/inApps/v1/…,
 *                             sandbox istekleri {base}/sandbox/inApps/v1/… adresine gider (yoksa gerçek Apple sunucuları)
 *   VK_APPSTORE_ROOT_CA       sahte zincirin kök sertifikası (PEM dosyası); yalnızca VK_APPSTORE_API_BASE ile geçerli
 * Sahte Apple sunucusu hazır: tests/fake-apple-server.php (kendi başındaki açıklamaya bakın).
 */

require __DIR__ . '/../src/Core.php';
require __DIR__ . '/../src/AppStore.php';

use Vernuko\License\Api;
use Vernuko\License\AppStore;
use Vernuko\License\AppStoreSales;
use Vernuko\License\Issuer;
use Vernuko\License\PdoDb;
use Vernuko\License\Signer;

$db = new PdoDb(new PDO('sqlite:' . getenv('VK_DB')));
$db->createSchema();
$clockFile = getenv('VK_CLOCK') ?: '';
$clock = static fn (): int => $clockFile !== '' && is_file($clockFile) ? (int) trim(file_get_contents($clockFile)) : time();
$issuer = new Issuer($db, Signer::fromPem(file_get_contents(getenv('VK_KEY')), 'test-php'), getenv('VK_SECRET'), clock: $clock);

$path = parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH);
$prefix = '/wp-json/vernuko/';
header('Content-Type: application/json; charset=utf-8');
if (!str_starts_with($path, $prefix)) {
    http_response_code(404);
    echo json_encode(['code' => 'rest_no_route', 'message' => 'Yok']);
    return;
}

$route = substr($path, strlen($prefix));
$body = json_decode(file_get_contents('php://input') ?: '[]', true) ?: [];

// Yalnızca testler: lisans oluşturma (sitede bu, WooCommerce siparişi veya yönetici ekranıdır).
if ($route === 'test/create') {
    echo json_encode($issuer->createLicense($body['name'] ?? 'Test', $body['email'] ?? null, null, 'Standart', (int) ($body['devices'] ?? 1), (int) ($body['days'] ?? 365), 'test', null, [], null, (string) ($body['product'] ?? 'vernuko-desktop')));
    return;
}

if (str_starts_with($route, 'v1/updates/feed/')) {
    $permission = $issuer->updatePermission($_SERVER['HTTP_X_VERNUKO_ACTIVATION'] ?? null, $_SERVER['HTTP_X_VERNUKO_DEVICE'] ?? null);
    $file = Api::safeReleaseFile(getenv('VK_RELEASES') ?: '', substr($route, strlen('v1/updates/feed/')));
    if (!$permission['allowed'] || $file === null) {
        http_response_code($permission['allowed'] ? 404 : 403);
        echo json_encode(['code' => 'updates.not_allowed', 'message' => $permission['message']]);
        return;
    }
    header('Content-Type: application/octet-stream');
    readfile($file);
    return;
}

// Built only when a request needs it (v1/appstore, or v1/refresh of an App Store license).
$appStore = static function () use ($db, $issuer, $clock): ?AppStoreSales {
    $env = static fn (string $name): ?string => ($v = getenv($name)) === false || $v === '' ? null : $v;
    $apple = AppStore::fromSettings([
        'issuerId' => $env('VK_APPSTORE_ISSUER_ID'),
        'keyId' => $env('VK_APPSTORE_KEY_ID'),
        'privateKey' => $env('VK_APPSTORE_PRIVATE_KEY'),
        'bundleId' => $env('VK_APPSTORE_BUNDLE_ID'),
        'allowSandbox' => $env('VK_APPSTORE_ALLOW_SANDBOX'),
        'testMode' => true,
        'apiBase' => $env('VK_APPSTORE_API_BASE'),
        'rootCertificate' => $env('VK_APPSTORE_ROOT_CA'),
    ], static function (string $url, array $headers, int $timeout = AppStore::TIMEOUT): array {
        $lines = [];
        foreach ($headers as $name => $value) {
            $lines[] = "$name: $value";
        }
        $context = stream_context_create(['http' => ['method' => 'GET', 'header' => implode("\r\n", $lines), 'ignore_errors' => true, 'timeout' => $timeout, 'follow_location' => 0]]);
        $response = @file_get_contents($url, false, $context);
        $status = preg_match('#^HTTP/\S+\s+(\d{3})#', $http_response_header[0] ?? '', $m) === 1 ? (int) $m[1] : 0;
        return [$status, $response === false ? '' : $response];
    }, $clock);
    return $apple === null ? null : new AppStoreSales($db, $issuer, $apple);
};

[$status, $response] = (new Api($issuer, $appStore))->handle($route, $body);
http_response_code($status);
echo json_encode($response, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
