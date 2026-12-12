<?php
/**
 * Kendi satış sistemi (WooCommerce olmadan) ve dış sistemler için satış bağlantısı — WordPress'ten bağımsız.
 * Ödeme sağlayıcıları (iyzico, PayTR) src/Payments.php içindedir; burada yalnızca siparişin yaşam döngüsü var:
 * bekliyor → ödendi (tutar sağlayıcıdan doğrulanınca, tam bir kez lisans) → iade.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

namespace Vernuko\License;

final class Validate
{
    public static function email(string $email): bool
    {
        return filter_var($email, FILTER_VALIDATE_EMAIL) !== false;
    }

    /** T.C. kimlik numarası (11 hane, iki kontrol hanesi). */
    public static function tckn(string $v): bool
    {
        if (preg_match('/^[1-9][0-9]{10}$/', $v) !== 1) {
            return false;
        }
        $d = array_map('intval', str_split($v));
        $tenth = ((($d[0] + $d[2] + $d[4] + $d[6] + $d[8]) * 7 - ($d[1] + $d[3] + $d[5] + $d[7])) % 10 + 10) % 10;
        return $tenth === $d[9] && array_sum(array_slice($d, 0, 10)) % 10 === $d[10];
    }

    /** Vergi kimlik numarası (10 hane), masaüstündeki TaxNumberValidator ile aynı algoritma. */
    public static function vkn(string $v): bool
    {
        if (preg_match('/^[0-9]{10}$/', $v) !== 1) {
            return false;
        }
        $sum = 0;
        for ($i = 0; $i < 9; $i++) {
            $t = ((int) $v[$i] + 9 - $i) % 10;
            $x = ($t * (1 << (9 - $i))) % 9;
            $sum += ($t !== 0 && $x === 0) ? 9 : $x;
        }
        return (10 - ($sum % 10)) % 10 === (int) $v[9];
    }

    /** Turkish mobile/landline → +90XXXXXXXXXX, or null. */
    public static function phone(string $v): ?string
    {
        $digits = preg_replace('/\D+/', '', $v);
        if (str_starts_with($digits, '90') && strlen($digits) === 12) {
            $digits = substr($digits, 2);
        } elseif (str_starts_with($digits, '0') && strlen($digits) === 11) {
            $digits = substr($digits, 1);
        }
        return strlen($digits) === 10 && $digits[0] !== '0' ? '+90' . $digits : null;
    }
}

/** A plan sold on the site: price in kuruş (TRY), for one Vernuko program (plans saved before 1.4.0: Randevu). */
final class Plan
{
    public function __construct(
        public readonly string $id,
        public readonly string $name,
        public readonly int $priceKurus,
        public readonly string $kind = 'new',
        public readonly string $edition = 'Standart',
        public readonly int $devices = 1,
        public readonly int $days = 365,
        public readonly string $product = Products::RANDEVU,
    ) {
    }

    /** @param array<string,mixed> $a */
    public static function fromArray(string $id, array $a): self
    {
        $product = is_string($a['product'] ?? null) && Products::valid($a['product']) ? $a['product'] : Products::RANDEVU;
        return new self($id, (string) ($a['name'] ?? $id), max(0, (int) ($a['price_kurus'] ?? 0)), ($a['kind'] ?? 'new') === 'renewal' ? 'renewal' : 'new',
            (string) ($a['edition'] ?? 'Standart') ?: 'Standart', max(1, min(50, (int) ($a['devices'] ?? 1))), max(1, (int) ($a['days'] ?? 365)), $product);
    }

    public function toArray(): array
    {
        return ['name' => $this->name, 'price_kurus' => $this->priceKurus, 'kind' => $this->kind, 'edition' => $this->edition, 'devices' => $this->devices, 'days' => $this->days, 'product' => $this->product];
    }

    public function productName(): string
    {
        return Products::name($this->product);
    }

    /** "1 yıl", "6 ay", "45 gün" (a no-break space keeps them together). */
    public function durationText(): string
    {
        return self::duration($this->days);
    }

