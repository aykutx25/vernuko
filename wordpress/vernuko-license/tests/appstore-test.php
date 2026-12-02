<?php
/** App Store (iPhone/iPad) satın almaları: php tests/appstore-test.php — Apple yerine sahte sunucu, sahte zincir. */

require __DIR__ . '/../src/Core.php';
require __DIR__ . '/../src/AppStore.php';
require __DIR__ . '/appstore-fixtures.php';

use Vernuko\License\{Api, AppStore, AppStoreSales, Issuer, PdoDb, Products, Signer};

$failures = 0;
$count = 0;
function check(bool $ok, string $what): void
{
    global $failures, $count;
    $count++;
    if (!$ok) {
        $failures++;
        fwrite(STDERR, "FAIL: $what\n");
    }
}

/** Apple's real intermediate (www.apple.com/certificateauthority/AppleWWDRCAG6.cer): it must chain to the embedded root. */
const APPLE_WWDR_G6 = <<<'PEM'
    -----BEGIN CERTIFICATE-----
    MIIDFjCCApygAwIBAgIUIsGhRwp0c2nvU4YSycafPTjzbNcwCgYIKoZIzj0EAwMw
    ZzEbMBkGA1UEAwwSQXBwbGUgUm9vdCBDQSAtIEczMSYwJAYDVQQLDB1BcHBsZSBD
    ZXJ0aWZpY2F0aW9uIEF1dGhvcml0eTETMBEGA1UECgwKQXBwbGUgSW5jLjELMAkG
    A1UEBhMCVVMwHhcNMjEwMzE3MjAzNzEwWhcNMzYwMzE5MDAwMDAwWjB1MUQwQgYD
    VQQDDDtBcHBsZSBXb3JsZHdpZGUgRGV2ZWxvcGVyIFJlbGF0aW9ucyBDZXJ0aWZp
    Y2F0aW9uIEF1dGhvcml0eTELMAkGA1UECwwCRzYxEzARBgNVBAoMCkFwcGxlIElu
    Yy4xCzAJBgNVBAYTAlVTMHYwEAYHKoZIzj0CAQYFK4EEACIDYgAEbsQKC94PrlWm
    ZXnXgtxzdVJL8T0SGYngDRGpngn3N6PT8JMEb7FDi4bBmPhCnZ3/sq6PF/cGcKXW
    sL5vOteRhyJ45x3ASP7cOB+aao90fcpxSv/EZFbniAbNgZGhIhpIo4H6MIH3MBIG
    A1UdEwEB/wQIMAYBAf8CAQAwHwYDVR0jBBgwFoAUu7DeoVgziJqkipnevr3rr9rL
    JKswRgYIKwYBBQUHAQEEOjA4MDYGCCsGAQUFBzABhipodHRwOi8vb2NzcC5hcHBs
    ZS5jb20vb2NzcDAzLWFwcGxlcm9vdGNhZzMwNwYDVR0fBDAwLjAsoCqgKIYmaHR0
    cDovL2NybC5hcHBsZS5jb20vYXBwbGVyb290Y2FnMy5jcmwwHQYDVR0OBBYEFD8v
    lCNR01DJmig97bB85c+lkGKZMA4GA1UdDwEB/wQEAwIBBjAQBgoqhkiG92NkBgIB
    BAIFADAKBggqhkjOPQQDAwNoADBlAjBAXhSq5IyKogMCPtw490BaB677CaEGJXuf
    QB/EqZGd6CSjiCtOnuMTbXVXmxxcxfkCMQDTSPxarZXvNrkxU3TkUMI33yzvFVVR
    T4wxWJC994OsdcZ4+RGNsYDyR5gmdr0nDGg=
    -----END CERTIFICATE-----
    PEM;

const BUNDLE = 'com.vernuko.app';
const PROD = 'https://api.storekit.apple.com/inApps/v1/transactions/';
const SANDBOX = 'https://api.storekit-sandbox.apple.com/inApps/v1/transactions/';

