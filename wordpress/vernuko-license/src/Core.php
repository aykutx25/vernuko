<?php
/**
 * Vernuko lisans çekirdeği — WordPress'ten bağımsız (testlerde SQLite/PDO ile, sitede $wpdb ile çalışır).
 *
 * Masaüstü uygulamanın beklediği biçim (src/Vernuko.Licensing): ECDSA P-256 / SHA-256 imzalı belge,
 * {"kid","alg":"ES256","payload":base64url(JSON),"sig":base64url(r||s)}; imza payload metninin ASCII baytları üzerinde.
 * Müşterinin randevu/müşteri verisi bu sisteme hiç gelmez: yalnızca lisans anahtarı, özetlenmiş cihaz kimliği ve
 * etkinleştirme kimliği.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

namespace Vernuko\License;

final class Error extends \RuntimeException
{
    public function __construct(public readonly int $status, public readonly string $errorCode, string $message)
    {
        parent::__construct($message);
    }
}

/** Lisans anahtarı: "VRNK-XXXXX-XXXXX-XXXXX-XXXXX" (100 bit), HMAC(sır, lisans kimliği) ile türetilir; saklanmaz. */
final class Keys
{
    private const ALPHABET = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';

    public static function newLicenseId(): string
    {
        return 'lic_' . bin2hex(random_bytes(10));
    }

    public static function newActivationId(): string
    {
        return 'act_' . bin2hex(random_bytes(10));
    }

    public static function derive(string $secret, string $licenseId): string
    {
        $mac = hash_hmac('sha256', $licenseId, $secret, true);
        $out = '';
        $acc = 0;
        $bits = 0;
        $i = 0;
        while (strlen($out) < 20) {
            if ($bits < 5) {
                $acc = (($acc << 8) | ord($mac[$i++])) & 0xFFFF;
                $bits += 8;
            }
            $out .= self::ALPHABET[($acc >> ($bits - 5)) & 31];
            $bits -= 5;
        }
        return 'VRNK-' . substr($out, 0, 5) . '-' . substr($out, 5, 5) . '-' . substr($out, 10, 5) . '-' . substr($out, 15, 5);
    }

    /** Büyük harf, boşluk/tire yok; O→0, I/L→1, U→V. Geçersizse null. */
    public static function normalize(?string $key): ?string
    {
        if ($key === null || trim($key) === '') {
            return null;
        }
        $s = strtr(strtoupper(trim($key)), ['O' => '0', 'I' => '1', 'L' => '1', 'U' => 'V', '-' => '', ' ' => '']);
        if (strlen($s) === 24 && str_starts_with($s, 'VRNK')) {
            $s = substr($s, 4);
        }
        if (strlen($s) !== 20 || strspn($s, self::ALPHABET) !== 20) {
            return null;
        }
        return $s;
    }

    public static function hash(string $normalized): string
    {
        return hash('sha256', $normalized);
    }
}

final class Signer
{
    public function __construct(private readonly \OpenSSLAsymmetricKey $key, public readonly string $keyId)
    {
        $details = openssl_pkey_get_details($key);
        if (($details['type'] ?? null) !== OPENSSL_KEYTYPE_EC || ($details['ec']['curve_name'] ?? '') !== 'prime256v1') {
            throw new \InvalidArgumentException('İmzalama anahtarı ECDSA P-256 olmalı.');
        }
    }

    public static function fromPem(string $pem, string $keyId): self
    {
        $key = openssl_pkey_get_private($pem);
        if ($key === false) {
            throw new \InvalidArgumentException('İmzalama anahtarı okunamadı.');
        }
        return new self($key, $keyId);
    }

    /** Yeni kurulum için: [özel anahtar PEM, açık anahtar (SubjectPublicKeyInfo DER, base64)]. */
    public static function generate(): array
    {
        $key = openssl_pkey_new(['private_key_type' => OPENSSL_KEYTYPE_EC, 'curve_name' => 'prime256v1']);
        openssl_pkey_export($key, $pem);
        $public = openssl_pkey_get_details($key)['key'];
        $der = base64_decode(preg_replace('/-----[^-]+-----|\s+/', '', $public));
        return [$pem, base64_encode($der)];
    }

    public function publicKeyBase64(): string
    {
        $public = openssl_pkey_get_details($this->key)['key'];
        return preg_replace('/-----[^-]+-----|\s+/', '', $public);
    }

    public function sign(array $document): string
    {
        $payload = self::b64url(json_encode($document, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR));
        if (!openssl_sign($payload, $der, $this->key, OPENSSL_ALGO_SHA256)) {
            throw new \RuntimeException('İmzalanamadı.');
        }
        return json_encode(['kid' => $this->keyId, 'payload' => $payload, 'sig' => self::b64url(self::derToP1363($der)), 'alg' => 'ES256'], JSON_UNESCAPED_SLASHES | JSON_THROW_ON_ERROR);
    }

    public static function b64url(string $data): string
    {
        return rtrim(strtr(base64_encode($data), '+/', '-_'), '=');
    }

    /** OpenSSL DER (SEQUENCE{INTEGER r, INTEGER s}) → .NET'in beklediği r||s (32+32 bayt). */
    public static function derToP1363(string $der): string
    {
        $pos = 0;
        $read = static function () use ($der, &$pos): int {
            return ord($der[$pos++]);
        };
        $length = static function () use ($read): int {
            $len = $read();
            if ($len & 0x80) {
                $n = $len & 0x7F;
                $len = 0;
                for ($i = 0; $i < $n; $i++) {
                    $len = ($len << 8) | $read();
                }
            }
            return $len;
        };
        if ($read() !== 0x30) {
            throw new \RuntimeException('Beklenmeyen imza biçimi.');
        }
        $length();
        $parts = [];
        for ($k = 0; $k < 2; $k++) {
            if ($read() !== 0x02) {
                throw new \RuntimeException('Beklenmeyen imza biçimi.');
            }
            $len = $length();
            $int = ltrim(substr($der, $pos, $len), "\x00");
            $pos += $len;
            $parts[] = str_pad($int, 32, "\x00", STR_PAD_LEFT);
        }
        return $parts[0] . $parts[1];
    }
}

/**
 * Basit veritabanı bağlantısı: "?" yer tutucularıyla sorgu. WordPress'te $wpdb, testlerde PDO (SQLite).
 * Tablo adları {licenses}, {activations}, {trials}, {audit} biçiminde yazılır ve önekle değiştirilir.
 */
