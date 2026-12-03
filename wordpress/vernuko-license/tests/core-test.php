<?php
/** Çekirdek testleri (PHPUnit gerektirmez): php tests/core-test.php */

require __DIR__ . '/../src/Core.php';

use Vernuko\License\Api;
use Vernuko\License\Db;
use Vernuko\License\Error;
use Vernuko\License\Issuer;
use Vernuko\License\Keys;
use Vernuko\License\PdoDb;
use Vernuko\License\Products;
use Vernuko\License\Signer;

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

function expectError(callable $f, string $code, string $what): void
{
    try {
        $f();
        check(false, "$what (hata bekleniyordu: $code)");
    } catch (Error $e) {
        check($e->errorCode === $code, "$what: beklenen $code, gelen {$e->errorCode}");
    }
}

/** A database that can break on demand ($failOn) or not see a row another request has just written ($blindOn). */
final class FlakyDb implements Db
{
    public ?string $failOn = null;
    public ?string $blindOn = null;

    public function __construct(private readonly Db $inner)
    {
    }

    public function rows(string $sql, array $params = []): array
    {
        $this->maybeFail($sql);
        if ($this->blindOn !== null && str_contains($sql, $this->blindOn)) {
            $this->blindOn = null;
            return [];
        }
        return $this->inner->rows($sql, $params);
    }

    public function execute(string $sql, array $params = []): int
    {
        $this->maybeFail($sql);
        return $this->inner->execute($sql, $params);
    }

    public function transaction(callable $work): mixed
    {
        return $this->inner->transaction($work);
    }

    private function maybeFail(string $sql): void
    {
        if ($this->failOn !== null && str_contains($sql, $this->failOn)) {
            throw new RuntimeException('Veritabanı hatası: Table vk_vernuko_x is marked as crashed');
        }
    }
}

[$pem, $public] = Signer::generate();
$signer = Signer::fromPem($pem, 'k1');
$now = 1794380400; // 2026-11-12T07:00:00Z
$clock = static function () use (&$now): int {
    return $now;
};
$db = new PdoDb(new PDO('sqlite::memory:'));
$db->createSchema();
$issuer = new Issuer($db, $signer, random_bytes(32), clock: $clock);
$api = new Api($issuer);
$devA = '0123456789abcdef0123456789abcdef';
$devB = 'fedcba9876543210fedcba9876543210';

// Anahtar biçimi
$k = Keys::derive('secret', 'lic_x');
check(preg_match('/^VRNK(-[0-9A-HJKMNP-TV-Z]{5}){4}$/', $k) === 1, "anahtar biçimi $k");
check(Keys::normalize(strtolower(str_replace('-', ' ', $k))) === Keys::normalize($k), 'normalize küçük harf/boşluk');
check(Keys::normalize('VRNK-123') === null, 'kısa anahtar geçersiz');

// İmza: DER → r||s ve OpenSSL ile doğrulama (r||s → DER geri çevirmeden, açık anahtarla payload doğrulanır)
$signed = json_decode($signer->sign(['v' => 1, 'x' => 'ğüşıöç']), true);
check($signed['alg'] === 'ES256' && $signed['kid'] === 'k1', 'zarf alanları');
$raw = base64_decode(strtr($signed['sig'], '-_', '+/'));
check(strlen($raw) === 64, 'imza 64 bayt (r||s)');
$r = ltrim(substr($raw, 0, 32), "\x00");
$s = ltrim(substr($raw, 32), "\x00");
$int = static fn (string $v) => "\x02" . chr(strlen((ord($v[0]) & 0x80) ? "\x00$v" : $v)) . ((ord($v[0]) & 0x80) ? "\x00$v" : $v);
$der = $int($r) . $int($s);
$der = "\x30" . chr(strlen($der)) . $der;
$pub = openssl_pkey_get_public("-----BEGIN PUBLIC KEY-----\n" . chunk_split($public, 64, "\n") . "-----END PUBLIC KEY-----\n");
check(openssl_verify($signed['payload'], $der, $pub, OPENSSL_ALGO_SHA256) === 1, 'imza açık anahtarla doğrulanıyor');