$now = 1796112000; // 2026-12-01T08:00:00Z (the license clock; Apple's signedDate is the real time, like Apple's own)
$clock = static function () use (&$now): int {
    return $now;
};
[$licensePem, $licensePublic] = Signer::generate();
$db = new PdoDb(new PDO('sqlite::memory:'));
$db->createSchema();
$issuer = new Issuer($db, Signer::fromPem($licensePem, 'k1'), random_bytes(32), clock: $clock);
$devA = '0123456789abcdef0123456789abcdef';
$devB = 'fedcba9876543210fedcba9876543210';
$devC = 'aaaabbbbccccddddeeeeffff00001111';

// ---------------- Fake Apple: transactions per environment, Apple's errors, our token checked on every call.
$chain = FakeApple::chain();
[$p8] = Signer::generate(); // the App Store Connect In-App Purchase key (.p8 = PKCS#8 PEM, P-256)
$p8Public = openssl_pkey_get_public(openssl_pkey_get_details(openssl_pkey_get_private($p8))['key']);
$store = ['Production' => [], 'Sandbox' => []];
$calls = [];
$forced = null;   // [status, body] answered to every call
$forge = null;    // fn(array $payload): string — replaces Apple's signedTransactionInfo
$get = static function (string $url, array $headers) use (&$store, &$calls, &$forced, &$forge, $chain, $p8Public): array {
    $calls[] = $url;
    if ($forced !== null) {
        return $forced;
    }
    if (FakeApple::tokenClaims($headers['Authorization'] ?? '', $p8Public) === null) {
        return [401, ''];
    }
    if (preg_match('#^https://api\.storekit(-sandbox)?\.apple\.com/inApps/v1/transactions/([0-9]+)$#', $url, $m) !== 1) {
        return [404, ''];
    }
    $environment = $m[1] === '' ? 'Production' : 'Sandbox';
    $tx = $store[$environment][$m[2]] ?? null;
    if ($tx === null) {
        return [404, '{"errorCode":4040010,"errorMessage":"Transaction id not found."}'];
    }
    $tx += ['environment' => $environment, 'signedDate' => time() * 1000];
    return [200, json_encode(['signedTransactionInfo' => $forge !== null ? $forge($tx) : FakeApple::jws($tx, $chain)])];
};
$appleWith = static fn (array $over = []) => new AppStore($over['issuer'] ?? '57246542-96fe-1a63-e053-0824d011072a', '2X9R4HXF34',
    openssl_pkey_get_private($over['key'] ?? $p8), BUNDLE, $get, $over['sandbox'] ?? true, $over['base'] ?? null, $over['root'] ?? $chain['root'], $clock);
$apple = $appleWith();
$sales = new AppStoreSales($db, $issuer, $apple);
$api = new Api($issuer, $sales);

$ms = static fn (int $unix): int => $unix * 1000;
$tx = static function (string $id, array $over = []) use (&$now, $ms): array {
    return $over + [
        'transactionId' => $id, 'originalTransactionId' => $id, 'webOrderLineItemId' => '2000000099999999', 'bundleId' => BUNDLE,
        'productId' => 'vernuko.stok.yillik', 'subscriptionGroupIdentifier' => '21000001', 'purchaseDate' => $ms($now - 60),
        'originalPurchaseDate' => $ms($now - 60), 'expiresDate' => $ms($now + 365 * 86400), 'quantity' => 1, 'type' => 'Auto-Renewable Subscription',
        'inAppOwnershipType' => 'PURCHASED', 'transactionReason' => 'PURCHASE', 'storefront' => 'TUR', 'storefrontId' => '143480', 'price' => 1499000, 'currency' => 'TRY',
    ];
};
$send = static function (string $transactionId, string $device, ?string $product = null, ?string $label = null) use (&$api, &$calls): array {
    $calls = [];
    $body = ['transactionId' => $transactionId, 'deviceHash' => $device] + ($product !== null ? ['product' => $product] : []) + ($label !== null ? ['machineLabel' => $label] : []);
    return $api->handle('v1/appstore', $body);
};
$doc = static fn (array $reply): array => json_decode(base64_decode(strtr(json_decode($reply['license'], true)['payload'], '-_', '+/')), true);
$appStoreLicenses = static fn (): array => $db->rows("SELECT * FROM {licenses} WHERE source = 'appstore' ORDER BY created_at, id");