interface Db
{
    public function rows(string $sql, array $params = []): array;

    public function execute(string $sql, array $params = []): int;

    public function transaction(callable $work): mixed;
}

final class PdoDb implements Db
{
    public function __construct(private readonly \PDO $pdo, private readonly string $prefix = 'vk_')
    {
        $pdo->setAttribute(\PDO::ATTR_ERRMODE, \PDO::ERRMODE_EXCEPTION);
    }

    public function rows(string $sql, array $params = []): array
    {
        $st = $this->pdo->prepare($this->tables($sql));
        $st->execute($params);
        return $st->fetchAll(\PDO::FETCH_ASSOC);
    }

    public function execute(string $sql, array $params = []): int
    {
        $st = $this->pdo->prepare($this->tables($sql));
        $st->execute($params);
        return $st->rowCount();
    }

    private int $depth = 0;

    /** Re-entrant: only the outermost call begins and commits; any failure rolls back everything. */
    public function transaction(callable $work): mixed
    {
        if ($this->depth > 0) {
            $this->depth++;
            try {
                return $work();
            } finally {
                $this->depth--;
            }
        }
        $this->pdo->beginTransaction();
        $this->depth = 1;
        try {
            $result = $work();
            $this->pdo->commit();
            return $result;
        } catch (\Throwable $e) {
            $this->pdo->rollBack();
            throw $e;
        } finally {
            $this->depth = 0;
        }
    }

    public function createSchema(): void
    {
        foreach (Schema::sqlite() as $sql) {
            $this->pdo->exec($this->tables($sql));
        }
        foreach (Schema::addedColumns() as [$table, $column, $type]) {
            $existing = array_column($this->pdo->query('PRAGMA table_info(' . $this->tables('{' . $table . '}') . ')')->fetchAll(\PDO::FETCH_ASSOC), 'name');
            if (!in_array($column, $existing, true)) {
                $this->pdo->exec('ALTER TABLE ' . $this->tables('{' . $table . '}') . " ADD COLUMN $column $type");
            }
        }
        foreach (Schema::dataUpdates() as $sql) {
            $this->pdo->exec($this->tables($sql));
        }
    }

    private function tables(string $sql): string
    {
        return preg_replace('/\{(\w+)\}/', $this->prefix . 'vernuko_$1', $sql);
    }
}

final class Schema
{
    /** @return string[] */
    public static function sqlite(): array
    {
        return [
            'CREATE TABLE IF NOT EXISTS {licenses} (id TEXT PRIMARY KEY, key_hash TEXT NOT NULL UNIQUE, customer_name TEXT NOT NULL, customer_email TEXT, user_id INTEGER, edition TEXT NOT NULL, features TEXT NOT NULL, max_devices INTEGER NOT NULL, paid_until INTEGER NOT NULL, status TEXT NOT NULL, source TEXT NOT NULL, order_id INTEGER, note TEXT, created_at INTEGER NOT NULL, product TEXT NOT NULL DEFAULT \'vernuko-desktop\', store_checked_at INTEGER, sandbox INTEGER NOT NULL DEFAULT 0)',
            'CREATE TABLE IF NOT EXISTS {activations} (id TEXT PRIMARY KEY, license_id TEXT NOT NULL, device_hash TEXT NOT NULL, machine_label TEXT, created_at INTEGER NOT NULL, last_seen INTEGER NOT NULL, deactivated_at INTEGER)',
            'CREATE TABLE IF NOT EXISTS {trials} (device_hash TEXT PRIMARY KEY, started_at INTEGER NOT NULL)',
            'CREATE TABLE IF NOT EXISTS {audit} (id INTEGER PRIMARY KEY AUTOINCREMENT, at INTEGER NOT NULL, action TEXT NOT NULL, license_id TEXT, detail TEXT NOT NULL)',
            'CREATE TABLE IF NOT EXISTS {grants} (grant_key TEXT PRIMARY KEY, order_ref TEXT NOT NULL, kind TEXT NOT NULL, license_ids TEXT NOT NULL, days INTEGER NOT NULL, created_at INTEGER NOT NULL, reverted_at INTEGER)',
            'CREATE TABLE IF NOT EXISTS {orders} (id TEXT PRIMARY KEY, plan_id TEXT NOT NULL, kind TEXT NOT NULL, renew_license_id TEXT, amount INTEGER NOT NULL, currency TEXT NOT NULL, provider TEXT NOT NULL, provider_ref TEXT, status TEXT NOT NULL, customer_name TEXT NOT NULL, email TEXT NOT NULL, phone TEXT, company TEXT, tax_office TEXT, tax_number TEXT, address TEXT, city TEXT, ip TEXT, created_at INTEGER NOT NULL, paid_at INTEGER, refunded_at INTEGER, plan_snapshot TEXT, provider_token TEXT, checked_at INTEGER)',
        ];
    }

    /**
     * Columns added after a table first shipped (1.2.0 orders, 1.4.0 product, 1.5.1 store_checked_at, sandbox and
     * orders.checked_at): [table, column, SQLite type]. WordPress gets them through dbDelta; the SQLite test database
     * through ALTER TABLE. Licenses sold before 1.4.0 are Randevu.
     * @return array<int,array{0:string,1:string,2:string}>
     */
    public static function addedColumns(): array
    {
        return [
            ['orders', 'plan_snapshot', 'TEXT'], ['orders', 'provider_token', 'TEXT'], ['licenses', 'product', "TEXT NOT NULL DEFAULT 'vernuko-desktop'"],
            ['licenses', 'store_checked_at', 'INTEGER'], ['licenses', 'sandbox', 'INTEGER NOT NULL DEFAULT 0'], ['orders', 'checked_at', 'INTEGER'],
        ];
    }

    /**
     * Rows that need a value in a new column, run after every schema update (WordPress and SQLite alike); each
     * statement changes nothing the second time. 1.5.1: App Store sandbox licenses were only recognisable by the note
     * 1.5.0 wrote ("… (Sandbox)").
     * @return string[]
     */
    public static function dataUpdates(): array
    {
        return ["UPDATE {licenses} SET sandbox = 1 WHERE sandbox = 0 AND source = 'appstore' AND note LIKE '%(Sandbox)'"];
    }