    public static function duration(int $days): string
    {
        if ($days % 365 === 0) {
            return ($days / 365) . "\u{00A0}yıl";
        }
        if ($days % 30 === 0) {
            return ($days / 30) . "\u{00A0}ay";
        }
        return $days . "\u{00A0}gün";
    }

    /** "1 bilgisayar, 1 yıl" — the same words on the price receipt, the checkout form and the e-mail. */
    public function summary(): string
    {
        return $this->devices . ' bilgisayar, ' . $this->durationText();
    }

    public function priceText(): string
    {
        return number_format($this->priceKurus / 100, 2, ',', '.') . ' TL';
    }

    /**
     * Turkish price input → kuruş, or null. "4.990,00", "4990", "4.990" (thousands), "49,90"; a single dot followed by
     * one or two digits is the decimal point ("49.90" — it used to become 4.990,00 TL). Anything else is rejected.
     */
    public static function parsePrice(string $text): ?int
    {
        $t = str_replace([' ', "\u{00A0}", 'TL', 'tl', '₺'], '', trim($text));
        if (preg_match('/^(\d+|\d{1,3}(\.\d{3})+)(,\d{1,2})?$/', $t) === 1) {
            $t = str_replace(['.', ','], ['', '.'], $t);
        } elseif (preg_match('/^\d+\.\d{1,2}$/', $t) !== 1) {
            return null;
        }
        return (int) round(((float) $t) * 100);
    }
}

final class Orders
{
    /** Days an unpaid order is kept when no payment was started for it (it holds personal data for nothing). */
    public const STALE_DAYS = 3;
    /** Days a pending order is kept once a payment was started: the customer may have paid without the site hearing of it. */
    public const STARTED_DAYS = 30;
    /** Audit action: the provider confirms a payment that could not be turned into a license. The admin must look at it. */
    public const UNMATCHED = 'order.unmatched';
    /** Audit action: a pending order with a started payment was deleted after STARTED_DAYS without a result. */
    public const PURGED = 'order.purged';

    public function __construct(private readonly Db $db, private readonly Issuer $issuer)
    {
    }

    /** Order ids are letters and digits only (PayTR's merchant_oid rule). */
    public static function newId(): string
    {
        return 'VK' . strtoupper(bin2hex(random_bytes(10)));
    }

    /** Whether a string has the shape of an order number of this plugin (a provider's account may carry other payments). */
    public static function isOrderId(string $id): bool
    {
        return preg_match('/^VK[0-9A-F]{20}$/D', $id) === 1;
    }