// ---------------- Bearer token (JWT) for Apple
$token = $apple->token();
[$h, $p, $s] = explode('.', $token);
$dec = static fn (string $v) => json_decode(base64_decode(strtr($v, '-_', '+/')), true);
check($dec($h) === ['alg' => 'ES256', 'kid' => '2X9R4HXF34', 'typ' => 'JWT'], 'JWT başlığı: alg ES256, kid, typ JWT');
$claims = $dec($p);
check($claims['iss'] === '57246542-96fe-1a63-e053-0824d011072a' && $claims['aud'] === 'appstoreconnect-v1' && $claims['bid'] === BUNDLE, 'JWT gövdesi: iss, aud, bid');
check($claims['iat'] === $now && $claims['exp'] > $claims['iat'] && $claims['exp'] - $claims['iat'] <= 20 * 60, 'JWT süresi 20 dakikayı geçmez');
check(strlen(base64_decode(strtr($s, '-_', '+/') . '==')) === 64, 'JWT imzası 64 bayt (r||s, JOSE)');
check(FakeApple::tokenClaims("Bearer $token", $p8Public) !== null, 'JWT imzası .p8 anahtarının açık anahtarıyla doğrulanıyor');
check(FakeApple::tokenClaims('Bearer ' . $h . '.' . Signer::b64url(json_encode(['bid' => 'baska'] + $claims)) . '.' . $s, $p8Public) === null, 'değiştirilmiş JWT doğrulanmıyor');
$roundTrip = true;
for ($i = 0; $i < 40; $i++) { // r or s with the high bit set, or shorter than 32 bytes, must survive DER → r||s → DER
    openssl_sign("m$i", $der, openssl_pkey_get_private($p8), OPENSSL_ALGO_SHA256);
    $roundTrip = $roundTrip && openssl_verify("m$i", AppStore::p1363ToDer(Signer::derToP1363($der)), $p8Public, OPENSSL_ALGO_SHA256) === 1;
}
check($roundTrip, 'DER ↔ r||s dönüşümü 40 imzada doğru');

// ---------------- The embedded root is Apple's, and Apple's real intermediate chains to it
check(openssl_x509_fingerprint(AppStore::APPLE_ROOT_CA_G3, 'sha256') === '63343abfb89a6a03ebb57e9b3f5fa7be7c4f5c756f3017b3a8c488c3653e9179', 'gömülü kök: Apple Root CA - G3 parmak izi');
$g6 = openssl_x509_parse(APPLE_WWDR_G6);
check(openssl_x509_verify(APPLE_WWDR_G6, AppStore::APPLE_ROOT_CA_G3) === 1 && isset($g6['extensions'][AppStore::INTERMEDIATE_MARKER]) && str_contains($g6['extensions']['basicConstraints'], 'CA:TRUE'),
    "Apple'ın gerçek WWDR G6 ara sertifikası gömülü köke bağlanıyor ve işaret uzantısını taşıyor");

