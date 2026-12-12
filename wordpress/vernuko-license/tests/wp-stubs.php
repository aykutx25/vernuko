<?php
/**
 * Test helpers for the WordPress layer (src/Plugin.php, src/Checkout.php; used by sales-test.php and
 * appstore-test.php; not shipped): the few WordPress functions those files call on the tested paths, with $wpdb on an
 * SQLite database. They stand in for WordPress — they do not prove anything about WordPress itself.
 */

use Vernuko\License\{PdoDb, Signer};

final class WpStubs
{
    /** @var array<string,mixed> */
    public static array $options = ['admin_email' => 'yonetici@site.test'];
    /** @var array<string,mixed> */
    public static array $transients = [];
    /** @var array<int,array{to:string,subject:string,body:string}> */
    public static array $mails = [];
    /** @var (callable(string $method, string $url, array $args): ?array{0:int,1:string})|null answers wp_remote_post/get; null result: unreachable */
    public static $http = null;
    /** @var array<int,string> every address asked through wp_remote_post/get */
    public static array $requests = [];
    /** @var array<string,callable> "vernuko/v1/activate" → callback */
    public static array $routes = [];
    /** @var array<string,array<int,callable>> */
    public static array $actions = [];
    /** @var array<string,string> hook → recurrence */
    public static array $scheduled = [];
    public static bool $admin = false;

    /**
     * Defines WordPress's and the plugin's constants ($constants: name → value; the license keys are generated when
     * not given), opens the database with the plugin's tables and loads the plugin's files. Once per process.
     */
    public static function boot(array $constants = []): PDO
    {
        require_once __DIR__ . '/../src/Core.php';
        require_once __DIR__ . '/../src/AppStore.php';
        require_once __DIR__ . '/../src/WpDb.php';
        require_once __DIR__ . '/../src/Sales.php';
        require_once __DIR__ . '/../src/Payments.php';
        require_once __DIR__ . '/../src/Plugin.php';
        require_once __DIR__ . '/../src/Checkout.php';
        [$pem] = Signer::generate();
        $constants += ['VERNUKO_LICENSE_SIGNING_KEY' => $pem, 'VERNUKO_LICENSE_KEY_ID' => 'k1', 'VERNUKO_LICENSE_KEY_SECRET' => base64_encode(random_bytes(32)),
            'ABSPATH' => __DIR__ . '/', 'HOUR_IN_SECONDS' => 3600, 'DAY_IN_SECONDS' => 86400, 'COOKIEPATH' => '/', 'ARRAY_A' => 'ARRAY_A'];
        foreach ($constants as $name => $value) {
            define($name, $value);
        }
        $pdo = new PDO('sqlite::memory:');
        (new PdoDb($pdo, 'wp_'))->createSchema();
        $GLOBALS['wpdb'] = new wpdb($pdo);
        $_SERVER['REMOTE_ADDR'] = '203.0.113.7';
        $_SERVER['REQUEST_URI'] = '/satin-al/';
        return $pdo;
    }

    public static function remote(string $method, string $url, array $args): array|WP_Error
    {
        self::$requests[] = $url;
        $answer = self::$http === null ? null : (self::$http)($method, $url, $args);
        return $answer === null ? new WP_Error() : ['response' => ['code' => $answer[0]], 'body' => $answer[1]];
    }

    /** Calls a REST route the plugin registered (after Plugin::registerRoutes() / Checkout::routes()). */
    public static function rest(string $route, WP_REST_Request $request): mixed
    {
        return (self::$routes[$route])($request);
    }
}

/** $wpdb as src/WpDb.php uses it. $down: every query fails, as when the database server has gone away. */
class wpdb
{
    public string $prefix = 'wp_';
    public string $last_error = '';
    public bool $down = false;

    public function __construct(private readonly PDO $pdo)
    {
        $pdo->setAttribute(PDO::ATTR_ERRMODE, PDO::ERRMODE_EXCEPTION);
    }

    public function prepare(string $query, mixed ...$args): string
    {
        return str_replace('%s', $this->pdo->quote((string) ($args[0] ?? '')), $query);
    }

    public function get_results(string $sql, $output = null): array
    {
        $statement = $this->run($sql);
        return $statement === null ? [] : $statement->fetchAll(PDO::FETCH_ASSOC);
    }