    /** WordPress dbDelta biçimi (MySQL/MariaDB). */
    public static function mysql(string $prefix, string $charset): array
    {
        $t = static fn (string $name) => $prefix . 'vernuko_' . $name;
        return [
            "CREATE TABLE {$t('licenses')} (
  id varchar(40) NOT NULL,
  key_hash char(64) NOT NULL,
  customer_name varchar(200) NOT NULL,
  customer_email varchar(200) DEFAULT NULL,
  user_id bigint(20) unsigned DEFAULT NULL,
  edition varchar(60) NOT NULL,
  features varchar(500) NOT NULL,
  max_devices int(11) NOT NULL,
  paid_until bigint(20) NOT NULL,
  status varchar(20) NOT NULL,
  source varchar(20) NOT NULL,
  order_id bigint(20) unsigned DEFAULT NULL,
  note text,
  created_at bigint(20) NOT NULL,
  product varchar(40) NOT NULL DEFAULT 'vernuko-desktop',
  store_checked_at bigint(20) DEFAULT NULL,
  sandbox tinyint(1) NOT NULL DEFAULT 0,
  PRIMARY KEY  (id),
  UNIQUE KEY key_hash (key_hash),
  KEY user_id (user_id),
  KEY order_id (order_id)
) $charset;",
            "CREATE TABLE {$t('activations')} (
  id varchar(40) NOT NULL,
  license_id varchar(40) NOT NULL,
  device_hash varchar(128) NOT NULL,
  machine_label varchar(100) DEFAULT NULL,
  created_at bigint(20) NOT NULL,
  last_seen bigint(20) NOT NULL,
  deactivated_at bigint(20) DEFAULT NULL,
  PRIMARY KEY  (id),
  KEY license_device (license_id,device_hash)
) $charset;",
            "CREATE TABLE {$t('trials')} (
  device_hash varchar(128) NOT NULL,
  started_at bigint(20) NOT NULL,
  PRIMARY KEY  (device_hash)
) $charset;",
            "CREATE TABLE {$t('audit')} (
  id bigint(20) unsigned NOT NULL AUTO_INCREMENT,
  at bigint(20) NOT NULL,
  action varchar(60) NOT NULL,
  license_id varchar(40) DEFAULT NULL,
  detail text NOT NULL,
  PRIMARY KEY  (id),
  KEY license_id (license_id)
) $charset;",
            "CREATE TABLE {$t('grants')} (
  grant_key varchar(80) NOT NULL,
  order_ref varchar(80) NOT NULL,
  kind varchar(20) NOT NULL,
  license_ids text NOT NULL,
  days int(11) NOT NULL,
  created_at bigint(20) NOT NULL,
  reverted_at bigint(20) DEFAULT NULL,
  PRIMARY KEY  (grant_key),
  KEY order_ref (order_ref)
) $charset;",
            "CREATE TABLE {$t('orders')} (
  id varchar(40) NOT NULL,
  plan_id varchar(40) NOT NULL,
  kind varchar(20) NOT NULL,
  renew_license_id varchar(40) DEFAULT NULL,
  amount bigint(20) NOT NULL,
  currency varchar(3) NOT NULL,
  provider varchar(20) NOT NULL,
  provider_ref varchar(120) DEFAULT NULL,
  status varchar(20) NOT NULL,
  customer_name varchar(200) NOT NULL,
  email varchar(200) NOT NULL,
  phone varchar(40) DEFAULT NULL,
  company varchar(200) DEFAULT NULL,
  tax_office varchar(100) DEFAULT NULL,
  tax_number varchar(11) DEFAULT NULL,
  address varchar(500) DEFAULT NULL,
  city varchar(100) DEFAULT NULL,
  ip varchar(64) DEFAULT NULL,
  created_at bigint(20) NOT NULL,
  paid_at bigint(20) DEFAULT NULL,
  refunded_at bigint(20) DEFAULT NULL,
  plan_snapshot text,
  provider_token varchar(200) DEFAULT NULL,
  checked_at bigint(20) DEFAULT NULL,
  PRIMARY KEY  (id),
  KEY email (email),
  KEY status (status)
) $charset;",
        ];
    }
}

/**
 * Vernuko programları. Kimlik imzalı lisans belgesine ("prd") yazılır; her program yalnızca kendi kimliğini taşıyan
 * belgeyi kabul eder, sunucu da anahtarı başka programda etkinleştirmez: Stok anahtarı Randevu'yu açmaz.
 * "vernuko-desktop" ilk programın (Vernuko Randevu) kimliğidir. Satılmış lisanslar ve kurulu programlar onu
 * kullandığı için değişmez. Yeni program eklemek için: "vernuko_license_products" süzgeci (kimlik → ad).
 */
final class Products
{
    public const RANDEVU = 'vernuko-desktop';
    public const STOK = 'vernuko-stok';
    public const SERVIS = 'vernuko-teknik-servis';

    /** @return array<string,string> kimlik → görünen ad */
    public static function all(): array
    {
        $list = [self::RANDEVU => 'Vernuko Randevu', self::STOK => 'Vernuko Stok', self::SERVIS => 'Vernuko Teknik Servis'];
        if (function_exists('apply_filters')) {
            $filtered = apply_filters('vernuko_license_products', $list);
            if (is_array($filtered)) {
                $list = [];
                foreach ($filtered as $id => $name) {
                    if (is_string($id) && preg_match('/^[a-z0-9-]{3,40}$/', $id) === 1 && is_string($name) && trim($name) !== '') {
                        $list[$id] = trim($name);
                    }
                }
                $list += [self::RANDEVU => 'Vernuko Randevu']; // sold licenses must keep working
            }
        }
        return $list;
    }

    public static function name(?string $id): string
    {
        return self::all()[$id ?? self::RANDEVU] ?? (string) $id;
    }

    public static function valid(?string $id): bool
    {
        return is_string($id) && isset(self::all()[$id]);
    }

    /** The product an app asked for: none given = Vernuko Randevu (versions before 0.14 send nothing). */
    public static function requested(?string $id): string
    {
        if ($id === null || $id === '') {
            return self::RANDEVU;
        }
        if (!self::valid($id)) {
            throw new Error(400, 'license.product', 'Bilinmeyen program.');
        }
        return $id;
    }

    /** Installers and update files of a product: Randevu in the root (as before), the others in a sub-folder. */
    public static function releaseDir(string $root, string $id): string
    {
        $root = rtrim($root, '/\\');
        return $id === self::RANDEVU ? $root : $root . DIRECTORY_SEPARATOR . $id;
    }
}