// ---------------- New purchase → license + the same document as v1/activate
$store['Production']['2000000000000001'] = $tx('2000000000000001');
$expires = $now + 365 * 86400;
[$st, $r] = $send('2000000000000001', $devA, Products::STOK, 'iPhone');
check($st === 200 && array_keys($r) === ['license', 'activationId'], 'yeni satın alma 200; yanıt v1/activate ile aynı alanlar');
check($calls === [PROD . '2000000000000001'], 'önce yalnızca üretim sunucusu soruldu');
$d = $doc($r);
check($d['prd'] === Products::STOK && $d['ed'] === 'App Store' && $d['max'] === 2 && $d['dev'] === $devA && $d['aid'] === $r['activationId'], 'belge: program, paket, 2 cihaz, cihaz');
check($d['exp'] === Issuer::iso($expires + 7 * 86400) && $d['rfr'] === Issuer::iso($now + 7 * 86400) && $d['grace'] === 14, 'belge: Apple dönem sonu + 7 gün tolerans (masaüstü kuralı)');
$sig = base64_decode(strtr(json_decode($r['license'], true)['sig'], '-_', '+/'));
$pub = openssl_pkey_get_public("-----BEGIN PUBLIC KEY-----\n" . chunk_split($licensePublic, 64, "\n") . "-----END PUBLIC KEY-----\n");
check(openssl_verify(json_decode($r['license'], true)['payload'], AppStore::p1363ToDer($sig), $pub, OPENSSL_ALGO_SHA256) === 1, 'belge lisans anahtarıyla imzalı (masaüstüyle aynı doğrulama)');
$rows = $appStoreLicenses();
$lic = $rows[0] ?? [];
check(count($rows) === 1 && $lic['product'] === Products::STOK && $lic['edition'] === 'App Store' && (int) $lic['max_devices'] === 2 && $lic['status'] === 'active', 'lisans: Stok, App Store, 2 cihaz');
check((int) $lic['paid_until'] === $expires && $lic['customer_email'] === null && $lic['user_id'] === null && $lic['customer_name'] === 'App Store müşterisi', 'lisans Apple dönem sonunda biter; kişisel veri yok');
check(str_contains((string) $lic['note'], '2000000000000001') && count($issuer->licenses('2000000000000001')) === 1, 'yönetimde originalTransactionId ile aranır');
check($db->rows('SELECT grant_key, order_ref FROM {grants} WHERE license_ids = ?', [$lic['id']]) === [['grant_key' => 'appstore:2000000000000001:vernuko-stok', 'order_ref' => 'appstore:2000000000000001:vernuko-stok']], 'satış kaydı: appstore:<originalTransactionId>:<program>');

// Same transaction again: no second license, same activation
[$st, $again] = $send('2000000000000001', $devA, Products::STOK);
check($st === 200 && $again['activationId'] === $r['activationId'] && count($appStoreLicenses()) === 1, 'aynı işlem tekrar: aynı lisans, aynı etkinleştirme');
[$st, $noProduct] = $send('2000000000000001', $devA);
check($st === 200 && $doc($noProduct)['prd'] === Products::STOK, 'program söylenmezse satın alınan program');

// Two devices: iPhone and iPad; a third is refused with App Store wording
[$st, $ipad] = $send('2000000000000001', $devB, Products::STOK, 'iPad');
check($st === 200 && $ipad['activationId'] !== $r['activationId'], 'ikinci cihaz (iPad) etkinleşir');
[$st, $e] = $send('2000000000000001', $devC, Products::STOK);
check($st === 409 && $e['code'] === 'license.seats' && str_contains($e['message'], 'iPhone ve iPad'), 'üçüncü cihaz 409 license.seats, cihaz diliyle mesaj');
[$st, $refreshed] = $api->handle('v1/refresh', ['activationId' => $ipad['activationId'], 'deviceHash' => $devB, 'product' => Products::STOK]);
check($st === 200 && $doc($refreshed)['exp'] === $d['exp'], 'v1/refresh App Store lisansıyla değişmeden çalışır');

// Renewal: a later transaction of the same subscription extends to Apple's new date; an older one never shortens
$renewedUntil = $expires + 365 * 86400;
$store['Production']['2000000000000002'] = $tx('2000000000000002', ['originalTransactionId' => '2000000000000001', 'transactionReason' => 'RENEWAL', 'purchaseDate' => $ms($expires), 'expiresDate' => $ms($renewedUntil)]);
[$st, $renewed] = $send('2000000000000002', $devA, Products::STOK);
check($st === 200 && (int) $issuer->license($lic['id'])['paid_until'] === $renewedUntil && $doc($renewed)['exp'] === Issuer::iso($renewedUntil + 7 * 86400), 'yenileme: lisans Apple\'ın yeni tarihine uzar');
check(count($appStoreLicenses()) === 1 && $renewed['activationId'] === $r['activationId'], 'yenileme yeni lisans açmaz');
[$st] = $send('2000000000000001', $devA, Products::STOK);
check($st === 200 && (int) $issuer->license($lic['id'])['paid_until'] === $renewedUntil, 'eski işlem tekrar gelince süre kısalmaz');

