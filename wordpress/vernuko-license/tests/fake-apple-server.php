<?php
/**
 * Test-only stand-in for Apple's App Store Server API, for end-to-end tests of v1/appstore (and the daily re-check in
 * v1/refresh) through dev-server.php:
 *   php -S 127.0.0.1:PORT tests/fake-apple-server.php
 * and dev-server.php started with VK_APPSTORE_API_BASE=http://127.0.0.1:PORT, VK_APPSTORE_ROOT_CA=<dir>/root.pem.
 *
 * Environment:
 *   VK_FAKE_APPLE_DIR  folder of this fake (required). The first request writes a certificate chain shaped like Apple's
 *                      there (chain.json) and its root as root.pem. GET / answers 200 "ok" once that is done: poll it to
 *                      wait for the server, then start dev-server.php with VK_APPSTORE_ROOT_CA=<dir>/root.pem.
 *   VK_FAKE_APPLE_KEY  optional: the .p8 file dev-server.php signs with (VK_APPSTORE_PRIVATE_KEY). When set, requests
 *                      without a valid ES256 bearer token (kid, typ JWT, aud "appstoreconnect-v1", bid, exp ≤ iat + 60 min)
 *                      get 401 like Apple.
 * Transactions: <dir>/production/<transactionId>.json and <dir>/sandbox/<transactionId>.json hold the transaction's
 * fields (JWSTransactionDecodedPayload: transactionId, originalTransactionId, bundleId, productId, type, expiresDate in
 * ms, revocationDate …). environment and signedDate are filled in when missing. No file → 404 like Apple. A file with
 * {"_status": 500} answers that status instead.
 * Subscription statuses (Get All Subscription Statuses) are made from the same files: the subscription the asked
 * transaction belongs to (its originalTransactionId) with its latest transaction — the highest purchaseDate, then the
 * highest id — signed like Apple's. No file for the asked id → 404. <dir>/production/subscriptions.json (or
 * sandbox/) with {"_status": 500} answers that status to every status request of that environment instead.
 * Paths: GET /inApps/v1/transactions/{id} and GET /inApps/v1/subscriptions/{id} (production); the same under /sandbox
 * (sandbox).
 */

require __DIR__ . '/../src/Core.php';
require __DIR__ . '/../src/AppStore.php';
require __DIR__ . '/appstore-fixtures.php';

$dir = rtrim((string) getenv('VK_FAKE_APPLE_DIR'), '/\\');
header('Content-Type: application/json');
if ($dir === '' || !is_dir($dir)) {
    http_response_code(500);
    echo '{"errorMessage":"VK_FAKE_APPLE_DIR is not a folder"}';
    return;
}
if (!is_file("$dir/chain.json")) {
    $chain = FakeApple::chain();
    file_put_contents("$dir/chain.json", json_encode($chain));
    file_put_contents("$dir/root.pem", $chain['root']);
}
$chain = json_decode((string) file_get_contents("$dir/chain.json"), true);

$path = (string) parse_url($_SERVER['REQUEST_URI'], PHP_URL_PATH);
if ($path === '/') {
    echo '"ok"';
    return;
}
if (preg_match('#^/(sandbox/)?inApps/v1/(transactions|subscriptions)/([0-9]{1,30})$#D', $path, $m) !== 1) {
    http_response_code(404);
    echo '{"errorCode":4040010,"errorMessage":"Transaction id not found."}';
    return;
}

$keyFile = (string) getenv('VK_FAKE_APPLE_KEY');
if ($keyFile !== '') {
    $public = openssl_pkey_get_public(openssl_pkey_get_details(openssl_pkey_get_private((string) file_get_contents($keyFile)))['key']);
    if (FakeApple::tokenClaims((string) ($_SERVER['HTTP_AUTHORIZATION'] ?? ''), $public) === null) {
        http_response_code(401);
        echo '{"errorMessage":"Unauthenticated"}';
        return;
    }
}

$environment = $m[1] === '' ? 'Production' : 'Sandbox';
$folder = $dir . '/' . strtolower($environment);
$read = static fn (string $file) => is_file($file) ? json_decode((string) file_get_contents($file), true) : null;

if ($m[2] === 'subscriptions') {
    $forced = $read("$folder/subscriptions.json");
    if (is_array($forced) && isset($forced['_status'])) {
        http_response_code((int) $forced['_status']);
        echo '{}';
        return;
    }
    $transactions = [];
    foreach (glob("$folder/*.json") ?: [] as $file) {
        $id = basename($file, '.json');
        if (preg_match('/^[0-9]{1,30}$/D', $id) === 1 && is_array($fields = $read($file))) {
            $transactions[$id] = $fields;
        }
    }
    $answer = FakeApple::statuses($transactions, $m[3], $environment, $chain);
    if ($answer === null) {
        http_response_code(404);
        echo '{"errorCode":4040010,"errorMessage":"Transaction id not found."}';
        return;
    }
    echo json_encode($answer);
    return;
}

$tx = $read("$folder/$m[3].json");
if (!is_array($tx)) {
    http_response_code(404);
    echo '{"errorCode":4040010,"errorMessage":"Transaction id not found."}';
    return;
}
if (isset($tx['_status'])) {
    http_response_code((int) $tx['_status']);
    echo '{}';
    return;
}
$tx += ['environment' => $environment, 'signedDate' => time() * 1000];
echo json_encode(['signedTransactionInfo' => FakeApple::jws($tx, $chain)]);