// Etkinleştirme, koltuk, taşıma
$lic = $issuer->createLicense('Işıl Güzellik', 'isil@example.com', 7, 'Standart', 1, 365, 'manual');
[$st, $a] = $api->handle('v1/activate', ['licenseKey' => strtolower($lic['key']), 'deviceHash' => $devA]);
check($st === 200 && isset($a['license'], $a['activationId']), 'etkinleştirme 200');
$doc = json_decode(base64_decode(strtr(json_decode($a['license'], true)['payload'], '-_', '+/')), true);
check($doc['exp'] === Issuer::iso($now + 372 * 86400), 'exp = ödenen dönem + 7 gün tolerans: ' . $doc['exp']);
check($doc['rfr'] === Issuer::iso($now + 7 * 86400) && $doc['dev'] === $devA && $doc['grace'] === 14 && $doc['feat'] === [], 'rfr/dev/grace/feat');
[, $again] = $api->handle('v1/activate', ['licenseKey' => $lic['key'], 'deviceHash' => $devA]);
check($again['activationId'] === $a['activationId'], 'aynı bilgisayar yeni koltuk harcamaz');
[$st] = $api->handle('v1/activate', ['licenseKey' => $lic['key'], 'deviceHash' => $devB]);
check($st === 409, 'ikinci bilgisayar 409');
[$st] = $api->handle('v1/deactivate', ['activationId' => $a['activationId'], 'deviceHash' => $devA]);
check($st === 200, 'taşıma 200');
[$st, $b] = $api->handle('v1/activate', ['licenseKey' => $lic['key'], 'deviceHash' => $devB]);
check($st === 200, 'taşımadan sonra yeni bilgisayar');
[$st, $e] = $api->handle('v1/refresh', ['activationId' => $a['activationId'], 'deviceHash' => $devA]);
check($st === 403 && $e['code'] === 'activation.removed', 'eski bilgisayar yenileyemez');
[$st] = $api->handle('v1/refresh', ['activationId' => $b['activationId'], 'deviceHash' => $devA]);
check($st === 404, 'başkasının etkinleştirme kimliği kullanılamaz');
[$st, $e] = $api->handle('v1/activate', ['licenseKey' => 'VRNK-00000-00000-00000-00000', 'deviceHash' => $devA]);
check($st === 404 && $e['code'] === 'license.not_found', 'yanlış anahtar 404');
[$st] = $api->handle('v1/activate', ['licenseKey' => 'abc', 'deviceHash' => $devA]);
check($st === 400, 'bozuk anahtar 400');

// Yenileme satın alma: dönem sonundan eklenir; iade edilen yenileme geri alınır
$before = (int) $issuer->license($lic['id'])['paid_until'];
$issuer->extend($lic['id'], 365, 'test');
check((int) $issuer->license($lic['id'])['paid_until'] === $before + 365 * 86400, 'yenileme dönem sonuna eklenir');
$issuer->shorten($lic['id'], 365, 'iade');
check((int) $issuer->license($lic['id'])['paid_until'] === $before, 'iade edilen yenileme geri alınır');

// İptal: ödenen dönem korunur (tolerans yok); iade: hemen biter
$issuer->cancel($lic['id'], false, 'test');
$now += 10 * 86400;
[$st, $r2] = $api->handle('v1/refresh', ['activationId' => $b['activationId'], 'deviceHash' => $devB]);
$doc = json_decode(base64_decode(strtr(json_decode($r2['license'], true)['payload'], '-_', '+/')), true);
check($st === 200 && $doc['exp'] === Issuer::iso($before), 'iptalde exp = ödenen dönem sonu');
$issuer->cancel($lic['id'], true, 'iade');
[$st, $e] = $api->handle('v1/refresh', ['activationId' => $b['activationId'], 'deviceHash' => $devB]);
check($st === 403 && $e['code'] === 'license.ended' && str_contains($e['message'], 'silinmez'), 'iadeden sonra yenileme yok');