    /**
     * Validates the checkout form and stores a pending order. $renewLicenseKey: for renewals, the customer's key.
     * @param array<string,string> $f name, email, phone, company, tax_office, tax_number, address, city
     */
    public function create(Plan $plan, string $provider, array $f, ?string $renewLicenseKey, string $ip): array
    {
        $name = trim($f['name'] ?? '');
        $email = strtolower(trim($f['email'] ?? ''));
        $phone = Validate::phone($f['phone'] ?? '');
        $tax = preg_replace('/\s+/', '', $f['tax_number'] ?? '');
        $errors = [];
        if (mb_strlen($name) < 3 || !str_contains($name, ' ')) {
            $errors[] = 'Ad ve soyadınızı yazın.';
        }
        if (!Validate::email($email)) {
            $errors[] = 'Geçerli bir e-posta adresi yazın; lisans anahtarı buraya gönderilir.';
        }
        if ($phone === null) {
            $errors[] = 'Cep telefonu numaranızı yazın (ör. 0532 123 45 67).';
        }
        if (trim($f['address'] ?? '') === '' || trim($f['city'] ?? '') === '') {
            $errors[] = 'Fatura adresi ve şehir gerekli.';
        }
        if ($tax !== '' && !(strlen($tax) === 10 ? Validate::vkn($tax) : Validate::tckn($tax))) {
            $errors[] = 'Vergi numarası geçersiz: firma için 10 haneli VKN, şahıs için 11 haneli T.C. kimlik numarası.';
        }
        if ($plan->priceKurus <= 0) {
            $errors[] = 'Bu paketin fiyatı tanımlı değil.';
        }
        $renewId = null;
        if ($plan->kind === 'renewal') {
            $normalized = Keys::normalize($renewLicenseKey);
            $license = $normalized === null ? null : ($this->db->rows('SELECT id, status, product FROM {licenses} WHERE key_hash = ?', [Keys::hash($normalized)])[0] ?? null);
            if ($license === null) {
                $errors[] = 'Yenilenecek lisans anahtarı bulunamadı.';
            } elseif (($license['product'] ?? Products::RANDEVU) !== $plan->product) {
                $errors[] = 'Bu anahtar ' . Products::name($license['product']) . ' içindir; bu paket ' . $plan->productName() . ' yenilemesidir.';
            } elseif ($license['status'] === 'cancelled') {
                // Refused before any money is taken (Issuer::grant refuses it too).
                $errors[] = Issuer::NOT_RENEWABLE;
            } else {
                $renewId = $license['id'];
            }
        }
        if ($errors) {
            throw new Error(400, 'order.invalid', implode(' ', $errors));
        }

        $order = [
            'id' => self::newId(), 'plan_id' => $plan->id, 'kind' => $plan->kind, 'renew_license_id' => $renewId, 'amount' => $plan->priceKurus,
            'currency' => 'TRY', 'provider' => $provider, 'status' => 'pending', 'customer_name' => mb_substr($name, 0, 200), 'email' => mb_substr($email, 0, 200),
            'phone' => $phone, 'company' => self::opt($f['company'] ?? '', 200), 'tax_office' => self::opt($f['tax_office'] ?? '', 100), 'tax_number' => $tax ?: null,
            'address' => self::opt($f['address'] ?? '', 500), 'city' => self::opt($f['city'] ?? '', 100), 'ip' => mb_substr($ip, 0, 64), 'created_at' => $this->issuer->now(),
            // What was bought (devices, days, edition): a plan edited or deleted while the payment page was open must
            // neither change nor block what this order gets.
            'plan_snapshot' => json_encode($plan->toArray(), JSON_UNESCAPED_UNICODE),
        ];
        $this->db->execute('INSERT INTO {orders} (' . implode(',', array_keys($order)) . ') VALUES (' . implode(',', array_fill(0, count($order), '?')) . ')', array_values($order));
        return $this->find($order['id']);
    }

    /** The plan as it was when the order was placed (older orders: the current definition, if it still exists). */
    public static function planFor(array $order, array $plans): ?Plan
    {
        $snapshot = is_string($order['plan_snapshot'] ?? null) ? json_decode($order['plan_snapshot'], true) : null;
        if (is_array($snapshot)) {
            return Plan::fromArray((string) $order['plan_id'], $snapshot);
        }
        return $plans[$order['plan_id']] ?? null;
    }