    public function query(string $sql): int|false
    {
        $statement = $this->run($sql === 'START TRANSACTION' ? 'BEGIN' : $sql);
        return $statement === null ? false : $statement->rowCount();
    }

    private function run(string $sql): ?PDOStatement
    {
        $this->last_error = '';
        try {
            if ($this->down) {
                throw new PDOException('MySQL server has gone away');
            }
            return $this->pdo->query($sql);
        } catch (PDOException $e) {
            $this->last_error = $e->getMessage() . ' [' . $sql . ']';
            return null;
        }
    }
}

class WP_Error
{
}

class WP_REST_Request
{
    /** @param array<string,string> $headers lower case, "_" for "-" (as get_header() is asked: x_vernuko_signature) */
    public function __construct(private readonly array $params = [], private readonly ?array $json = null, private readonly array $headers = [], private readonly string $body = '')
    {
    }

    public function get_param(string $name): mixed
    {
        return $this->params[$name] ?? null;
    }

    public function get_body_params(): array
    {
        return $this->params;
    }

    public function get_json_params(): ?array
    {
        return $this->json;
    }

    public function get_header(string $name): ?string
    {
        return $this->headers[$name] ?? null;
    }

    public function get_body(): string
    {
        return $this->body;
    }
}

class WP_REST_Response
{
    /** @var array<string,string> */
    public array $headers = [];

    public function __construct(public mixed $data = null, public int $status = 200)
    {
    }

    public function header(string $name, string $value): void
    {
        $this->headers[$name] = $value;
    }
}

function add_action(string $hook, callable $callback, int $priority = 10, int $args = 1): void
{
    WpStubs::$actions[$hook][] = $callback;
}

function add_filter(string $hook, callable $callback, int $priority = 10, int $args = 1): void
{
    WpStubs::$actions[$hook][] = $callback;
}

function do_action(string $hook, mixed ...$args): void
{
    foreach (WpStubs::$actions[$hook] ?? [] as $callback) {
        $callback(...$args);
    }
}

function add_shortcode(string $tag, callable $callback): void
{
}

function register_rest_route(string $namespace, string $route, array $args): void
{
    WpStubs::$routes[$namespace . $route] = $args['callback'];
}

function rest_url(string $path = ''): string
{
    return 'https://site.test/wp-json/' . ltrim($path, '/');
}

function home_url(string $path = ''): string
{
    return 'https://site.test' . ($path === '' ? '' : '/' . ltrim($path, '/'));
}

function admin_url(string $path = ''): string
{
    return 'https://site.test/wp-admin/' . ltrim($path, '/');
}

/** add_query_arg('key', 'value', $url) or add_query_arg(['key' => 'value'], $url); like WordPress, values are not encoded. */
function add_query_arg(mixed ...$args): string
{
    [$add, $url] = is_array($args[0]) ? [$args[0], $args[1] ?? ''] : [[$args[0] => $args[1]], $args[2] ?? ''];
    $url = $url === '' ? (string) ($_SERVER['REQUEST_URI'] ?? '/') : (string) $url;
    [$base, $query] = array_pad(explode('?', $url, 2), 2, '');
    parse_str($query, $current);
    $pairs = [];
    foreach ($add + $current as $key => $value) {
        $pairs[] = $key . '=' . $value;
    }
    return $base . ($pairs ? '?' . implode('&', $pairs) : '');
}

function remove_query_arg(string|array $keys, string $url = ''): string
{
    [$base, $query] = array_pad(explode('?', $url, 2), 2, '');
    parse_str($query, $current);
    $pairs = [];
    foreach (array_diff_key($current, array_flip((array) $keys)) as $key => $value) {
        $pairs[] = $key . '=' . $value;
    }
    return $base . ($pairs ? '?' . implode('&', $pairs) : '');
}

function wp_parse_url(string $url, int $component = -1): mixed
{
    return parse_url($url, $component);
}

function esc_html(mixed $text): string
{
    return htmlspecialchars((string) $text, ENT_QUOTES, 'UTF-8');
}

function esc_attr(mixed $text): string
{
    return htmlspecialchars((string) $text, ENT_QUOTES, 'UTF-8');
}

function esc_url(mixed $url): string
{
    return htmlspecialchars((string) $url, ENT_QUOTES, 'UTF-8');
}