// Deneme kaydı
[, $t1] = $api->handle('v1/trial', ['deviceHash' => $devA]);
$now += 86400;
[, $t2] = $api->handle('v1/trial', ['deviceHash' => $devA]);
check($t1['startedAtUtc'] === $t2['startedAtUtc'] && $t1['trialDays'] === 30, 'deneme başlangıcı sabit');

// Güncelleme dosyaları
$dir = sys_get_temp_dir() . '/vk-rel-' . bin2hex(random_bytes(4));
mkdir($dir);
file_put_contents("$dir/releases.win.json", '{}');
check(Api::safeReleaseFile($dir, 'releases.win.json') !== null, 'güncelleme dosyası');
check(Api::safeReleaseFile($dir, '../etc/passwd') === null && Api::safeReleaseFile($dir, '.htaccess') === null, 'yol atlatma yok');

expectError(fn () => $issuer->createLicense('', null, null, 'Standart', 1, 365, 'manual'), 'request.invalid', 'boş müşteri adı');

// Sipariş kalemi → lisans: tam bir kez (aynı kalem ikinci kez işlenmez), iade geri alır
$note = $issuer->grant('wc:item:501', 'wc:100', 100, 'new', 'Standart', 2, 365, 2, null, 'Sipariş Müşterisi', 'siparis@example.com', 9);
check($note !== null && count($issuer->orderLicenses('wc:100')) === 2, 'adet 2 → 2 lisans');
check($issuer->grant('wc:item:501', 'wc:100', 100, 'new', 'Standart', 2, 365, 2, null, 'Sipariş Müşterisi', 'siparis@example.com', 9) === null, 'aynı kalem ikinci kez lisans üretmez');
check(count($issuer->licenses('siparis@example.com')) === 2, 'hâlâ 2 lisans');
$sold = $issuer->orderLicenses('wc:100')[0];
$until = (int) $sold['paid_until'];
$issuer->grant('wc:item:502', 'wc:101', 101, 'renewal', '', 1, 365, 1, $sold['id'], '', null, null);
check((int) $issuer->license($sold['id'])['paid_until'] === $until + 365 * 86400, 'yenileme kalemi süre ekler');
check($issuer->revokeOrder('wc:101', 'iade') === 1 && (int) $issuer->license($sold['id'])['paid_until'] === $until, 'yenileme iadesi süreyi geri alır');
check($issuer->revokeOrder('wc:101', 'iade') === 0, 'iade ikinci kez uygulanmaz');
$issuer->revokeOrder('wc:100', 'iade');
check($issuer->orderLicenses('wc:100') === [] && $issuer->license($sold['id'])['status'] === 'cancelled', 'satış iadesi lisansları bitirir');
expectError(fn () => $issuer->grant('wc:item:503', 'wc:102', 102, 'renewal', '', 1, 365, 1, null, '', null, null), 'grant.no_license', 'lisanssız yenileme');