    /**
     * Unpaid orders hold personal data for nothing and are deleted (paid ones never): failed ones and those whose
     * payment was never started after STALE_DAYS. An order whose payment WAS started (it has the provider's token) may
     * have been paid without the site hearing of it — the customer closed the tab, a notification got lost — so it is
     * kept for STARTED_DAYS and its deletion is written to the audit log (order number only).
     * $ask (the daily run): fn(array $order) asks the provider about such an order and records the answer
     * (settleIyzico, settleStripe). $askProviders: the providers that can be asked, iyzico and Stripe; PayTR reports
     * by itself and this plugin knows no PayTR result query. Each order is asked from an hour after it was placed,
     * at most once a day while it is fresh, once a week afterwards, and once more before it is given up; at most
     * $maxAsked orders and about 20 seconds per run, longest-waiting first.
     * @param string[] $askProviders
     */
    public function purgeStale(?callable $ask = null, int $maxAsked = 30, array $askProviders = ['iyzico']): void
    {
        $now = $this->issuer->now();
        $stale = $now - self::STALE_DAYS * 86400;
        $givenUp = $now - self::STARTED_DAYS * 86400;
        $askProviders = array_values(array_intersect($askProviders, ['iyzico', 'stripe']));
        if ($ask !== null && $askProviders) {
            $until = microtime(true) + 20;
            $due = $this->db->rows("SELECT id, created_at, checked_at FROM {orders} WHERE status = 'pending' AND provider IN (" . implode(',', array_fill(0, count($askProviders), '?')) . ") AND provider_token IS NOT NULL AND created_at < ? AND (checked_at IS NULL OR checked_at < ?) ORDER BY checked_at, created_at LIMIT 500",
                [...$askProviders, $now - 3600, $now - 86400]);
            foreach ($due as $o) {
                $weekly = (int) $o['created_at'] < $stale && (int) $o['created_at'] >= $givenUp;
                if ($weekly && $o['checked_at'] !== null && (int) $o['checked_at'] > $now - 7 * 86400) {
                    continue;
                }
                if ($maxAsked-- <= 0 || microtime(true) > $until) {
                    break;
                }
                $this->db->execute('UPDATE {orders} SET checked_at = ? WHERE id = ?', [$now, $o['id']]);
                $ask($this->find((string) $o['id']));
            }
        }
        $this->db->execute("DELETE FROM {orders} WHERE (status = 'failed' OR (status = 'pending' AND provider_token IS NULL)) AND created_at < ?", [$stale]);
        foreach ($this->db->rows("SELECT id, provider FROM {orders} WHERE status = 'pending' AND provider_token IS NOT NULL AND created_at < ?", [$givenUp]) as $o) {
            $this->db->execute("DELETE FROM {orders} WHERE id = ? AND status = 'pending'", [$o['id']]);
            $this->issuer->audit(self::PURGED, null, "{$o['id']}: {$o['provider']} ödemesi başlatılmıştı, " . self::STARTED_DAYS . ' günde sonuç gelmedi; sipariş silindi');
        }
    }

    /** The provider's token of a started payment (iyzico's token, Stripe's session id: the result can be asked with it later). */
    public function setProviderToken(string $id, string $token): void
    {
        $this->db->execute('UPDATE {orders} SET provider_token = ? WHERE id = ?', [mb_substr($token, 0, 200), $id]);
    }

    /**
     * Asks iyzico for the result of an order's payment (signature checked) and records it. $token: from the
     * customer's return, or the one stored with the order. $plan: fn(array $order): Plan. $onPaid: fn(array $result)
     * with paid()'s result (the customer's e-mail). $quiet: no audit line when iyzico simply has no result (the daily run).
     * @return string 'paid'; 'review' (iyzico's fraud check is pending; ask again later); 'failed'; 'unknown' (iyzico
     *         could not be asked, has no result, or its answer did not verify: nothing changed); 'unmatched' (iyzico
     *         confirms a payment that could not be recorded; see UNMATCHED)
     */
    public function settleIyzico(Iyzico $iyzico, string $orderId, string $token, callable $plan, ?callable $onPaid = null, bool $quiet = false): string
    {
        try {
            $r = $iyzico->retrieve($token);
            if ($r['orderId'] !== $orderId) {
                throw new Error(400, 'pay.order', 'Ödeme başka bir siparişe ait.');
            }
        } catch (Error $e) {
            if (!$quiet || $e->errorCode !== 'pay.iyzico') {
                $this->issuer->audit('order.iyzico_error', null, "$orderId: " . $e->getMessage());
            }
            return 'unknown';
        }
        if ($r['paid']) {
            return $this->record('iyzico', $orderId, $r['paymentId'], $r['paidKurus'], $r['currency'], $plan, $onPaid);
        }
        if ($r['review']) {
            $this->issuer->audit('order.iyzico_review', null, "$orderId: iyzico dolandırıcılık kontrolü sürüyor; sipariş bekliyor");
            return 'review';
        }
        $this->failed($orderId, $r['reason']);
        return 'failed';
    }