final class Settings
{
    public function __construct(
        public readonly int $refreshDays = 7,
        public readonly int $paymentToleranceDays = 7,
        public readonly int $offlineGraceDays = 14,
        public readonly int $trialDays = 30,
        /** An App Store sandbox purchase (App Review, TestFlight) gets this instead of the payment tolerance. */
        public readonly int $sandboxToleranceHours = 24,
        /** New devices per license: at most max($deviceChangesMin, seats × $deviceChangesPerSeat) in $deviceChangeDays days. */
        public readonly int $deviceChangeDays = 30,
        public readonly int $deviceChangesPerSeat = 3,
        public readonly int $deviceChangesMin = 3,
        /** An App Store license's seat is given to a new device once its own device was not seen for this long. */
        public readonly int $staleSeatDays = 21,
    ) {
    }
}

/**
 * Lisans kuralları (.NET lisans sunucusuyla ve masaüstü değerlendiricisiyle aynı): belge geçerliliği abonelik
 * sürerken ödenen dönem + 7 gün tolerans; iptal/duraklatmada ödenen dönem sonu. Reddedilen yenileme yalnızca
 * eldeki belgenin süresinin dolmasına izin verir; müşteri verisi asla silinmez veya kilitlenmez.
 */
final class Issuer
{
    /** @deprecated 1.4.0: each license carries its own product; see Products. */
    public const PRODUCT = Products::RANDEVU;

    /** licenses.source of an App Store subscription's license (src/AppStore.php). */
    public const SOURCE_APPSTORE = 'appstore';

    /** @param callable():int $clock */
    public function __construct(
        private readonly Db $db,
        private readonly Signer $signer,
        private readonly string $keySecret,
        private readonly Settings $settings = new Settings(),
        private $clock = null,
    ) {
        $this->clock ??= static fn (): int => time();
    }

    public function now(): int
    {
        return ($this->clock)();
    }

    public function activate(?string $licenseKey, ?string $deviceHash, ?string $machineLabel = null, ?string $product = null): array
    {
        $this->requireDevice($deviceHash);
        $product = Products::requested($product);
        $normalized = Keys::normalize($licenseKey);
        if ($normalized === null) {
            throw new Error(400, 'license.key_format', 'Lisans anahtarı VRNK-XXXXX-XXXXX-XXXXX-XXXXX biçiminde olmalı.');
        }

        return $this->db->transaction(function () use ($normalized, $deviceHash, $machineLabel, $product) {
            // Takes the license row's write lock first (InnoDB row lock / SQLite write lock) so that two activations
            // at the same moment are handled one after the other: both counted a free seat on a one-seat license.
            $this->db->execute('UPDATE {licenses} SET status = status WHERE key_hash = ?', [Keys::hash($normalized)]);
            $license = $this->db->rows('SELECT * FROM {licenses} WHERE key_hash = ?', [Keys::hash($normalized)])[0] ?? null;
            if ($license === null) {
                throw new Error(404, 'license.not_found', 'Bu lisans anahtarı bulunamadı. Anahtarı kontrol edin.');
            }
            $this->requireProduct($license, $product);
            if ($this->effectiveEnd($license) <= $this->now()) {
                throw new Error(403, 'license.ended', $this->endedMessage($license));
            }

            $active = $this->db->rows('SELECT * FROM {activations} WHERE license_id = ? AND deactivated_at IS NULL', [$license['id']]);
            $activation = null;
            foreach ($active as $a) {
                if (hash_equals($a['device_hash'], $deviceHash)) {
                    $activation = $a;
                }
            }

            if ($activation === null) {
                $stale = null;
                if (count($active) >= (int) $license['max_devices']) {
                    $stale = $this->staleSeat($license, $active);
                    if ($stale === null) {
                        throw new Error(409, 'license.seats', "Bu lisans {$license['max_devices']} bilgisayar içindir ve şu an başka bilgisayarda etkin. Eski bilgisayarda Ayarlar › Lisans › \"Bu bilgisayardan kaldır\" yapın veya destekle iletişime geçin.");
                    }
                }
                $this->requireDeviceChange($license);
                if ($stale !== null) {
                    $this->db->execute('UPDATE {activations} SET deactivated_at = ? WHERE id = ?', [$this->now(), $stale['id']]);
                    $this->audit('activation.deactivated', $license['id'], $stale['id'] . " (kendiliğinden: {$this->settings->staleSeatDays} gündür görülmedi, yeri yeni cihaza verildi)");
                }
                $activation = ['id' => Keys::newActivationId(), 'device_hash' => $deviceHash];
                $this->db->execute('INSERT INTO {activations} (id, license_id, device_hash, machine_label, created_at, last_seen) VALUES (?, ?, ?, ?, ?, ?)',
                    [$activation['id'], $license['id'], $deviceHash, $machineLabel === null ? null : mb_substr($machineLabel, 0, 100), $this->now(), $this->now()]);
                $this->audit('activation.created', $license['id'], $activation['id']);
            } else {
                $this->db->execute('UPDATE {activations} SET last_seen = ? WHERE id = ?', [$this->now(), $activation['id']]);
            }

            return ['license' => $this->sign($license, $activation['id'], $deviceHash), 'activationId' => $activation['id']];
        });
    }

    /**
     * A seat cannot serve any number of devices by removing and activating in turn (each removed device keeps a
     * document that works offline for weeks): only so many new devices per license in a rolling window. A device
     * that still holds its seat never gets here. resetDeviceChanges() starts the count again for one license.
     */
    private function requireDeviceChange(array $license): void
    {
        $s = $this->settings;
        $limit = max($s->deviceChangesMin, (int) $license['max_devices'] * $s->deviceChangesPerSeat);
        $reset = (int) ($this->db->rows('SELECT MAX(at) AS at FROM {audit} WHERE license_id = ? AND action = ?', [$license['id'], self::DEVICE_LIMIT_RESET])[0]['at'] ?? 0);
        $recent = $this->db->rows('SELECT created_at FROM {activations} WHERE license_id = ? AND created_at > ? ORDER BY created_at DESC',
            [$license['id'], max($reset, $this->now() - $s->deviceChangeDays * 86400)]);
        if (count($recent) >= $limit) {
            $again = gmdate('d.m.Y', (int) $recent[$limit - 1]['created_at'] + $s->deviceChangeDays * 86400);
            throw new Error(409, 'license.device_limit', "Bu lisans son {$s->deviceChangeDays} gün içinde $limit kez yeni bir cihazda etkinleştirildi; bu süre içinde daha fazla cihaz değiştirilemez. $again tarihinden sonra tekrar deneyin veya destekle iletişime geçin. Etkin cihazlarınız çalışmaya devam eder.");
        }
    }