// Programlar (1.4.0): her lisans tek bir programındır; anahtar başka programı açmaz.
$payload = static fn (array $reply): array => json_decode(base64_decode(strtr(json_decode($reply['license'], true)['payload'], '-_', '+/')), true);
$stok = $issuer->createLicense('Hırdavat Deposu', 'depo@example.com', null, 'Standart', 1, 365, 'manual', null, [], null, Products::STOK);
[$st, $e] = $api->handle('v1/activate', ['licenseKey' => $stok['key'], 'deviceHash' => $devB]);
check($st === 409 && $e['code'] === 'license.wrong_product' && str_contains($e['message'], 'Vernuko Stok'), 'Stok anahtarı ürün söylemeyen (eski) Randevu sürümünde etkinleşmez');
[$st, $e] = $api->handle('v1/activate', ['licenseKey' => $stok['key'], 'deviceHash' => $devB, 'product' => Products::SERVIS]);
check($st === 409 && $e['code'] === 'license.wrong_product', 'Stok anahtarı Teknik Servis\'te etkinleşmez');
check($issuer->activations($stok['id']) === [], 'reddedilen etkinleştirme koltuk tutmaz');
[$st, $ok] = $api->handle('v1/activate', ['licenseKey' => $stok['key'], 'deviceHash' => $devB, 'product' => Products::STOK]);
check($st === 200 && $payload($ok)['prd'] === Products::STOK, 'Stok programında etkinleşir; belgede prd = vernuko-stok');
[$st, $e] = $api->handle('v1/refresh', ['activationId' => $ok['activationId'], 'deviceHash' => $devB, 'product' => Products::RANDEVU]);
check($st === 409, 'başka programdan yenileme isteği reddedilir');
[$st, $r] = $api->handle('v1/refresh', ['activationId' => $ok['activationId'], 'deviceHash' => $devB]);
check($st === 200 && $payload($r)['prd'] === Products::STOK, 'ürün söylemeyen yenileme lisansın kendi ürününü imzalar');
[$st, $e] = $api->handle('v1/activate', ['licenseKey' => $stok['key'], 'deviceHash' => $devB, 'product' => 'vernuko-yok']);
check($st === 400 && $e['code'] === 'license.product', 'bilinmeyen program 400');
$randevu = $issuer->createLicense('Kuaför', null, null, 'Standart', 1, 365, 'manual');
check($issuer->license($randevu['id'])['product'] === Products::RANDEVU, 'program belirtilmeyen lisans Randevu');
[$st, $rv] = $api->handle('v1/activate', ['licenseKey' => $randevu['key'], 'deviceHash' => $devB, 'product' => Products::RANDEVU]);
check($st === 200 && $payload($rv)['prd'] === 'vernuko-desktop', 'Randevu belgesi eski kimliği taşır (kurulu programlar onu bekler)');
check($issuer->updatePermission($ok['activationId'], $devB)['product'] === Products::STOK, 'güncelleme izni programı söyler');
expectError(fn () => $issuer->createLicense('X', null, null, 'Standart', 1, 365, 'manual', null, [], null, 'vernuko-yok'), 'license.product', 'bilinmeyen programa lisans yok');

// Deneme her program için ayrı; Randevu denemesi eski kayıtla aynı kalır
$now += 86400;
[$st, $t1] = $api->handle('v1/trial', ['deviceHash' => $devA]);
[, $t2] = $api->handle('v1/trial', ['deviceHash' => $devA, 'product' => Products::RANDEVU]);
check($st === 200 && $t1['startedAtUtc'] === $t2['startedAtUtc'], 'Randevu denemesi: ürün söylense de söylenmese de aynı başlangıç');
$now += 86400;
[, $t3] = $api->handle('v1/trial', ['deviceHash' => $devA, 'product' => Products::STOK]);
check($t3['startedAtUtc'] === Issuer::iso($now) && $t3['startedAtUtc'] !== $t1['startedAtUtc'], 'Stok denemesi Randevu denemesinden bağımsız başlar');
$now += 86400;
[, $t4] = $api->handle('v1/trial', ['deviceHash' => $devA, 'product' => Products::STOK]);
check($t4['startedAtUtc'] === $t3['startedAtUtc'], 'Stok denemesi tekrar sorulunca aynı tarih');

// Yenileme başka programın lisansına uygulanmaz
$untilStok = (int) $issuer->license($stok['id'])['paid_until'];
expectError(fn () => $issuer->grant('wc:item:601', 'wc:200', 200, 'renewal', '', 1, 365, 1, $stok['id'], '', null, null), 'grant.wrong_product', 'Randevu yenilemesi Stok lisansını uzatmaz');
check((int) $issuer->license($stok['id'])['paid_until'] === $untilStok, 'reddedilen yenileme süreyi değiştirmez');
check($issuer->grant('wc:item:602', 'wc:201', 201, 'renewal', '', 1, 365, 1, $stok['id'], '', null, null, 'woocommerce', Products::STOK) !== null
    && (int) $issuer->license($stok['id'])['paid_until'] === $untilStok + 365 * 86400, 'Stok yenilemesi Stok lisansını uzatır');