    /**
     * Asks Stripe for the result of an order's payment page and records it. $sessionId: the one stored with the
     * order. $plan, $onPaid, $quiet: as settleIyzico().
     * @return string as settleStripeSession(); 'unknown' also when Stripe could not be asked
     */
    public function settleStripe(Stripe $stripe, string $orderId, string $sessionId, callable $plan, ?callable $onPaid = null, bool $quiet = false): string
    {
        try {
            $r = $stripe->retrieve($sessionId);
        } catch (Error $e) {
            if (!$quiet) {
                $this->issuer->audit('order.stripe_error', null, "$orderId: " . $e->getMessage());
            }
            return 'unknown';
        }
        return $this->settleStripeSession($r, $orderId, $plan, $onPaid, $quiet);
    }

    /**
     * Records a Stripe payment page's state. $r: Stripe::session(), of a session Stripe itself returned or signed
     * (never anything the browser sent). $orderId: the order that was asked about; null for a webhook event, where
     * the session names its order.
     * @return string 'paid'; 'review' (the page was completed with a payment that confirms later; the order waits);
     *         'failed' (the page expired unpaid); 'unknown' (not finished yet, or the session belongs to another
     *         order: nothing changed); 'unmatched' (Stripe confirms a payment that could not be recorded; see UNMATCHED)
     */
    public function settleStripeSession(array $r, ?string $orderId, callable $plan, ?callable $onPaid = null, bool $quiet = false): string
    {
        if ($orderId !== null && $r['orderId'] !== $orderId) {
            $this->issuer->audit('order.stripe_error', null, "$orderId: Stripe oturumu başka bir siparişe ait");
            return 'unknown';
        }
        $orderId = $r['orderId'];
        if ($r['state'] === 'paid') {
            return $this->record('stripe', $orderId, $r['paymentId'], $r['paidKurus'], $r['currency'], $plan, $onPaid);
        }
        if ($r['state'] === 'waiting') {
            if (!$quiet) {
                $this->issuer->audit('order.stripe_waiting', null, "$orderId: Stripe ödemesi henüz kesinleşmedi; sipariş bekliyor");
            }
            return 'review';
        }
        if ($r['state'] === 'failed') {
            $this->failed($orderId, $r['reason']);
            return 'failed';
        }
        return 'unknown';
    }

    /**
     * Records PayTR's notification ($n: Paytr::notification()'s verified result). $plan, $onPaid: as settleIyzico().
     * @return string 'paid', 'failed' or 'unmatched' (PayTR confirms a payment that could not be recorded; see UNMATCHED)
     */
    public function settlePaytr(array $n, callable $plan, ?callable $onPaid = null): string
    {
        if (!$n['paid']) {
            $this->failed($n['orderId'], $n['reason']);
            return 'failed';
        }
        return $this->record('paytr', $n['orderId'], 'paytr:' . $n['orderId'], $n['totalKurus'], $n['currency'], $plan, $onPaid);
    }

    /**
     * A payment the provider confirmed → paid(). When that is refused (the order is unknown or was deleted, the amount
     * is short, its plan or the license to renew is gone) the money is with the seller and nobody got a license: one
     * audit line with the order number and the amount, for the admin's list.
     */
    private function record(string $provider, string $orderId, string $providerRef, int $paidKurus, string $currency, callable $plan, ?callable $onPaid): string
    {
        try {
            $result = $this->paid($orderId, $provider, $providerRef, $paidKurus, $currency, $plan($this->find($orderId)));
        } catch (Error $e) {
            $this->issuer->audit(self::UNMATCHED, null, "$provider, sipariş $orderId, " . number_format($paidKurus / 100, 2, ',', '.') . " $currency ödendi: " . $e->getMessage());
            return 'unmatched';
        }
        if ($onPaid !== null) {
            $onPaid($result);
        }
        return 'paid';
    }

    public function find(string $id): array
    {
        $row = $this->db->rows('SELECT * FROM {orders} WHERE id = ?', [$id])[0] ?? null;
        if ($row === null) {
            throw new Error(404, 'order.not_found', 'Sipariş bulunamadı.');
        }
        return $row;
    }