    private const DEVICE_LIMIT_RESET = 'license.device_limit_reset';

    /** The seller lifts the device-change limit for one license (devices that really broke): earlier changes stop counting. */
    public function resetDeviceChanges(string $licenseId, string $by): void
    {
        $this->license($licenseId);
        $this->audit(self::DEVICE_LIMIT_RESET, $licenseId, "Cihaz değişikliği sınırı sıfırlandı ($by)");
    }

    /**
     * App Store licenses only (the customer has no account page to remove a lost or replaced device): the seat whose
     * device was seen longest ago, if that is longer than its last document can still work offline.
     */
    private function staleSeat(array $license, array $active): ?array
    {
        if ($license['source'] !== self::SOURCE_APPSTORE || $active === []) {
            return null;
        }
        usort($active, static fn (array $a, array $b) => (int) $a['last_seen'] <=> (int) $b['last_seen']);
        return (int) $active[0]['last_seen'] < $this->now() - $this->settings->staleSeatDays * 86400 ? $active[0] : null;
    }

    /** When a full App Store license frees a seat by itself (see staleSeat), or null when it has none in use. */
    public function staleSeatFreeAt(string $licenseId): ?int
    {
        $seen = array_map(static fn (array $a) => (int) $a['last_seen'], $this->db->rows('SELECT last_seen FROM {activations} WHERE license_id = ? AND deactivated_at IS NULL', [$licenseId]));
        return $seen === [] ? null : min($seen) + $this->settings->staleSeatDays * 86400;
    }

    /** The license of a device's activation; null when refresh() would not find it (unknown, removed, another device). */
    public function activationLicense(?string $activationId, ?string $deviceHash): ?array
    {
        try {
            return $this->findActivation($activationId, $deviceHash)[0];
        } catch (Error) {
            return null;
        }
    }

    public function refresh(?string $activationId, ?string $deviceHash, ?string $product = null): array
    {
        [$license, $activation] = $this->findActivation($activationId, $deviceHash);
        if ($product !== null && $product !== '') {
            $this->requireProduct($license, Products::requested($product));
        }
        if ($this->effectiveEnd($license) <= $this->now()) {
            throw new Error(403, 'license.ended', $this->endedMessage($license));
        }
        $this->db->execute('UPDATE {activations} SET last_seen = ? WHERE id = ?', [$this->now(), $activation['id']]);
        return ['license' => $this->sign($license, $activation['id'], $activation['device_hash']), 'activationId' => $activation['id']];
    }

    /** Yeni bilgisayara taşıma: koltuğu boşaltır. Masaüstü kendi lisans dosyasını siler; veriler kalır. */
    public function deactivate(?string $activationId, ?string $deviceHash): array
    {
        [$license, $activation] = $this->findActivation($activationId, $deviceHash);
        $this->db->execute('UPDATE {activations} SET deactivated_at = ? WHERE id = ?', [$this->now(), $activation['id']]);
        $this->audit('activation.deactivated', $license['id'], $activation['id'] . ' (müşteri)');
        return ['message' => 'Lisans bu bilgisayardan kaldırıldı.'];
    }

    /**
     * Cihazın o programdaki ilk deneme başlangıcı (tekrar çağrılınca aynı tarih). Her programın denemesi ayrıdır:
     * Randevu'yu deneyen bilgisayar Stok'u da 30 gün dener. Randevu satırı eskisi gibi cihaz özetiyle, diğerleri
     * program + cihaz özetinin SHA-256'sıyla tutulur (tablo değişmeden).
     */
    public function trial(?string $deviceHash, ?string $product = null): array
    {
        $this->requireDevice($deviceHash);
        $product = Products::requested($product);
        $key = $product === Products::RANDEVU ? $deviceHash : hash('sha256', $product . '|' . $deviceHash);
        $find = fn (): ?array => $this->db->rows('SELECT started_at FROM {trials} WHERE device_hash = ?', [$key])[0] ?? null;
        $row = $find();
        if ($row === null) {
            try {
                $this->db->execute('INSERT INTO {trials} (device_hash, started_at) VALUES (?, ?)', [$key, $this->now()]);
                $started = $this->now();
            } catch (\RuntimeException $e) {
                // The same device's first request arrived twice at once and the other one wrote the row first.
                $row = $find() ?? throw $e;
                $started = (int) $row['started_at'];
            }
        } else {
            $started = (int) $row['started_at'];
        }
        return ['startedAtUtc' => self::iso($started), 'trialDays' => $this->settings->trialDays];
    }

    public function updatePermission(?string $activationId, ?string $deviceHash): array
    {
        try {
            [$license] = $this->findActivation($activationId, $deviceHash);
        } catch (Error $e) {
            return ['allowed' => false, 'message' => $e->getMessage()];
        }
        $product = (string) ($license['product'] ?? Products::RANDEVU);
        return $this->effectiveEnd($license) > $this->now()
            ? ['allowed' => true, 'message' => 'Güncellemeler açık.', 'product' => $product]
            : ['allowed' => false, 'message' => 'Güncellemeler etkin bir abonelikle alınır. Mevcut sürüm ve verileriniz çalışmaya devam eder.', 'product' => $product];
    }

    // ---------- Satış ve yönetim ----------

    /** @return array{id:string,key:string} */
    public function createLicense(string $customerName, ?string $email, ?int $userId, string $edition, int $maxDevices, int $days, string $source, ?int $orderId = null, array $features = [], ?string $note = null, string $product = Products::RANDEVU): array
    {
        if (trim($customerName) === '' || $maxDevices < 1 || $maxDevices > 50 || $days < 1) {
            throw new Error(400, 'request.invalid', 'Müşteri adı, 1–50 cihaz ve en az 1 gün gerekli.');
        }
        if (!Products::valid($product)) {
            throw new Error(400, 'license.product', 'Bilinmeyen program.');
        }
        $id = Keys::newLicenseId();
        $key = Keys::derive($this->keySecret, $id);
        $this->db->execute('INSERT INTO {licenses} (id, key_hash, customer_name, customer_email, user_id, edition, features, max_devices, paid_until, status, source, order_id, note, created_at, product) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)', [
            $id, Keys::hash(Keys::normalize($key)), trim($customerName), $email, $userId, $edition, implode(',', $features), $maxDevices,
            $this->now() + $days * 86400, 'active', $source, $orderId, $note, $this->now(), $product,
        ]);
        $this->audit('license.created', $id, "$source: " . Products::name($product) . ", $customerName, $edition, $maxDevices cihaz, $days gün" . ($orderId ? ", sipariş #$orderId" : ''));
        return ['id' => $id, 'key' => $key];
    }