// ---------------- Refused purchases (nothing is created)
[$st, $e] = $send('2000000000000001', $devC, Products::RANDEVU);
check($st === 409 && $e['code'] === 'license.wrong_product' && $e['message'] === 'Bu satın alma Vernuko Stok içindir; Vernuko Randevu için kullanılamaz.', 'başka programın satın alması: açık mesaj');
$store['Production']['2000000000000010'] = $tx('2000000000000010', ['bundleId' => 'com.baska.uygulama']);
[$st, $e] = $send('2000000000000010', $devC);
check($st === 403 && $e['code'] === 'appstore.bundle', 'başka uygulamanın satın alması reddedilir');
$store['Production']['2000000000000011'] = $tx('2000000000000011', ['productId' => 'vernuko.tema.paketi']);
[$st, $e] = $send('2000000000000011', $devC);
check($st === 400 && $e['code'] === 'appstore.product', 'bilinmeyen ürün reddedilir');
$store['Production']['2000000000000012'] = $tx('2000000000000012', ['type' => 'Non-Consumable']);
[$st, $e] = $send('2000000000000012', $devC);
check($st === 400 && $e['code'] === 'appstore.type', 'abonelik olmayan satın alma reddedilir');
$store['Production']['2000000000000013'] = $tx('2000000000000013', ['expiresDate' => $ms($now - 3600)]);
[$st, $e] = $send('2000000000000013', $devC);
check($st === 403 && $e['code'] === 'appstore.expired' && str_contains($e['message'], 'silinmez'), 'süresi dolmuş abonelik lisans açmaz');
$store['Production']['2000000000000014'] = $tx('2000000000000014', ['isUpgraded' => true]);
[$st, $e] = $send('2000000000000014', $devC);
check($st === 409 && $e['code'] === 'appstore.upgraded', 'yükseltilmiş (değiştirilmiş) abonelik lisans açmaz');
[$st, $e] = $send('12ab', $devC);
check($st === 400 && $e['code'] === 'appstore.transaction' && $calls === [], 'bozuk işlem numarası Apple\'a sorulmadan 400');
[$st, $e] = $send('2000000000000001', 'kisa');
check($st === 400 && $e['code'] === 'request.device' && $calls === [], 'cihaz bilgisi yoksa Apple\'a sorulmaz');
[$st, $e] = $send('2000000000000001', $devC, 'vernuko-yok');
check($st === 400 && $e['code'] === 'license.product', 'bilinmeyen program 400');
check(count($appStoreLicenses()) === 1, 'reddedilen satın almalar lisans açmadı');

// ---------------- Refund (revocationDate): license stopped; a new purchase after it reactivates
$store['Production']['2000000000000100'] = $tx('2000000000000100', ['productId' => 'vernuko.randevu.yillik']);
[$st, $randevu] = $send('2000000000000100', $devA, Products::RANDEVU);
$refundedId = $doc($randevu)['lid'];
check($st === 200 && $doc($randevu)['prd'] === Products::RANDEVU, 'Randevu aboneliği → Randevu lisansı');
$store['Production']['2000000000000100']['revocationDate'] = $ms($now + 3600);
$store['Production']['2000000000000100']['revocationReason'] = 0;
$now += 7200;
[$st, $e] = $send('2000000000000100', $devA, Products::RANDEVU);
check($st === 403 && $e['code'] === 'appstore.revoked' && str_contains($e['message'], 'durduruldu'), 'iade edilen işlem: hata ve "lisans durduruldu"');
check($issuer->license($refundedId)['status'] === 'cancelled' && (int) $issuer->license($refundedId)['paid_until'] === $now, 'iade: lisans hemen biter (revokeOrder)');
[$st, $e] = $api->handle('v1/refresh', ['activationId' => $randevu['activationId'], 'deviceHash' => $devA]);
check($st === 403 && $e['code'] === 'license.ended', 'iadeden sonra v1/refresh yeni belge vermez');
[$st, $e] = $send('2000000000000100', $devA);
check($st === 403 && $e['code'] === 'appstore.revoked' && $issuer->revokeOrder('appstore:2000000000000100:vernuko-desktop', 'x') === 0, 'iade tekrar gelince ikinci kez işlenmez');
$store['Production']['2000000000000101'] = $tx('2000000000000101', ['originalTransactionId' => '2000000000000100', 'productId' => 'vernuko.randevu.yillik', 'purchaseDate' => $ms($now), 'expiresDate' => $ms($now + 365 * 86400)]);
[$st, $back] = $send('2000000000000101', $devA, Products::RANDEVU);
check($st === 200 && $doc($back)['lid'] === $refundedId && $issuer->license($refundedId)['status'] === 'active' && (int) $issuer->license($refundedId)['paid_until'] === $now + 365 * 86400, 'iadeden sonra yeniden abone olan aynı lisansı geri alır');
[$st, $e] = $send('2000000000000100', $devA);
check($st === 403 && $e['code'] === 'appstore.revoked' && !str_contains($e['message'], 'durduruldu') && $issuer->license($refundedId)['status'] === 'active', 'eski dönemin iadesi sonradan ödenen dönemi durdurmaz');