$issuer->grant('wc:item:603', 'wc:202', 202, 'new', 'Standart', 1, 365, 1, null, 'Servis', 'servis@example.com', null, 'woocommerce', Products::SERVIS);
check($issuer->orderLicenses('wc:202')[0]['product'] === Products::SERVIS, 'satış programın lisansını üretir');
check(Products::releaseDir('/r', Products::RANDEVU) === '/r' && Products::releaseDir('/r/', Products::STOK) === '/r' . DIRECTORY_SEPARATOR . 'vernuko-stok', 'kurulum klasörleri');

// ---------------- 1.5.1: denetim bulguları
// Cihaz değişikliği sınırı: bir koltuk, kaldır/etkinleştir döngüsüyle sınırsız cihaza hizmet edemez (30 günde max(3, koltuk × 3)).
$device = static fn (int $i): string => str_repeat(dechex($i), 32);
$rot = $issuer->createLicense('Tek Koltuk', null, null, 'Standart', 1, 365, 'manual');
$rotStart = $now;
$seen = [];
$last = null;
for ($i = 1; $i <= 4; $i++) {
    [$st, $r] = $api->handle('v1/activate', ['licenseKey' => $rot['key'], 'deviceHash' => $device($i)]);
    $seen[] = $st;
    if ($st === 200 && $i < 3) {
        $api->handle('v1/deactivate', ['activationId' => $r['activationId'], 'deviceHash' => $device($i)]);
    } elseif ($st === 200) {
        $last = $r;
        // The third device keeps its seat; the fourth must fail on the limit, not on the seat: free the seat by hand.
        $db->execute('UPDATE {activations} SET deactivated_at = ? WHERE id = ?', [$now, $r['activationId']]);
    }
    $now += 3600;
}
check($seen === [200, 200, 200, 409] && ($r['code'] ?? '') === 'license.device_limit', 'tek koltuk 30 günde en çok 3 yeni cihazda etkinleşir: ' . implode(',', $seen) . ' ' . ($r['code'] ?? ''));
check(str_contains($r['message'] ?? '', '30 gün') && str_contains($r['message'] ?? '', gmdate('d.m.Y', $rotStart + 30 * 86400)), 'sınır mesajı süreyi ve yeniden denenebilecek tarihi söyler');
$db->execute('UPDATE {activations} SET deactivated_at = NULL WHERE id = ?', [$last['activationId']]);
[$st, $same] = $api->handle('v1/activate', ['licenseKey' => $rot['key'], 'deviceHash' => $device(3)]);
check($st === 200 && $same['activationId'] === $last['activationId'], 'koltuğu olan cihazın yeniden etkinleşmesi sınıra takılmaz');
[$st] = $api->handle('v1/refresh', ['activationId' => $last['activationId'], 'deviceHash' => $device(3)]);
check($st === 200, 'sınır doluyken etkin cihaz yenilemeye devam eder');
$api->handle('v1/deactivate', ['activationId' => $last['activationId'], 'deviceHash' => $device(3)]);
$now = $rotStart + 30 * 86400 + 60;
[$st] = $api->handle('v1/activate', ['licenseKey' => $rot['key'], 'deviceHash' => $device(4)]);
check($st === 200, '30 gün dolunca yeni cihaz yeniden etkinleşir');
$three = $issuer->createLicense('Üç Koltuk', null, null, 'Standart', 3, 365, 'manual');
$seen = [];
for ($i = 1; $i <= 10; $i++) {
    [$st, $r] = $api->handle('v1/activate', ['licenseKey' => $three['key'], 'deviceHash' => $device($i)]);
    $seen[] = $st;
    if ($st === 200) {
        $api->handle('v1/deactivate', ['activationId' => $r['activationId'], 'deviceHash' => $device($i)]);
    }
}
check($seen === [200, 200, 200, 200, 200, 200, 200, 200, 200, 409], '3 koltuklu lisans 30 günde 9 yeni cihaz: ' . implode(',', $seen));
// The seller can lift the limit for one license (computers that really broke): earlier changes stop counting.
$issuer->resetDeviceChanges($three['id'], 'yönetici');
[$st] = $api->handle('v1/activate', ['licenseKey' => $three['key'], 'deviceHash' => $device(10)]);
check($st === 200 && str_contains(implode(' ', array_column($db->rows('SELECT action FROM {audit} WHERE license_id = ?', [$three['id']]), 'action')), 'license.device_limit_reset'), 'satıcı sınırı sıfırlayınca yeni cihaz etkinleşir; sıfırlama kayda geçer');
// A seat nobody uses is given away by itself only on App Store licenses (their customers have no "Lisanslarım" page).
$ordinary = $issuer->createLicense('Olağan Lisans', null, null, 'Standart', 1, 365, 'manual');
$api->handle('v1/activate', ['licenseKey' => $ordinary['key'], 'deviceHash' => $device(1)]);
$now += 60 * 86400;
[$st, $e] = $api->handle('v1/activate', ['licenseKey' => $ordinary['key'], 'deviceHash' => $device(2)]);
check($st === 409 && $e['code'] === 'license.seats', 'olağan lisansta uzun süredir görülmeyen cihazın yeri kendiliğinden verilmez');
$now -= 60 * 86400;
// App Store settings are read only when a request needs them (a desktop refresh does not).
$built = 0;
$lazyApi = new Api($issuer, function () use (&$built) {
    $built++;
    return null;
});
[, $held] = $lazyApi->handle('v1/activate', ['licenseKey' => $ordinary['key'], 'deviceHash' => $device(1)]);
[$st] = $lazyApi->handle('v1/refresh', ['activationId' => $held['activationId'], 'deviceHash' => $device(1)]);
[$st2, $e] = $lazyApi->handle('v1/appstore', ['transactionId' => '1', 'deviceHash' => $device(1)]);
check($st === 200 && $st2 === 503 && $e['code'] === 'appstore.not_configured' && $built === 1, 'App Store ayarları yalnızca gerektiğinde okunur (masaüstü yenilemesinde okunmaz)');