    /** Yenileme: süre bugünden ya da mevcut dönem sonundan (hangisi ileriyse) eklenir. */
    public function extend(string $licenseId, int $days, string $reason): array
    {
        $license = $this->license($licenseId);
        $from = max($this->now(), (int) $license['paid_until']);
        $until = $from + $days * 86400;
        $this->db->execute("UPDATE {licenses} SET paid_until = ?, status = 'active' WHERE id = ?", [$until, $licenseId]);
        $this->audit('license.extended', $licenseId, "$reason: +$days gün, yeni dönem sonu " . gmdate('Y-m-d', $until));
        return $this->license($licenseId);
    }

    /**
     * A subscription whose period end the seller decides (App Store): the end moves to $until if that is later, never
     * earlier; a later end also makes a cancelled license active again (as extend() does).
     */
    public function extendUntil(string $licenseId, int $until, string $reason): array
    {
        $license = $this->license($licenseId);
        if ($until > (int) $license['paid_until']) {
            $this->db->execute("UPDATE {licenses} SET paid_until = ?, status = 'active' WHERE id = ?", [$until, $licenseId]);
            $this->audit('license.extended', $licenseId, "$reason: yeni dönem sonu " . gmdate('Y-m-d H:i', $until) . ' UTC');
        }
        return $this->license($licenseId);
    }

    /**
     * İade edilen yenileme: eklenen süre geri alınır. Geriye ödenmiş süre kalmıyorsa (süresi dolmuş lisans yenilenmiş,
     * ya da yenilemenin dönemi başlamıştı) lisans şimdi biter: dönem sonu, ödeme toleransı da dolmuş olacak kadar
     * geriye yazılır. Aksi halde iade edilen her yenileme 7 gün bırakırdı.
     */
    public function shorten(string $licenseId, int $days, string $reason): void
    {
        $license = $this->license($licenseId);
        $until = (int) $license['paid_until'] - $days * 86400;
        if ($until <= $this->now()) {
            $until = min($until, $this->now() - $this->settings->paymentToleranceDays * 86400);
        }
        $this->db->execute('UPDATE {licenses} SET paid_until = ? WHERE id = ?', [$until, $licenseId]);
        $this->audit('license.shortened', $licenseId, "$reason: -$days gün");
    }

    /** İptal: yenilemeyi durdurur. $endNow (iade) ödenen dönemi de bitirir; aksi halde dönem sonuna kadar çalışır. */
    public function cancel(string $licenseId, bool $endNow, string $reason): void
    {
        $license = $this->license($licenseId);
        $until = $endNow ? min((int) $license['paid_until'], $this->now()) : (int) $license['paid_until'];
        $this->db->execute("UPDATE {licenses} SET status = 'cancelled', paid_until = ? WHERE id = ?", [$until, $licenseId]);
        $this->audit('license.cancelled', $licenseId, $reason);
    }

    public function removeActivation(string $activationId, string $by): void
    {
        $a = $this->db->rows('SELECT * FROM {activations} WHERE id = ?', [$activationId])[0] ?? null;
        if ($a === null) {
            throw new Error(404, 'activation.not_found', 'Cihaz bulunamadı.');
        }
        $this->db->execute('UPDATE {activations} SET deactivated_at = ? WHERE id = ? AND deactivated_at IS NULL', [$this->now(), $activationId]);
        $this->audit('activation.deactivated', $a['license_id'], "$activationId ($by)");
    }

    /**
     * One paid order line → licenses, exactly once (the order line id is the key of the grants table, so a second
     * call — another hook, a retry, a stale order object — changes nothing). Returns an order note, or null when
     * this line was already handled.
     */
    /**
     * $grantKey identifies the sale line ("wc:item:12", "own:ord_…", "ext:<id>"); $orderRef groups lines of one
     * order for refunds ("wc:5", "own:ord_…", "ext:<id>"). $orderId is the WooCommerce order id when there is one.
     */
    public function grant(string $grantKey, string $orderRef, ?int $orderId, string $kind, string $edition, int $devices, int $days, int $qty, ?string $renewLicenseId, string $name, ?string $email, ?int $userId, string $source = 'woocommerce', string $product = Products::RANDEVU): ?string
    {
        return $this->db->transaction(function () use ($grantKey, $orderRef, $orderId, $kind, $edition, $devices, $days, $qty, $renewLicenseId, $name, $email, $userId, $source, $product) {
            if ($this->db->rows('SELECT grant_key FROM {grants} WHERE grant_key = ?', [$grantKey])) {
                return null;
            }
            $qty = max(1, $qty);
            if ($kind === 'renewal') {
                if ($renewLicenseId === null || $renewLicenseId === '') {
                    throw new Error(400, 'grant.no_license', 'Yenilenecek lisans seçilmemiş.');
                }
                // A Stok renewal must not lengthen a Randevu license (and the other way round).
                $renewed = $this->license($renewLicenseId);
                $this->requireProduct($renewed, $product, 'grant.wrong_product');
                $this->requireRenewable($renewed);
                $this->extend($renewLicenseId, $days * $qty, "Satış $orderRef");
                $ids = [$renewLicenseId];
                $note = 'Vernuko: lisans yenilendi (+' . ($days * $qty) . ' gün).';
            } else {
                $ids = [];
                for ($i = 0; $i < $qty; $i++) {
                    $ids[] = $this->createLicense($name, $email, $userId, $edition, $devices, $days, $source, $orderId, [], null, $product)['id'];
                }
                $note = 'Vernuko: ' . count($ids) . ' lisans oluşturuldu.';
            }
            $this->db->execute('INSERT INTO {grants} (grant_key, order_ref, kind, license_ids, days, created_at) VALUES (?, ?, ?, ?, ?, ?)',
                [$grantKey, $orderRef, $kind, implode(',', $ids), $days * $qty, $this->now()]);
            return $note;
        });
    }