// ---------------- Sandbox (App Review, TestFlight): production says 404, the sandbox has it
$store['Sandbox']['2000000000000200'] = $tx('2000000000000200', ['productId' => 'vernuko.servis.yillik', 'expiresDate' => $ms($now + 3600)]);
[$st, $sb] = $send('2000000000000200', $devC, Products::SERVIS, 'iPad (TestFlight)');
check($st === 200 && $calls === [PROD . '2000000000000200', SANDBOX . '2000000000000200'], 'üretimde 404 → sandbox\'ta tekrar soruldu');
$sbLicense = $issuer->license($doc($sb)['lid']);
check((int) $sbLicense['paid_until'] === $now + 3600 && str_contains($sbLicense['customer_name'], 'Sandbox') && str_contains((string) $sbLicense['note'], 'Sandbox'), 'sandbox lisansı Apple\'ın kısa dönemiyle biter ve öyle işaretlenir');
$noSandbox = new Api($issuer, new AppStoreSales($db, $issuer, $appleWith(['sandbox' => false])));
$calls = [];
[$st, $e] = $noSandbox->handle('v1/appstore', ['transactionId' => '2000000000000200', 'deviceHash' => $devC]);
check($st === 404 && $e['code'] === 'appstore.not_found' && $calls === [PROD . '2000000000000200'], 'sandbox kapalıyken sandbox satın alması kabul edilmez');
[$st, $e] = $send('2000000000000999', $devC);
check($st === 404 && $e['code'] === 'appstore.not_found' && count($calls) === 2, 'iki ortamda da olmayan işlem 404');
$store['Production']['2000000000000201'] = $tx('2000000000000201', ['environment' => 'Sandbox']);
[$st, $e] = $send('2000000000000201', $devC);
check($st === 502 && $e['code'] === 'appstore.verify', 'üretim sunucusundan gelen sandbox işlemi reddedilir');

// ---------------- Apple's errors
$calls = [];
[$st, $e] = (new Api($issuer, new AppStoreSales($db, $issuer, $appleWith(['key' => Signer::generate()[0]]))))->handle('v1/appstore', ['transactionId' => '2000000000000001', 'deviceHash' => $devA]);
check($st === 503 && $e['code'] === 'appstore.auth' && count($calls) === 1, 'Apple JWT\'yi reddedince (401) sunucu ayarı hatası, sandbox denenmez');
foreach ([[500, 502, 'appstore.unavailable'], [429, 502, 'appstore.unavailable'], [0, 502, 'appstore.unavailable'], [400, 400, 'appstore.transaction']] as [$appleStatus, $want, $code]) {
    $forced = [$appleStatus, ''];
    [$st, $e] = $send('2000000000000001', $devA);
    check($st === $want && $e['code'] === $code, "Apple $appleStatus → $want $code");
}
$forced = [200, '{"beklenmeyen":true}'];
[$st, $e] = $send('2000000000000001', $devA);
check($st === 502 && $e['code'] === 'appstore.verify', 'signedTransactionInfo olmayan yanıt reddedilir');
$forced = null;