function esc_js(mixed $text): string
{
    return addslashes((string) $text);
}

function sanitize_text_field(mixed $text): string
{
    return trim((string) preg_replace('/\s+/', ' ', strip_tags((string) $text)));
}

function sanitize_key(mixed $key): string
{
    return (string) preg_replace('/[^a-z0-9_\-]/', '', strtolower((string) $key));
}

function sanitize_html_class(mixed $class): string
{
    return (string) preg_replace('/[^A-Za-z0-9_-]/', '', (string) $class);
}

function sanitize_email(mixed $email): string
{
    return trim((string) $email);
}

function wp_unslash(mixed $value): mixed
{
    return is_string($value) ? stripslashes($value) : $value;
}

function absint(mixed $value): int
{
    return abs((int) $value);
}

function wp_parse_args(array $args, array $defaults = []): array
{
    return array_merge($defaults, $args);
}

function shortcode_atts(array $pairs, array $atts, string $shortcode = ''): array
{
    return array_intersect_key($atts, $pairs) + $pairs;
}

function get_option(string $name, mixed $default = false): mixed
{
    return WpStubs::$options[$name] ?? $default;
}

function update_option(string $name, mixed $value, mixed $autoload = null): bool
{
    WpStubs::$options[$name] = $value;
    return true;
}

function get_transient(string $name): mixed
{
    [$value, $until] = WpStubs::$transients[$name] ?? [false, 0];
    return $until === 0 || $until > time() ? $value : false;
}

function set_transient(string $name, mixed $value, int $seconds = 0): bool
{
    WpStubs::$transients[$name] = [$value, $seconds > 0 ? time() + $seconds : 0];
    return true;
}

function delete_transient(string $name): bool
{
    unset(WpStubs::$transients[$name]);
    return true;
}

function wp_using_ext_object_cache(): bool
{
    return false;
}

function wp_mail(string $to, string $subject, string $message): bool
{
    WpStubs::$mails[] = ['to' => $to, 'subject' => $subject, 'body' => $message];
    return true;
}

function wp_date(string $format, ?int $timestamp = null): string
{
    return gmdate($format, $timestamp ?? time());
}

function wp_create_nonce(string $action): string
{
    return substr(md5('nonce|' . $action), 0, 10);
}

function wp_verify_nonce(string $nonce, string $action): int|false
{
    return hash_equals(wp_create_nonce($action), $nonce) ? 1 : false;
}

function wp_nonce_field(string $action, string $name = '_wpnonce', bool $referer = true, bool $display = true): string
{
    return '<input type="hidden" name="' . $name . '" value="' . wp_create_nonce($action) . '">';
}

function wp_kses_post(string $html): string
{
    return $html;
}

function wp_register_style(string $handle, mixed $src, array $deps = [], mixed $version = false): void
{
}

function wp_enqueue_style(string $handle): void
{
}

function wp_add_inline_style(string $handle, string $css): void
{
}

function wp_json_encode(mixed $value, int $flags = 0): string|false
{
    return json_encode($value, $flags);
}

function wp_remote_post(string $url, array $args = []): array|WP_Error
{
    return WpStubs::remote('POST', $url, $args);
}

function wp_remote_get(string $url, array $args = []): array|WP_Error
{
    return WpStubs::remote('GET', $url, $args);
}

function is_wp_error(mixed $thing): bool
{
    return $thing instanceof WP_Error;
}

function wp_remote_retrieve_response_code(array $response): int
{
    return $response['response']['code'];
}

function wp_remote_retrieve_body(array $response): string
{
    return $response['body'];
}

function wp_next_scheduled(string $hook): int|false
{
    return isset(WpStubs::$scheduled[$hook]) ? 1 : false;
}

function wp_schedule_event(int $timestamp, string $recurrence, string $hook): bool
{
    WpStubs::$scheduled[$hook] = $recurrence;
    return true;
}

function wp_clear_scheduled_hook(string $hook): int
{
    unset(WpStubs::$scheduled[$hook]);
    return 1;
}

function current_user_can(string $capability): bool
{
    return WpStubs::$admin;
}

function get_current_user_id(): int
{
    return 1;
}

function is_ssl(): bool
{
    return true;
}

function wp_salt(string $scheme = 'auth'): string
{
    return 'salt-' . $scheme;
}