    /**
     * Payment confirmed BY THE PROVIDER (never by the browser): the paid amount must equal the order amount.
     * Safe to call again for the same order (provider retries, page reloads): licenses are granted once.
     * @return array{order:array,granted:bool,licenses:array,renewed:array} granted: true only the first time (send the e-mail then)
     */
    public function paid(string $id, string $provider, string $providerRef, int $paidKurus, string $currency, Plan $plan): array
    {
        $result = $this->db->transaction(function () use ($id, $provider, $providerRef, $paidKurus, $currency, $plan) {
            $order = $this->find($id);
            if ($order['provider'] !== $provider) {
                throw new Error(400, 'order.provider', 'Ödeme sağlayıcısı siparişle uyuşmuyor.');
            }
            if ($order['status'] === 'refunded') {
                return $order;
            }
            // Installments may add interest paid by the customer (more than the price); less is never accepted.
            if ($paidKurus < (int) $order['amount'] || strtoupper($currency) !== $order['currency']) {
                return null; // recorded below, outside the transaction
            }
            if ($order['status'] !== 'paid') {
                $this->db->execute("UPDATE {orders} SET status = 'paid', provider_ref = ?, paid_at = ? WHERE id = ?", [$providerRef, $this->issuer->now(), $id]);
            }
            $name = $order['company'] ?: $order['customer_name'];
            $granted = $this->issuer->grant("own:$id", "own:$id", null, $order['kind'], $plan->edition, $plan->devices, $plan->days, 1, $order['renew_license_id'], $name, $order['email'], null, 'own', $plan->product) !== null;
            return $this->find($id) + ['_granted' => $granted];
        });

        if ($result === null) {
            $order = $this->find($id);
            $this->db->execute("UPDATE {orders} SET status = 'mismatch', provider_ref = ? WHERE id = ? AND status = 'pending'", [$providerRef, $id]);
            $this->issuer->audit('order.amount_mismatch', null, "$id: beklenen {$order['amount']} {$order['currency']}, gelen $paidKurus $currency");
            throw new Error(409, 'order.amount', 'Ödenen tutar siparişle uyuşmuyor; lisans oluşturulmadı.');
        }

        $granted = (bool) ($result['_granted'] ?? false);
        unset($result['_granted']);
        return ['order' => $result, 'granted' => $granted, 'licenses' => $this->issuer->orderLicenses("own:$id"), 'renewed' => $this->issuer->orderRenewals("own:$id")];
    }

    public function failed(string $id, string $reason): void
    {
        $this->db->execute("UPDATE {orders} SET status = 'failed' WHERE id = ? AND status = 'pending'", [$id]);
        $this->issuer->audit('order.failed', null, "$id: " . mb_substr($reason, 0, 300));
    }

    /** The money was returned in the provider's panel: stop the license (data on the customer's PC stays). */
    public function refunded(string $id, string $by): void
    {
        $this->db->transaction(function () use ($id, $by) {
            $order = $this->find($id);
            if ($order['status'] !== 'paid') {
                throw new Error(400, 'order.not_paid', 'Yalnızca ödenmiş sipariş iade edilebilir.');
            }
            $this->issuer->revokeOrder("own:$id", "Sipariş $id iade ($by)");
            $this->db->execute("UPDATE {orders} SET status = 'refunded', refunded_at = ? WHERE id = ?", [$this->issuer->now(), $id]);
        });
    }

    public function list(?string $search = null, int $limit = 200): array
    {
        if ($search !== null && trim($search) !== '') {
            $like = '%' . trim($search) . '%';
            return $this->db->rows('SELECT * FROM {orders} WHERE id = ? OR email LIKE ? OR customer_name LIKE ? OR company LIKE ? ORDER BY created_at DESC LIMIT ' . max(1, min($limit, 1000)), [trim($search), $like, $like, $like]);
        }
        return $this->db->rows('SELECT * FROM {orders} ORDER BY created_at DESC LIMIT ' . max(1, min($limit, 1000)));
    }