// İade: iptal/iade edilmiş lisans yenileme satışıyla dirilmez; süresi dolmuş lisansın iade edilen yenilemesi tolerans bırakmaz.
$dead = $issuer->grant('wc:item:701', 'wc:300', 300, 'new', 'Standart', 1, 365, 1, null, 'İade Müşterisi', 'iade@example.com', null);
$deadId = $issuer->orderLicenses('wc:300')[0]['id'];
$issuer->revokeOrder('wc:300', 'iade');
expectError(fn () => $issuer->grant('wc:item:702', 'wc:301', 301, 'renewal', '', 1, 365, 1, $deadId, '', null, null), 'grant.cancelled', 'iade edilmiş lisans yenileme ile dirilmez');
check($issuer->license($deadId)['status'] === 'cancelled' && $issuer->effectiveEnd($issuer->license($deadId)) <= $now, 'reddedilen yenileme lisansı değiştirmez');
$lapsed = $issuer->createLicense('Süresi Dolmuş', null, null, 'Standart', 1, 1, 'manual');
$now += 90 * 86400;
$issuer->grant('wc:item:703', 'wc:302', 302, 'renewal', '', 1, 365, 1, $lapsed['id'], '', null, null);
check($issuer->effectiveEnd($issuer->license($lapsed['id'])) === $now + 372 * 86400, 'süresi dolmuş lisans yenilenince bugünden başlar');
$now += 3 * 86400;
$issuer->revokeOrder('wc:302', 'iade');
$row = $issuer->license($lapsed['id']);
check($issuer->effectiveEnd($row) <= $now && $row['status'] === 'active', 'süresi dolmuş lisansın iade edilen yenilemesi 7 gün tolerans bırakmaz: ' . (($issuer->effectiveEnd($row) - $now) / 86400) . ' gün');
check($issuer->grant('wc:item:704', 'wc:303', 303, 'renewal', '', 1, 365, 1, $lapsed['id'], '', null, null) !== null && $issuer->effectiveEnd($issuer->license($lapsed['id'])) === $now + 372 * 86400, 'iadeden sonra aynı lisans yeniden yenilenebilir');

