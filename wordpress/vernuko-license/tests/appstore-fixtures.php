<?php
/**
 * Test helpers for App Store purchases (used by appstore-test.php and fake-apple-server.php; not shipped):
 * a certificate chain shaped like Apple's (root ← intermediate ← leaf, with Apple's marker extensions), JWS signing
 * like Apple's signedTransactionInfo, and a check of the bearer token the plugin sends to Apple.
 */

use Vernuko\License\AppStore;
use Vernuko\License\Signer;

final class FakeApple
{
    /**
     * A new chain: root (P-384, like Apple Root CA - G3), intermediate (CA, marker 1.2.840.113635.100.6.2.1) and leaf
     * (P-256, marker 1.2.840.113635.100.6.11.1). $markers false: the same chain without Apple's marker extensions.
     * @return array{root:string,intermediate:string,leaf:string,leafKey:string} PEM texts
     */
    public static function chain(bool $markers = true): array
    {
        $cnf = self::config();
        $opts = static fn (string $section): array => ['config' => $cnf, 'x509_extensions' => $section, 'digest_alg' => 'sha384'];
        $ec = static fn (string $curve) => openssl_pkey_new(['private_key_type' => OPENSSL_KEYTYPE_EC, 'curve_name' => $curve, 'config' => $cnf]);
        $rootKey = $ec('secp384r1');
        $root = openssl_csr_sign(openssl_csr_new(['commonName' => 'Test Root CA - G3', 'organizationName' => 'Vernuko Test'], $rootKey, $opts('v3_root')), null, $rootKey, 3650, $opts('v3_root'), 1);
        $interKey = $ec('secp384r1');
        $inter = openssl_csr_sign(openssl_csr_new(['commonName' => 'Test Worldwide Developer Relations CA', 'organizationalUnitName' => 'G6'], $interKey, $opts('v3_root')), $root, $rootKey, 3650, $opts($markers ? 'v3_inter' : 'v3_inter_plain'), 2);
        $leafKey = $ec('prime256v1');
        $leaf = openssl_csr_sign(openssl_csr_new(['commonName' => 'Test App Store Receipt Signing'], $leafKey, $opts('v3_root')), $inter, $interKey, 3650, $opts($markers ? 'v3_leaf' : 'v3_leaf_plain'), 3);
        if ($root === false || $inter === false || $leaf === false) {
            throw new RuntimeException('Test sertifikaları oluşturulamadı: ' . openssl_error_string());
        }
        openssl_x509_export($root, $rootPem);
        openssl_x509_export($inter, $interPem);
        openssl_x509_export($leaf, $leafPem);
        openssl_pkey_export($leafKey, $leafKeyPem, null, ['config' => $cnf]);
        return ['root' => $rootPem, 'intermediate' => $interPem, 'leaf' => $leafPem, 'leafKey' => $leafKeyPem];
    }

    /** x5c header value: standard base64 DER, leaf first. */
    public static function x5c(array $chain): array
    {
        return array_map(static fn (string $pem) => preg_replace('/-----[^-]+-----|\s+/', '', $pem), [$chain['leaf'], $chain['intermediate'], $chain['root']]);
    }

    /** Signs $payload as Apple signs signedTransactionInfo (ES256, raw r||s, x5c header). */
    public static function jws(array $payload, array $chain, ?array $x5c = null, ?string $keyPem = null): string
    {
        $input = Signer::b64url(json_encode(['alg' => 'ES256', 'x5c' => $x5c ?? self::x5c($chain)], JSON_UNESCAPED_SLASHES))
            . '.' . Signer::b64url(json_encode($payload, JSON_UNESCAPED_SLASHES));
        openssl_sign($input, $der, openssl_pkey_get_private($keyPem ?? $chain['leafKey']), OPENSSL_ALGO_SHA256);
        return $input . '.' . Signer::b64url(Signer::derToP1363($der));
    }