    /**
     * Paid/refunded orders as CSV for the accountant (invoices are issued outside this plugin). Dates are in the
     * site's time zone ($zone): a sale at 01:30 on the 1st (Istanbul) belongs to that month, not the previous one.
     */
    public function csv(int $fromUnix, int $toUnix, ?\DateTimeZone $zone = null): string
    {
        $zone ??= new \DateTimeZone('UTC');
        $rows = $this->db->rows("SELECT * FROM {orders} WHERE status IN ('paid','refunded') AND paid_at >= ? AND paid_at < ? ORDER BY paid_at", [$fromUnix, $toUnix]);
        $out = "\u{FEFF}Sipariş;Tarih;Durum;Paket;Tutar (TL);Ödeme;Ödeme no;Ad soyad;Firma;Vergi dairesi;Vergi no;E-posta;Telefon;Adres;Şehir\n";
        foreach ($rows as $r) {
            $date = (new \DateTimeImmutable('@' . (int) $r['paid_at']))->setTimezone($zone)->format('d.m.Y H:i');
            $cells = [$r['id'], $date, $r['status'] === 'paid' ? 'Ödendi' : 'İade', $r['plan_id'], number_format($r['amount'] / 100, 2, ',', ''), $r['provider'],
                $r['provider_ref'], $r['customer_name'], $r['company'], $r['tax_office'], $r['tax_number'], $r['email'], self::nationalPhone((string) $r['phone']), $r['address'], $r['city']];
            $out .= implode(';', array_map(static fn ($c) => '"' . str_replace('"', '""', self::spreadsheetSafe((string) $c)) . '"', $cells)) . "\n";
        }
        return $out;
    }

    /** "+905321234567" → "05321234567": what the accountant expects, and no leading "+" for Excel to read as a formula. */
    private static function nationalPhone(string $e164): string
    {
        return str_starts_with($e164, '+90') ? '0' . substr($e164, 3) : $e164;
    }

    /** Customer text starting with = + - @ (or a tab/CR) would run as a formula in Excel; a leading ' keeps it text. */
    public static function spreadsheetSafe(string $value): string
    {
        return $value !== '' && str_contains("=+-@\t\r", $value[0]) ? "'" . $value : $value;
    }

    private static function opt(string $v, int $max): ?string
    {
        $v = trim($v);
        return $v === '' ? null : mb_substr($v, 0, $max);
    }
}

/**
 * Another sales system (your own site/app) tells the license server about sales:
 *   POST …/v1/sales          {"saleId","kind":"new"|"renewal","customerName","email","edition","devices","days","licenseKey"?,"product"?}
 *     product: "vernuko-desktop" (Randevu, varsayılan), "vernuko-stok", "vernuko-teknik-servis"
 *   POST …/v1/sales/revoke   {"saleId"}
 * Header X-Vernuko-Signature: t=<unix seconds>,v1=<hex HMAC-SHA256(secret, t + "." + raw body)>; ±5 minutes.
 * The same saleId is processed once (retries are safe). The secret never leaves the two servers.
 */
final class ExternalSales
{
    public const TOLERANCE = 300;

    public function __construct(private readonly Issuer $issuer, private readonly string $secret)
    {
    }

    public static function sign(string $secret, string $body, int $timestamp): string
    {
        return "t=$timestamp,v1=" . hash_hmac('sha256', $timestamp . '.' . $body, $secret);
    }

    public function verify(?string $header, string $body): bool
    {
        if ($header === null || strlen($this->secret) < 32 || preg_match('/^t=(\d{9,11}),v1=([0-9a-f]{64})$/', trim($header), $m) !== 1) {
            return false;
        }
        if (abs($this->issuer->now() - (int) $m[1]) > self::TOLERANCE) {
            return false;
        }
        return hash_equals(hash_hmac('sha256', $m[1] . '.' . $body, $this->secret), $m[2]);
    }