    /** Refund/cancel: new licenses end now; renewal days are taken back. Returns how many lines were reverted. */
    public function revokeOrder(string $orderRef, string $reason): int
    {
        return $this->db->transaction(function () use ($orderRef, $reason) {
            $grants = $this->db->rows('SELECT * FROM {grants} WHERE order_ref = ? AND reverted_at IS NULL', [$orderRef]);
            foreach ($grants as $g) {
                foreach (array_filter(explode(',', $g['license_ids'])) as $id) {
                    $g['kind'] === 'renewal' ? $this->shorten($id, (int) $g['days'], $reason) : $this->cancel($id, true, $reason);
                }
                $this->db->execute('UPDATE {grants} SET reverted_at = ? WHERE grant_key = ?', [$this->now(), $g['grant_key']]);
            }
            return count($grants);
        });
    }

    /** New licenses sold in this order (not refunded), for the customer's e-mail and order page. */
    public function orderLicenses(string $orderRef): array
    {
        $ids = [];
        foreach ($this->db->rows("SELECT license_ids FROM {grants} WHERE order_ref = ? AND kind = 'new' AND reverted_at IS NULL ORDER BY created_at, grant_key", [$orderRef]) as $g) {
            array_push($ids, ...array_filter(explode(',', $g['license_ids'])));
        }
        return array_map(fn (string $id) => $this->license($id), $ids);
    }

    /** The renewed license of a renewal sale (for its confirmation page/e-mail). */
    public function orderRenewals(string $orderRef): array
    {
        $rows = $this->db->rows("SELECT license_ids FROM {grants} WHERE order_ref = ? AND kind = 'renewal' AND reverted_at IS NULL", [$orderRef]);
        return array_map(fn (array $g) => $this->license($g['license_ids']), $rows);
    }

    public function keySecret(): string
    {
        return $this->keySecret;
    }

    public function keyFor(string $licenseId): string
    {
        $this->license($licenseId);
        return Keys::derive($this->keySecret, $licenseId);
    }

    public function licenseByKeyHash(string $hash): ?array
    {
        return $this->db->rows('SELECT * FROM {licenses} WHERE key_hash = ?', [$hash])[0] ?? null;
    }

    public function license(string $licenseId): array
    {
        $row = $this->db->rows('SELECT * FROM {licenses} WHERE id = ?', [$licenseId])[0] ?? null;
        if ($row === null) {
            throw new Error(404, 'license.not_found', 'Lisans bulunamadı.');
        }
        return $row;
    }

    /**
     * $userId: a customer's own licenses — by account only. A WooCommerce account's e-mail can be changed without
     * confirmation, so matching on it would hand someone else's keys to whoever types their address. Licenses bought
     * without an account are reached through the e-mailed sign-in link ([vernuko_lisanslarim]), which proves the address.
     */
    public function licenses(?string $search = null, ?int $userId = null, int $limit = 200): array
    {
        $where = [];
        $params = [];
        if ($userId !== null) {
            $where[] = 'user_id = ?';
            $params[] = $userId;
        }
        if ($search !== null && trim($search) !== '') {
            // The note holds e.g. an App Store subscription's originalTransactionId.
            $where[] = '(id = ? OR customer_name LIKE ? OR customer_email LIKE ? OR note LIKE ?)';
            $like = '%' . trim($search) . '%';
            array_push($params, trim($search), $like, $like, $like);
        }
        $sql = 'SELECT * FROM {licenses}' . ($where ? ' WHERE ' . implode(' AND ', $where) : '') . ' ORDER BY created_at DESC LIMIT ' . max(1, min($limit, 500));
        return $this->db->rows($sql, $params);
    }

    public function activations(string $licenseId): array
    {
        return $this->db->rows('SELECT * FROM {activations} WHERE license_id = ? ORDER BY created_at', [$licenseId]);
    }

    public function effectiveEnd(array $license): int
    {
        if (!in_array($license['status'], ['active', 'past_due'], true)) {
            return (int) $license['paid_until'];
        }
        // A sandbox purchase costs nothing and can be repeated: enough for an App Review or TestFlight session, not a week.
        $tolerance = empty($license['sandbox']) ? $this->settings->paymentToleranceDays * 86400 : $this->settings->sandboxToleranceHours * 3600;
        return (int) $license['paid_until'] + $tolerance;
    }

    /**
     * A cancelled license (refunded sale, stopped by the seller, ended App Store subscription) is not brought back
     * by a renewal sale: a refunded license would return for the price of a renewal.
     */
    public function requireRenewable(array $license): void
    {
        if ($license['status'] === 'cancelled') {
            throw new Error(409, 'grant.cancelled', self::NOT_RENEWABLE);
        }
    }

    public const NOT_RENEWABLE = 'Bu lisans iptal veya iade edilmiş; yenilenemez. Yeni lisans satın alın veya destekle iletişime geçin.';

    /** Audit lines of the given actions since $sinceUnix, newest first (the admin's list of things that need a look). */
    public function auditLines(array $actions, int $sinceUnix, int $limit = 50): array
    {
        if ($actions === []) {
            return [];
        }
        $marks = implode(',', array_fill(0, count($actions), '?'));
        return $this->db->rows("SELECT at, action, detail FROM {audit} WHERE action IN ($marks) AND at >= ? ORDER BY at DESC, id DESC LIMIT " . max(1, min($limit, 200)), [...array_values($actions), $sinceUnix]);
    }

    public function audit(string $action, ?string $licenseId, string $detail): void
    {
        $this->db->execute('INSERT INTO {audit} (at, action, license_id, detail) VALUES (?, ?, ?, ?)', [$this->now(), $action, $licenseId, mb_substr($detail, 0, 1000)]);
    }

    public static function iso(int $unix): string
    {
        return gmdate('Y-m-d\TH:i:s\Z', $unix);
    }

    private function sign(array $license, string $activationId, string $deviceHash): string
    {
        $validUntil = $this->effectiveEnd($license);
        $refresh = min($this->now() + $this->settings->refreshDays * 86400, $validUntil);
        return $this->signer->sign([
            'v' => 1,
            'lid' => $license['id'],
            'prd' => (string) ($license['product'] ?? Products::RANDEVU),
            'ed' => $license['edition'],
            'feat' => array_values(array_filter(array_map('trim', explode(',', (string) $license['features'])))),
            'aid' => $activationId,
            'dev' => $deviceHash,
            'max' => (int) $license['max_devices'],
            'iat' => self::iso($this->now()),
            'exp' => self::iso($validUntil),
            'rfr' => self::iso($refresh),
            'grace' => $this->settings->offlineGraceDays,
        ]);
    }