// ---------------- Forged or broken signatures: nothing passes without Apple's chain and a valid signature
$otherChain = FakeApple::chain();
$plainChain = FakeApple::chain(false);
$forgeries = [
    'başka kökten zincir' => static fn (array $t) => FakeApple::jws($t, $otherChain),
    'başka ara sertifikanın imzaladığı yaprak' => static fn (array $t) => FakeApple::jws($t, $chain, [FakeApple::x5c($otherChain)[0], FakeApple::x5c($chain)[1], FakeApple::x5c($chain)[2]], $otherChain['leafKey']),
    'yaprağa ait olmayan anahtarla imza' => static fn (array $t) => FakeApple::jws($t, $chain, null, $otherChain['leafKey']),
    'imzadan sonra değiştirilmiş içerik' => static function (array $t) use ($chain) {
        [$hh, , $ss] = explode('.', FakeApple::jws($t, $chain));
        return $hh . '.' . Signer::b64url(json_encode(['expiresDate' => $t['expiresDate'] + 86400000 * 3650] + $t)) . '.' . $ss;
    },
    'iki sertifikalı x5c' => static fn (array $t) => FakeApple::jws($t, $chain, array_slice(FakeApple::x5c($chain), 0, 2)),
    'yaprak ile ara sertifikanın yeri değişmiş' => static fn (array $t) => FakeApple::jws($t, $chain, [FakeApple::x5c($chain)[1], FakeApple::x5c($chain)[0], FakeApple::x5c($chain)[2]]),
    'sertifikaların süresi bittikten sonra imza tarihi' => static fn (array $t) => FakeApple::jws(['signedDate' => (time() + 20 * 365 * 86400) * 1000] + $t, $chain),
    'sertifikalardan önce imza tarihi' => static fn (array $t) => FakeApple::jws(['signedDate' => (time() - 2 * 86400) * 1000] + $t, $chain),
    'alg none' => static fn (array $t) => Signer::b64url('{"alg":"none"}') . '.' . Signer::b64url(json_encode($t)) . '.',
    'ES256 yerine başka biçim' => static fn (array $t) => 'abc.def',
];
foreach ($forgeries as $what => $f) {
    $forge = $f;
    [$st, $e] = $send('2000000000000001', $devA);
    check($st === 502 && $e['code'] === 'appstore.verify', "sahte yanıt reddedilir: $what");
}
$forge = static fn (array $t) => FakeApple::jws(['transactionId' => '2000000000000002'] + $t, $chain);
[$st, $e] = $send('2000000000000001', $devA);
check($st === 502 && $e['code'] === 'appstore.verify', 'başka işlemin bilgisi dönerse reddedilir');
// A chain made exactly like the accepted one, trusted root included, but without Apple's marker extensions.
$forge = static fn (array $t) => FakeApple::jws($t, $plainChain);
[$st, $e] = (new Api($issuer, new AppStoreSales($db, $issuer, $appleWith(['root' => $plainChain['root']]))))->handle('v1/appstore', ['transactionId' => '2000000000000001', 'deviceHash' => $devA]);
check($st === 502 && $e['code'] === 'appstore.verify', 'Apple işaret uzantıları (yaprak ve ara sertifika) olmayan zincir reddedilir');
$forge = null;
check((int) $issuer->license($lic['id'])['paid_until'] === $renewedUntil, 'sahte yanıtlar lisansı değiştirmedi');

// ---------------- Settings
check((new Api($issuer))->handle('v1/appstore', ['transactionId' => '2000000000000001', 'deviceHash' => $devA]) === [503, ['code' => 'appstore.not_configured', 'message' => 'App Store satışı bu sunucuda kurulu değil.']], 'ayar yoksa açık hata (503)');
$settings = ['issuerId' => 'iss', 'keyId' => 'KEY', 'privateKey' => $p8, 'bundleId' => BUNDLE];
check(AppStore::fromSettings($settings, $get) !== null, 'dört ayar varsa App Store kurulu');
foreach (array_keys($settings) as $missing) {
    check(AppStore::fromSettings(array_diff_key($settings, [$missing => 1]), $get) === null, "eksik ayar ($missing) → kurulu değil");
}
check(AppStore::fromSettings(['privateKey' => 'bozuk'] + $settings, $get) === null, 'okunamayan .p8 → kurulu değil');
$p8File = tempnam(sys_get_temp_dir(), 'vk-p8');
file_put_contents($p8File, $p8);
check(AppStore::fromSettings(['privateKey' => $p8File] + $settings, $get) !== null, '.p8 dosya yolu olarak da verilebilir');
unlink($p8File);
check(AppStore::fromSettings(['allowSandbox' => false] + $settings, $get)->allowSandbox === false && AppStore::fromSettings(['allowSandbox' => '0'] + $settings, $get)->allowSandbox === false
    && AppStore::fromSettings($settings, $get)->allowSandbox === true, 'sandbox varsayılan açık; false/"0" kapatır');