// Veritabanı hatası uç noktada PHP hatası olarak çıkmaz: olağan hata yanıtı, iç ayrıntı yok.
$flaky = new FlakyDb($db);
$flakyApi = new Api(new Issuer($flaky, $signer, random_bytes(32), clock: $clock));
$log = tempnam(sys_get_temp_dir(), 'vk-log');
ini_set('error_log', $log);
$flaky->failOn = '{trials}';
try {
    [$st, $e] = $flakyApi->handle('v1/trial', ['deviceHash' => $devB, 'product' => Products::SERVIS]);
    check($st === 500 && $e['code'] === 'server.error' && array_keys($e) === ['code', 'message'] && !str_contains($e['message'], 'crashed') && !str_contains($e['message'], 'vernuko_'), 'veritabanı hatası: 500 server.error, iç ayrıntı sızmaz');
} catch (Throwable $t) {
    check(false, 'veritabanı hatası uç noktadan dışarı taştı: ' . get_class($t));
}
$flaky->failOn = '{licenses}';
try {
    [$st, $e] = $flakyApi->handle('v1/activate', ['licenseKey' => $rot['key'], 'deviceHash' => $devB]);
    check($st === 500 && $e['code'] === 'server.error', 'etkinleştirmede veritabanı hatası: 500 server.error');
} catch (Throwable $t) {
    check(false, 'etkinleştirmede veritabanı hatası dışarı taştı: ' . get_class($t));
}
$flaky->failOn = null;
$logged = (string) file_get_contents($log);
ini_restore('error_log');
unlink($log);
check(str_contains($logged, 'v1/trial') && str_contains($logged, 'RuntimeException') && !str_contains($logged, 'crashed'), 'sunucu günlüğüne yer yazılır, veritabanı mesajı yazılmaz');
// Aynı cihazın ilk deneme isteği iki kez aynı anda gelirse (ikincisi satırı göremez, eklemesi çakışır) ikisi de aynı tarihi alır.
[, $first] = $flakyApi->handle('v1/trial', ['deviceHash' => $devB, 'product' => Products::SERVIS]);
$now += 3600;
$flaky->blindOn = 'FROM {trials}';
try {
    [$st, $second] = $flakyApi->handle('v1/trial', ['deviceHash' => $devB, 'product' => Products::SERVIS]);
    check($st === 200 && $second['startedAtUtc'] === $first['startedAtUtc'], 'eşzamanlı ilk deneme isteği: çakışan ekleme hata vermez, aynı başlangıç döner');
} catch (Throwable $t) {
    check(false, 'eşzamanlı deneme isteği dışarı taştı: ' . get_class($t));
}