    /** @return array{0:int,1:array} */
    public function handle(string $route, ?string $signature, string $rawBody): array
    {
        if (!$this->verify($signature, $rawBody)) {
            return [401, ['code' => 'sales.signature', 'message' => 'İmza geçersiz veya süresi geçmiş.']];
        }
        $body = json_decode($rawBody, true);
        $saleId = is_array($body) && is_string($body['saleId'] ?? null) ? $body['saleId'] : '';
        if (preg_match('/^[A-Za-z0-9._:-]{1,60}$/', $saleId) !== 1) {
            return [400, ['code' => 'sales.sale_id', 'message' => 'saleId gerekli (harf, rakam, . _ : -; en fazla 60).']];
        }
        try {
            if ($route === 'v1/sales/revoke') {
                return [200, ['saleId' => $saleId, 'revoked' => $this->issuer->revokeOrder("ext:$saleId", "Dış satış $saleId iade")]];
            }
            if ($route !== 'v1/sales') {
                return [404, ['code' => 'request.unknown', 'message' => 'Bilinmeyen işlem.']];
            }
            $kind = ($body['kind'] ?? 'new') === 'renewal' ? 'renewal' : 'new';
            $product = Products::requested(is_string($body['product'] ?? null) ? $body['product'] : null);
            $renewId = null;
            if ($kind === 'renewal') {
                $normalized = Keys::normalize(is_string($body['licenseKey'] ?? null) ? $body['licenseKey'] : null);
                $renewId = $normalized === null ? null : ($this->issuer->licenseByKeyHash(Keys::hash($normalized))['id'] ?? null);
                if ($renewId === null) {
                    return [404, ['code' => 'license.not_found', 'message' => 'Yenilenecek lisans anahtarı bulunamadı.']];
                }
            }
            $email = is_string($body['email'] ?? null) && Validate::email($body['email']) ? strtolower($body['email']) : null;
            $this->issuer->grant("ext:$saleId", "ext:$saleId", null, $kind, (string) ($body['edition'] ?? 'Standart') ?: 'Standart', (int) ($body['devices'] ?? 1),
                (int) ($body['days'] ?? 365), 1, $renewId, (string) ($body['customerName'] ?? ''), $email, null, 'external', $product);
            $licenses = $kind === 'renewal' ? $this->issuer->orderRenewals("ext:$saleId") : $this->issuer->orderLicenses("ext:$saleId");
            if (!$licenses) {
                return [409, ['code' => 'sales.revoked', 'message' => 'Bu satış daha önce iade edilmiş.']];
            }
            $l = $licenses[0];
            return [200, ['saleId' => $saleId, 'licenseId' => $l['id'], 'licenseKey' => $this->issuer->keyFor($l['id']), 'paidUntilUtc' => Issuer::iso((int) $l['paid_until']), 'devices' => (int) $l['max_devices'], 'product' => (string) ($l['product'] ?? Products::RANDEVU)]];
        } catch (Error $e) {
            return [$e->status, ['code' => $e->errorCode, 'message' => $e->getMessage()]];
        } catch (\Throwable $e) {
            return Api::serverError($e, $route);
        }
    }
}

/** "Lisanslarım" without accounts: a sign-in link sent to the e-mail address (30 minutes). */
final class MagicLink
{
    public static function create(string $secret, string $email, int $now, int $ttl = 1800): string
    {
        $email = strtolower(trim($email));
        $exp = $now + $ttl;
        return Signer::b64url($email) . '.' . $exp . '.' . hash_hmac('sha256', "magic|$email|$exp", $secret);
    }

    /** The e-mail address, or null when the link is wrong or expired. */
    public static function verify(string $secret, string $token, int $now): ?string
    {
        $parts = explode('.', $token);
        if (count($parts) !== 3 || !ctype_digit($parts[1]) || (int) $parts[1] < $now) {
            return null;
        }
        $email = base64_decode(strtr($parts[0], '-_', '+/'), true);
        if ($email === false || !Validate::email($email)) {
            return null;
        }
        return hash_equals(hash_hmac('sha256', "magic|$email|{$parts[1]}", $secret), $parts[2]) ? $email : null;
    }
}