// A test root is ignored for the real Apple hosts: the test chain then fails Apple's root.
$realHosts = new Api($issuer, new AppStoreSales($db, $issuer, AppStore::fromSettings(['rootCertificate' => $chain['root'], 'privateKey' => $p8] + $settings, $get, $clock)));
[$st, $e] = $realHosts->handle('v1/appstore', ['transactionId' => '2000000000000001', 'deviceHash' => $devA]);
check($st === 502 && $e['code'] === 'appstore.verify', 'test kökü yalnızca test sunucusuyla geçerli; Apple sunucularında Apple kökü aranır');
// VERNUKO_APPSTORE_API_BASE: both hosts replaced; sandbox under /sandbox
$baseCalls = [];
$baseGet = static function (string $url, array $headers) use (&$baseCalls, $get): array {
    $baseCalls[] = $url;
    return $get(strtr($url, ['http://127.0.0.1:9/sandbox/' => 'https://api.storekit-sandbox.apple.com/', 'http://127.0.0.1:9/' => 'https://api.storekit.apple.com/']), $headers);
};
$viaBase = AppStore::fromSettings(['apiBase' => 'http://127.0.0.1:9/', 'rootCertificate' => $chain['root']] + $settings, $baseGet, $clock);
[$st] = (new Api($issuer, new AppStoreSales($db, $issuer, $viaBase)))->handle('v1/appstore', ['transactionId' => '2000000000000200', 'deviceHash' => $devC]);
check($st === 200 && $baseCalls === ['http://127.0.0.1:9/inApps/v1/transactions/2000000000000200', 'http://127.0.0.1:9/sandbox/inApps/v1/transactions/2000000000000200'], 'test adresi iki Apple sunucusunun yerine geçer (sandbox: /sandbox)');

// ---------------- Product mapping
check(AppStoreSales::products() === AppStoreSales::DEFAULT_PRODUCTS && AppStoreSales::DEFAULT_PRODUCTS === ['vernuko.randevu.yillik' => Products::RANDEVU, 'vernuko.stok.yillik' => Products::STOK, 'vernuko.servis.yillik' => Products::SERVIS], 'varsayılan ürün eşlemesi');
$custom = new Api($issuer, new AppStoreSales($db, $issuer, $apple, ['com.vernuko.stok.yearly' => Products::STOK]));
$store['Production']['2000000000000300'] = $tx('2000000000000300', ['productId' => 'com.vernuko.stok.yearly']);
[$st, $c] = $custom->handle('v1/appstore', ['transactionId' => '2000000000000300', 'deviceHash' => $devC]);
check($st === 200 && $doc($c)['prd'] === Products::STOK, 'eşleme değiştirilebilir (süzgeç: vernuko_license_appstore_products)');

// Crossgrade inside one subscription group (same originalTransactionId, another program): that program's own license
$store['Production']['2000000000000003'] = $tx('2000000000000003', ['originalTransactionId' => '2000000000000001', 'productId' => 'vernuko.servis.yillik', 'purchaseDate' => $ms($now), 'expiresDate' => $ms($now + 365 * 86400)]);
[$st, $cross] = $send('2000000000000003', $devC, Products::SERVIS);
check($st === 200 && $doc($cross)['prd'] === Products::SERVIS && $doc($cross)['lid'] !== $lic['id'] && $issuer->license($lic['id'])['product'] === Products::STOK, 'aynı abonelikte program değişirse yeni programın lisansı açılır, eskisi bozulmaz');

// extendUntil never shortens
$before = (int) $issuer->license($lic['id'])['paid_until'];
$issuer->extendUntil($lic['id'], $before - 86400, 'test');
check((int) $issuer->license($lic['id'])['paid_until'] === $before, 'extendUntil süreyi kısaltmaz');

echo $failures === 0 ? "OK ($count kontrol)\n" : "$failures/$count BAŞARISIZ\n";
exit($failures === 0 ? 0 : 1);