    /** @return array{0:array,1:array} */
    private function findActivation(?string $activationId, ?string $deviceHash): array
    {
        if ($activationId === null || $activationId === '' || !$this->validDevice($deviceHash)) {
            throw new Error(400, 'request.activation', 'Etkinleştirme bilgisi eksik.');
        }
        $a = $this->db->rows('SELECT * FROM {activations} WHERE id = ?', [$activationId])[0] ?? null;
        if ($a === null || !hash_equals($a['device_hash'], $deviceHash)) {
            throw new Error(404, 'activation.not_found', 'Bu bilgisayarın etkinleştirmesi bulunamadı. Lisans anahtarıyla yeniden etkinleştirin.');
        }
        if ($a['deactivated_at'] !== null) {
            throw new Error(403, 'activation.removed', 'Lisans bu bilgisayardan kaldırılmış. Lisans anahtarıyla yeniden etkinleştirebilirsiniz.');
        }
        return [$this->license($a['license_id']), $a];
    }

    private function endedMessage(array $license): string
    {
        return 'Lisansın süresi ' . gmdate('d.m.Y', (int) $license['paid_until']) . ' tarihinde doldu. Verileriniz silinmez; yenileme sonrası devam edebilirsiniz.';
    }

    /** The key belongs to another Vernuko program: say which, so the customer picks the right key or program. */
    public function requireProduct(array $license, string $product, string $code = 'license.wrong_product'): void
    {
        $own = (string) ($license['product'] ?? Products::RANDEVU);
        if ($own !== $product) {
            throw new Error(409, $code, 'Bu lisans anahtarı ' . Products::name($own) . ' içindir; ' . Products::name($product) . ' için kullanılamaz.');
        }
    }

    public function requireDevice(?string $deviceHash): void
    {
        if (!$this->validDevice($deviceHash)) {
            throw new Error(400, 'request.device', 'Cihaz bilgisi eksik.');
        }
    }

    private function validDevice(?string $deviceHash): bool
    {
        return is_string($deviceHash) && strlen($deviceHash) >= 16 && strlen($deviceHash) <= 128 && ctype_alnum($deviceHash);
    }
}

/**
 * Masaüstünün çağırdığı uç noktalar, WordPress'ten bağımsız: [HTTP durum kodu, JSON gövdesi].
 * Yollar: v1/activate, v1/refresh, v1/deactivate, v1/trial, v1/updates/permission, v1/appstore (iPhone/iPad: App Store
 * satın alması → v1/activate ile aynı yanıt; $appStore null ise "kurulu değil").
 */
final class Api
{
    /** @param AppStoreSales|(\Closure():?AppStoreSales)|null $appStore a closure is called once, when a request needs App Store */
    public function __construct(private readonly Issuer $issuer, private AppStoreSales|\Closure|null $appStore = null)
    {
    }

    /** @return array{0:int,1:array} */
    public function handle(string $route, array $body): array
    {
        try {
            $result = match ($route) {
                'v1/activate' => $this->issuer->activate(self::str($body, 'licenseKey'), self::str($body, 'deviceHash'), self::str($body, 'machineLabel'), self::str($body, 'product')),
                'v1/refresh' => $this->refresh(self::str($body, 'activationId'), self::str($body, 'deviceHash'), self::str($body, 'product')),
                'v1/deactivate' => $this->issuer->deactivate(self::str($body, 'activationId'), self::str($body, 'deviceHash')),
                'v1/trial' => $this->issuer->trial(self::str($body, 'deviceHash'), self::str($body, 'product')),
                'v1/updates/permission' => $this->issuer->updatePermission(self::str($body, 'activationId'), self::str($body, 'deviceHash')),
                'v1/appstore' => ($this->appStore() ?? throw new Error(503, 'appstore.not_configured', 'App Store satışı bu sunucuda kurulu değil.'))
                    ->purchase(self::str($body, 'transactionId'), self::str($body, 'deviceHash'), self::str($body, 'product'), self::str($body, 'machineLabel')),
                default => throw new Error(404, 'request.unknown', 'Bilinmeyen işlem.'),
            };
            return [200, $result];
        } catch (Error $e) {
            return [$e->status, ['code' => $e->errorCode, 'message' => $e->getMessage()]];
        } catch (\Throwable $e) {
            return self::serverError($e, $route);
        }
    }

    /**
     * A failure that is not the caller's doing (database down, a bug): the usual error reply instead of a PHP fatal.
     * The server's log gets where it happened, not the message: that can carry SQL and stored values.
     * @return array{0:int,1:array}
     */
    public static function serverError(\Throwable $e, string $route): array
    {
        self::log($e, $route);
        return [500, ['code' => 'server.error', 'message' => 'Sunucuda geçici bir sorun oluştu. Biraz sonra tekrar deneyin.']];
    }

    /** Where an unexpected failure happened, for the server's log (never its message; see serverError). */
    public static function log(\Throwable $e, string $where): void
    {
        error_log('Vernuko Lisans: ' . $where . ' — ' . get_class($e) . ' (' . basename($e->getFile()) . ':' . $e->getLine() . ')');
    }

    /** An App Store license is first brought up to date with Apple (at most once a day; AppStoreSales::sync). */
    private function refresh(?string $activationId, ?string $deviceHash, ?string $product): array
    {
        $license = $this->issuer->activationLicense($activationId, $deviceHash);
        if ($license !== null && $license['source'] === Issuer::SOURCE_APPSTORE) {
            $this->appStore()?->sync($license);
        }
        return $this->issuer->refresh($activationId, $deviceHash, $product);
    }

    private function appStore(): ?AppStoreSales
    {
        if ($this->appStore instanceof \Closure) {
            $this->appStore = ($this->appStore)();
        }
        return $this->appStore;
    }

    /** Velopack dosyası: yalnızca düz dosya adı, klasörün içinde. */
    public static function safeReleaseFile(string $root, string $file): ?string
    {
        if ($root === '' || $file === '' || strlen($file) > 200 || $file[0] === '.' || preg_match('/^[A-Za-z0-9._-]+$/', $file) !== 1) {
            return null;
        }
        $base = realpath($root);
        $full = realpath($root . DIRECTORY_SEPARATOR . $file);
        return $base !== false && $full !== false && str_starts_with($full, $base . DIRECTORY_SEPARATOR) && is_file($full) ? $full : null;
    }

    private static function str(array $body, string $name): ?string
    {
        return isset($body[$name]) && is_string($body[$name]) ? $body[$name] : null;
    }
}