// 1.5.0 veritabanı: yeni sütunlar eklenir; sandbox lisansları işaretlenir
$v150 = new PDO('sqlite::memory:');
$v150->exec("CREATE TABLE vk_vernuko_licenses (id TEXT PRIMARY KEY, key_hash TEXT NOT NULL UNIQUE, customer_name TEXT NOT NULL, customer_email TEXT, user_id INTEGER, edition TEXT NOT NULL, features TEXT NOT NULL, max_devices INTEGER NOT NULL, paid_until INTEGER NOT NULL, status TEXT NOT NULL, source TEXT NOT NULL, order_id INTEGER, note TEXT, created_at INTEGER NOT NULL, product TEXT NOT NULL DEFAULT 'vernuko-desktop')");
$v150->exec("CREATE TABLE vk_vernuko_orders (id TEXT PRIMARY KEY, plan_id TEXT NOT NULL, kind TEXT NOT NULL, renew_license_id TEXT, amount INTEGER NOT NULL, currency TEXT NOT NULL, provider TEXT NOT NULL, provider_ref TEXT, status TEXT NOT NULL, customer_name TEXT NOT NULL, email TEXT NOT NULL, phone TEXT, company TEXT, tax_office TEXT, tax_number TEXT, address TEXT, city TEXT, ip TEXT, created_at INTEGER NOT NULL, paid_at INTEGER, refunded_at INTEGER, plan_snapshot TEXT, provider_token TEXT)");
$v150->exec("INSERT INTO vk_vernuko_licenses VALUES ('lic_sb', 'h1', 'App Store deneme alımı (Sandbox)', NULL, NULL, 'App Store', '', 2, 0, 'active', 'appstore', NULL, 'App Store originalTransactionId 2000000000000200 (Sandbox)', 0, 'vernuko-desktop')");
$v150->exec("INSERT INTO vk_vernuko_licenses VALUES ('lic_pr', 'h2', 'App Store müşterisi', NULL, NULL, 'App Store', '', 2, 0, 'active', 'appstore', NULL, 'App Store originalTransactionId 2000000000000001 (Production)', 0, 'vernuko-desktop')");
$v150->exec("INSERT INTO vk_vernuko_licenses VALUES ('lic_man', 'h3', 'Elle', NULL, NULL, 'Standart', '', 1, 0, 'active', 'manual', NULL, 'Not (Sandbox)', 0, 'vernuko-desktop')");
try {
    (new PdoDb($v150))->createSchema();
    (new PdoDb($v150))->createSchema(); // a second run changes nothing
    $flags = $v150->query('SELECT id, sandbox, store_checked_at FROM vk_vernuko_licenses ORDER BY id')->fetchAll(PDO::FETCH_NUM);
    check($flags == [['lic_man', 0, null], ['lic_pr', 0, null], ['lic_sb', 1, null]], '1.5.0 yükseltmesi: sandbox ve store_checked_at sütunları; yalnızca App Store sandbox lisansı işaretlenir');
    check(in_array('checked_at', array_column($v150->query('PRAGMA table_info(vk_vernuko_orders)')->fetchAll(PDO::FETCH_ASSOC), 'name'), true), '1.5.0 yükseltmesi: orders.checked_at sütunu');
} catch (Throwable $t) {
    check(false, '1.5.0 yükseltmesi: ' . $t->getMessage());
}

// 1.3.0 veritabanı: product sütunu eklenir, eski lisanslar Randevu olur
$old = new PDO('sqlite::memory:');
$old->exec("CREATE TABLE vk_vernuko_licenses (id TEXT PRIMARY KEY, key_hash TEXT NOT NULL UNIQUE, customer_name TEXT NOT NULL, customer_email TEXT, user_id INTEGER, edition TEXT NOT NULL, features TEXT NOT NULL, max_devices INTEGER NOT NULL, paid_until INTEGER NOT NULL, status TEXT NOT NULL, source TEXT NOT NULL, order_id INTEGER, note TEXT, created_at INTEGER NOT NULL)");
$old->exec("INSERT INTO vk_vernuko_licenses VALUES ('lic_old', 'h', 'Eski', NULL, NULL, 'Standart', '', 1, 0, 'active', 'manual', NULL, NULL, 0)");
(new PdoDb($old))->createSchema();
check($old->query("SELECT product FROM vk_vernuko_licenses WHERE id = 'lic_old'")->fetchColumn() === 'vernuko-desktop', 'eski lisans yükseltmede Randevu olur');

echo $failures === 0 ? "OK ($count kontrol)\n" : "$failures/$count BAŞARISIZ\n";
exit($failures === 0 ? 0 : 1);