    /**
     * Apple's answer to Get All Subscription Statuses (GET /inApps/v1/subscriptions/{anyTransactionId}) built from one
     * environment's transactions (transactionId → fields): the subscription $anyTransactionId belongs to (its
     * originalTransactionId) with its latest transaction — the one bought last (purchaseDate, then the higher id).
     * Null when no transaction has that id (Apple: 404). $sign replaces the signing of signedTransactionInfo.
     * @return array{environment:string,bundleId:mixed,data:array}|null the StatusResponse
     */
    public static function statuses(array $transactions, string $anyTransactionId, string $environment, array $chain, ?callable $sign = null): ?array
    {
        $asked = $transactions[$anyTransactionId] ?? null;
        if (!is_array($asked) || isset($asked['_status'])) {
            return null;
        }
        $original = (string) ($asked['originalTransactionId'] ?? $anyTransactionId);
        $latest = null;
        foreach ($transactions as $id => $tx) {
            if (!is_array($tx) || isset($tx['_status']) || (string) ($tx['originalTransactionId'] ?? $id) !== $original) {
                continue;
            }
            $key = [(int) ($tx['purchaseDate'] ?? 0), strlen((string) $id), (string) $id];
            if ($latest === null || $key > $latest[0]) {
                $latest = [$key, $tx];
            }
        }
        $tx = $latest[1] + ['environment' => $environment, 'signedDate' => time() * 1000];
        $status = isset($tx['revocationDate']) ? 5 : ((int) ($tx['expiresDate'] ?? 0) > time() * 1000 ? 1 : 2);
        $renewal = ['originalTransactionId' => $original, 'productId' => $tx['productId'] ?? null, 'autoRenewProductId' => $tx['productId'] ?? null,
            'autoRenewStatus' => $status === 1 ? 1 : 0, 'environment' => $environment, 'signedDate' => $tx['signedDate']];
        return ['environment' => $environment, 'bundleId' => $tx['bundleId'] ?? null, 'data' => [[
            'subscriptionGroupIdentifier' => (string) ($tx['subscriptionGroupIdentifier'] ?? '21000001'),
            'lastTransactions' => [[
                'originalTransactionId' => $original,
                'status' => $status,
                'signedTransactionInfo' => $sign !== null ? $sign($tx) : self::jws($tx, $chain),
                'signedRenewalInfo' => self::jws($renewal, $chain),
            ]],
        ]]];
    }

    /**
     * The claims of a valid App Store Server API bearer token signed by $publicKey, or null: header alg ES256 + kid +
     * typ JWT; payload iss, iat, exp (at most 60 minutes after iat), aud "appstoreconnect-v1", bid; 64-byte r||s signature.
     */
    public static function tokenClaims(string $authorization, OpenSSLAsymmetricKey $publicKey): ?array
    {
        if (preg_match('/^Bearer ([A-Za-z0-9_-]+)\.([A-Za-z0-9_-]+)\.([A-Za-z0-9_-]+)$/', $authorization, $m) !== 1) {
            return null;
        }
        $decode = static fn (string $s) => base64_decode(strtr($s, '-_', '+/') . str_repeat('=', (4 - strlen($s) % 4) % 4), true);
        $header = json_decode((string) $decode($m[1]), true);
        $claims = json_decode((string) $decode($m[2]), true);
        $sig = (string) $decode($m[3]);
        $ok = is_array($header) && is_array($claims) && strlen($sig) === 64
            && ($header['alg'] ?? null) === 'ES256' && ($header['typ'] ?? null) === 'JWT' && is_string($header['kid'] ?? null) && $header['kid'] !== ''
            && is_string($claims['iss'] ?? null) && is_int($claims['iat'] ?? null) && is_int($claims['exp'] ?? null)
            && $claims['exp'] > $claims['iat'] && $claims['exp'] - $claims['iat'] <= 3600
            && ($claims['aud'] ?? null) === 'appstoreconnect-v1' && is_string($claims['bid'] ?? null)
            && openssl_verify($m[1] . '.' . $m[2], AppStore::p1363ToDer($sig), $publicKey, OPENSSL_ALGO_SHA256) === 1;
        return $ok ? ['header' => $header] + $claims : null;
    }

    private static function config(): string
    {
        $cnf = <<<'CNF'
            [ req ]
            default_bits = 2048
            distinguished_name = dn
            [ dn ]
            [ v3_root ]
            basicConstraints = critical, CA:TRUE
            keyUsage = critical, keyCertSign, cRLSign
            subjectKeyIdentifier = hash
            [ v3_inter ]
            basicConstraints = critical, CA:TRUE, pathlen:0
            keyUsage = critical, keyCertSign, cRLSign
            1.2.840.113635.100.6.2.1 = ASN1:NULL
            [ v3_inter_plain ]
            basicConstraints = critical, CA:TRUE, pathlen:0
            keyUsage = critical, keyCertSign, cRLSign
            [ v3_leaf ]
            basicConstraints = critical, CA:FALSE
            keyUsage = critical, digitalSignature
            1.2.840.113635.100.6.11.1 = ASN1:NULL
            [ v3_leaf_plain ]
            basicConstraints = critical, CA:FALSE
            keyUsage = critical, digitalSignature

            CNF;
        // Named by its content and written atomically: test processes running side by side share it safely.
        $file = sys_get_temp_dir() . '/vernuko-fake-apple-' . substr(hash('sha256', $cnf), 0, 16) . '.cnf';
        if (!is_file($file)) {
            $tmp = $file . '.' . bin2hex(random_bytes(4));
            file_put_contents($tmp, $cnf);
            rename($tmp, $file);
        }
        return $file;
    }
}
