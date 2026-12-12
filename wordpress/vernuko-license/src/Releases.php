<?php
/**
 * Sürümler: the Windows installer and its update files, published from the admin panel.
 *
 * ReleaseStore is plain PHP (tests/releases-test.php runs it without WordPress). Releases is the WordPress side: where
 * the folder is, the "Sürümler" admin page, the upload endpoint and the publish button.
 *
 * One installer serves all three programs (the program is chosen in the setup wizard), so everything is published to
 * one folder. A sub-folder named after a program still wins for that program when it holds its own files.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

namespace Vernuko\License;

/** The release folder: what is published in it, what is waiting to be published, and the move between the two. */
final class ReleaseStore
{
    /** The Velopack list of update packages (channel "win"). */
    public const FEED = 'releases.win.json';
    /** Uploads wait here until "Yayınla"; nothing in it is ever served. */
    public const STAGE = '_yukleme';
    /** An installer is about 80 MB; this only stops a runaway upload. */
    public const MAX_BYTES = 1073741824;
    /** The list carries the release notes of every package it names, so it can reach a few megabytes. */
    public const MAX_FEED_BYTES = 16777216;

    public readonly string $root;

    /**
     * @param (\Closure(string, callable(): string): string)|null $remember keeps a list's version between requests (key,
     *        how to work it out), so a page with a download button does not parse the whole list on every view
     */
    public function __construct(string $root, private readonly ?\Closure $remember = null)
    {
        $this->root = rtrim($root, '/\\');
    }

    /** 'setup', 'package' or 'feed'; null for a file this site has no use for. */
    public static function kind(string $name): ?string
    {
        if ($name === '' || strlen($name) > 150 || preg_match('/^[A-Za-z0-9][A-Za-z0-9._-]*$/', $name) !== 1) {
            return null;
        }
        // No script extension anywhere in the name: some servers run "x.php.anything" as PHP.
        if (preg_match('/\.(php\d?|phtml|phar|pht|phps|cgi|pl|py|asp|aspx|jsp|sh)([.-]|$)/i', $name) === 1) {
            return null;
        }
        if ($name === self::FEED) {
            return 'feed';
        }
        if (str_ends_with($name, '-Setup.exe')) {
            return 'setup';
        }
        return preg_match('/-(full|delta)\.nupkg$/', $name) === 1 ? 'package' : null;
    }

    // ---------------------------------------------------------------- What is published

    /**
     * The newest installer for a program: its own sub-folder when that has one, otherwise the shared folder.
     * @return array{path:string,name:string,size:int,version:?string,shared:bool,time:int}|null
     */
    public function installer(string $product = Products::RANDEVU): ?array
    {
        if ($this->root === '' || !Products::valid($product)) {
            return null;
        }
        $dir = $this->dirFor($product, 'setup');
        $best = null;
        foreach (self::files($dir) as $name) {
            if (self::kind($name) === 'setup') {
                $time = (int) filemtime($dir . DIRECTORY_SEPARATOR . $name);
                if ($best === null || $time > $best[1]) {
                    $best = [$name, $time];
                }
            }
        }
        if ($best === null) {
            return null;
        }
        $path = $dir . DIRECTORY_SEPARATOR . $best[0];
        return ['path' => $path, 'name' => $best[0], 'size' => (int) filesize($path), 'version' => $this->versionIn($dir), 'shared' => $dir === $this->root, 'time' => $best[1]];
    }

    /**
     * A file of the update feed for an installation of $product: a plain name of a kind Velopack publishes, inside
     * the folder; anything else in the folder (the plugin's own index.php, notes someone left) is not served.
     */
    public function updateFile(string $product, string $file): ?string
    {
        if ($this->root === '' || preg_match('/\.(nupkg|json|exe|zip)$|^RELEASES(-[A-Za-z0-9._]+)?$/', $file) !== 1) {
            return null;
        }
        return Api::safeReleaseFile($this->dirFor($product, 'feed'), $file);
    }

    /**
     * The shared folder as it is served now.
     * @return array{version:?string,installer:?array,packages:list<array{name:string,size:int,present:bool}>,problems:list<string>}
     */
    public function published(): array
    {
        $installer = $this->installer();
        $assets = self::feedAssets($this->root . DIRECTORY_SEPARATOR . self::FEED);
        $packages = [];
        $problems = [];
        foreach ($assets ?? [] as $a) {
            $path = $this->root . DIRECTORY_SEPARATOR . $a['file'];
            $present = self::kind($a['file']) === 'package' && is_file($path) && filesize($path) === $a['size'];
            $packages[] = ['name' => $a['file'], 'size' => $a['size'], 'present' => $present];
            if (!$present) {
                $problems[] = 'Güncelleme paketi eksik ya da yarım: ' . $a['file'] . '. Sürümü yeniden yayınlayın.';
            }
        }
        if ($installer !== null && $assets === null) {
            $problems[] = 'Güncelleme listesi (' . self::FEED . ') yok: kurulu programlar yeni sürümü göremez.';
        }
        if ($installer === null && $assets !== null) {
            $problems[] = 'Kurulum dosyası yok: sitedeki indirme düğmesi çalışmaz.';
        }
        return ['version' => self::newest($assets ?? []), 'installer' => $installer, 'packages' => $packages, 'problems' => $problems];
    }

    // ---------------------------------------------------------------- Uploading

    public function stageDir(): string
    {
        return $this->root . DIRECTORY_SEPARATOR . self::STAGE;
    }

    /** How much of an unfinished upload has arrived (so the browser can carry on from there). */
    public function partSize(string $name): int
    {
        $part = $this->stageDir() . DIRECTORY_SEPARATOR . $name . '.part';
        clearstatcache(true, $part);
        return self::kind($name) !== null && is_file($part) ? (int) filesize($part) : 0;
    }

    /**
     * Adds one piece of an upload. A piece is accepted only where the last one ended ($offset 0 starts the file
     * anew), so a repeated or lost piece cannot damage the file.
     * @return array{size:int,done:bool}
     */
    public function append(string $name, int $offset, int $total, string $bytes): array
    {
        $kind = self::kind($name);
        if ($kind === null) {
            throw new Error(400, 'release.name', 'Bu dosya sitede kullanılmaz. Gerekenler: …-Setup.exe, …-full.nupkg ve ' . self::FEED . '.');
        }
        if ($total < 1 || $total > ($kind === 'feed' ? self::MAX_FEED_BYTES : self::MAX_BYTES)) {
            throw new Error(400, 'release.size', $name . ' beklenen boyutta değil.');
        }
        if ($bytes === '' || $offset < 0 || $offset + strlen($bytes) > $total) {
            throw new Error(400, 'release.piece', $name . ' için gelen parça geçersiz.');
        }
        if ($offset === 0 && !self::looksRight($kind, $bytes)) {
            throw new Error(400, 'release.content', $name . ($kind === 'setup' ? ' bir Windows kurulum dosyası değil.' : ($kind === 'package' ? ' bir güncelleme paketi değil.' : ' bir güncelleme listesi değil.')));
        }
        $dir = $this->stageDir();
        if (!is_dir($dir) && !@mkdir($dir, 0755, true) && !is_dir($dir)) {
            throw new Error(500, 'release.folder', 'Sürüm klasörü oluşturulamadı; sunucudaki klasör yazılabilir değil.');
        }
        if ($offset === 0) {
            $free = @disk_free_space($dir);
            if ($free !== false && $free < $total + 16777216) {
                throw new Error(507, 'release.space', 'Sunucuda yeterli boş yer yok.');
            }
            @unlink($dir . DIRECTORY_SEPARATOR . $name);
        }
        $part = $dir . DIRECTORY_SEPARATOR . $name . '.part';
        $final = $dir . DIRECTORY_SEPARATOR . $name;
        clearstatcache();
        if ($offset > 0 && !is_file($part)) {
            // The last piece arrived but its answer was lost, and the browser sends it again: the file is already whole.
            if (is_file($final) && filesize($final) === $total && $offset + strlen($bytes) === $total && file_get_contents($final, false, null, $offset) === $bytes) {
                return ['size' => $total, 'done' => true];
            }
            throw new Error(409, 'release.offset', $name . ' yüklemesinin sırası bozuldu.');
        }
        $handle = @fopen($part, $offset === 0 ? 'c+b' : 'r+b');
        if ($handle === false || !flock($handle, LOCK_EX)) {
            throw new Error(500, 'release.folder', 'Sürüm klasörüne yazılamıyor.');
        }
        try {
            if ($offset === 0) {
                ftruncate($handle, 0);
            }
            $size = (int) (fstat($handle)['size'] ?? 0);
            if ($offset !== $size) {
                throw new Error(409, 'release.offset', $name . ' yüklemesinin sırası bozuldu.');
            }
            fseek($handle, 0, SEEK_END);
            if (fwrite($handle, $bytes) !== strlen($bytes) || !fflush($handle)) {
                throw new Error(507, 'release.space', 'Dosya yazılamadı; sunucuda boş yer kalmamış olabilir.');
            }
            $size += strlen($bytes);
        } finally {
            flock($handle, LOCK_UN);
            fclose($handle);
        }
        $done = $size === $total;
        if ($done && !@rename($part, $final)) {
            throw new Error(500, 'release.folder', 'Sürüm klasörüne yazılamıyor.');
        }
        return ['size' => $size, 'done' => $done];
    }

    /**
     * What is waiting and whether it is a complete, undamaged version.
     * @return array{files:list<array{name:string,size:int,ok:bool,note:string}>,uploading:list<array{name:string,size:int}>,version:?string,ready:bool,problems:list<string>,warnings:list<string>}
     */
    public function review(): array
    {
        $dir = $this->stageDir();
        $staged = [];
        $uploading = [];
        foreach (self::files($dir) as $name) {
            $size = (int) filesize($dir . DIRECTORY_SEPARATOR . $name);
            if (str_ends_with($name, '.part')) {
                $uploading[] = ['name' => substr($name, 0, -5), 'size' => $size];
            } elseif (self::kind($name) !== null) {
                $staged[$name] = $size;
            }
        }
        $result = ['files' => [], 'uploading' => $uploading, 'version' => null, 'ready' => false, 'problems' => [], 'warnings' => []];
        if (!$staged && !$uploading) {
            return $result;
        }
        $files = [];
        foreach ($staged as $name => $size) {
            $files[$name] = ['name' => $name, 'size' => $size, 'ok' => true, 'note' => ''];
        }
        foreach ($uploading as $u) {
            $result['problems'][] = $u['name'] . ' yarım kaldı; yeniden yükleyin.';
        }

        $setups = array_values(array_filter(array_keys($staged), static fn (string $n): bool => self::kind($n) === 'setup'));
        if (count($setups) === 0) {
            $result['problems'][] = 'Kurulum dosyası (…-Setup.exe) yüklenmedi.';
        } elseif (count($setups) > 1) {
            $result['problems'][] = 'Birden çok kurulum dosyası yüklendi; yalnızca biri olmalı.';
        } else {
            $files[$setups[0]]['note'] = 'Kurulum dosyası';
        }

        $assets = isset($staged[self::FEED]) ? self::feedAssets($dir . DIRECTORY_SEPARATOR . self::FEED) : null;
        if (!isset($staged[self::FEED])) {
            $result['problems'][] = 'Güncelleme listesi (' . self::FEED . ') yüklenmedi.';
        } elseif ($assets === null || !$assets) {
            $files[self::FEED]['ok'] = false;
            $files[self::FEED]['note'] = 'Okunamadı';
            $result['problems'][] = self::FEED . ' okunamadı ya da boş; derlemenin ürettiği dosyayı yükleyin.';
            $assets = null;
        } else {
            $files[self::FEED]['note'] = 'Güncelleme listesi';
        }

        $listed = [];
        $hasFull = false;
        foreach ($assets ?? [] as $a) {
            $name = $a['file'];
            $listed[$name] = true;
            $hasFull = $hasFull || $a['type'] === 'full';
            if (self::kind($name) !== 'package') {
                $result['problems'][] = 'Güncelleme listesinde geçersiz bir dosya adı var.';
                continue;
            }
            if (isset($staged[$name])) {
                $check = self::matches($dir . DIRECTORY_SEPARATOR . $name, $a);
                $files[$name]['ok'] = $check === null;
                $files[$name]['note'] = $check === null ? 'Güncelleme paketi, sürüm ' . $a['version'] . ', listeyle uyuşuyor' : $check;
                if ($check !== null) {
                    $result['problems'][] = $name . ' bozuk ya da yanlış dosya (' . $check . '); yeniden yükleyin.';
                }
            } elseif (is_file($this->root . DIRECTORY_SEPARATOR . $name)) {
                if (self::matches($this->root . DIRECTORY_SEPARATOR . $name, $a) !== null) {
                    $result['problems'][] = $name . ' yayında ama listeyle uyuşmuyor; bu dosyayı da yükleyin.';
                }
            } else {
                $result['problems'][] = $name . ' yüklenmedi (güncelleme listesinde adı geçiyor).';
            }
        }
        if ($assets !== null && !$hasFull) {
            $result['problems'][] = 'Güncelleme listesinde tam paket (…-full.nupkg) yok.';
        }
        foreach ($staged as $name => $size) {
            if (self::kind($name) === 'package' && $assets !== null && !isset($listed[$name])) {
                $files[$name]['ok'] = false;
                $files[$name]['note'] = 'Güncelleme listesinde yok; yayınlanmaz';
                $result['warnings'][] = $name . ' güncelleme listesinde geçmiyor; yayınlanmayacak.';
            }
        }

        $result['version'] = self::newest($assets ?? []);
        $current = self::newest(self::feedAssets($this->root . DIRECTORY_SEPARATOR . self::FEED) ?? []);
        if ($result['version'] !== null && $current !== null && version_compare($result['version'], $current, '<')) {
            $result['warnings'][] = 'Yüklenen sürüm (' . $result['version'] . ') yayındakinden (' . $current . ') eski. Kurulu programlar eski sürüme dönmez; yalnızca yeni indirenler bu sürümü kurar.';
        }
        $result['files'] = array_values($files);
        $result['ready'] = !$result['problems'] && $assets !== null && count($setups) === 1;
        return $result;
    }

    /**
     * Puts the reviewed version into place: packages first, then the installer, the list last (so a program that asks
     * in between never sees a list naming a missing file), then removes what the new list no longer names.
     * @return array{version:?string,removed:list<string>}
     */
    public function publish(): array
    {
        $review = $this->review();
        if (!$review['ready']) {
            throw new Error(409, 'release.not_ready', 'Yüklenen dosyalar eksik ya da hatalı; yayınlanmadı.');
        }
        if (!is_writable($this->root)) {
            throw new Error(500, 'release.folder', 'Sürüm klasörü yazılabilir değil; yayınlanmadı.');
        }
        $dir = $this->stageDir();
        $keep = [self::FEED => true];
        $setup = '';
        foreach (self::files($dir) as $name) {
            if (self::kind($name) === 'setup') {
                $setup = $name;
            }
        }
        foreach (self::feedAssets($dir . DIRECTORY_SEPARATOR . self::FEED) ?? [] as $a) {
            $keep[$a['file']] = true;
            if (is_file($dir . DIRECTORY_SEPARATOR . $a['file'])) {
                $this->move($a['file']);
            }
        }
        $keep[$setup] = true;
        $this->move($setup);
        $this->move(self::FEED);

        $removed = [];
        foreach (self::files($this->root) as $name) {
            if (!isset($keep[$name]) && in_array(self::kind($name), ['setup', 'package'], true) && @unlink($this->root . DIRECTORY_SEPARATOR . $name)) {
                $removed[] = $name;
            }
        }
        $this->discard();
        return ['version' => $review['version'], 'removed' => $removed];
    }

    /** Throws away everything that is waiting. */
    public function discard(): void
    {
        $dir = $this->stageDir();
        foreach (self::files($dir) as $name) {
            @unlink($dir . DIRECTORY_SEPARATOR . $name);
        }
        @rmdir($dir);
    }

    // ---------------------------------------------------------------- Helpers

    /**
     * The packages a Velopack list names; null when the file is missing or is not such a list.
     * @return list<array{file:string,version:string,type:string,size:int,sha256:string,sha1:string}>|null
     */
    public static function feedAssets(string $path): ?array
    {
        if (!is_file($path) || filesize($path) > self::MAX_FEED_BYTES) {
            return null;
        }
        $raw = (string) file_get_contents($path);
        $feed = json_decode(str_starts_with($raw, "\xEF\xBB\xBF") ? substr($raw, 3) : $raw, true);
        if (!is_array($feed) || !isset($feed['Assets']) || !is_array($feed['Assets'])) {
            return null;
        }
        $assets = [];
        foreach ($feed['Assets'] as $a) {
            if (!is_array($a) || !is_string($a['FileName'] ?? null) || !is_string($a['Version'] ?? null)) {
                return null;
            }
            $assets[] = ['file' => $a['FileName'], 'version' => $a['Version'], 'type' => strtolower((string) ($a['Type'] ?? '')), 'size' => (int) ($a['Size'] ?? 0),
                'sha256' => strtolower((string) ($a['SHA256'] ?? '')), 'sha1' => strtolower((string) ($a['SHA1'] ?? ''))];
        }
        return $assets;
    }

    /** The version a folder's list announces, remembered for as long as the file stays the same. */
    private function versionIn(string $dir): ?string
    {
        $path = $dir . DIRECTORY_SEPARATOR . self::FEED;
        if (!is_file($path)) {
            return null;
        }
        $work = static fn (): string => (string) self::newest(self::feedAssets($path) ?? []);
        $version = $this->remember === null ? $work() : ($this->remember)(md5($path . '|' . filemtime($path) . '|' . filesize($path)), $work);
        return $version === '' ? null : $version;
    }

    /** The highest version among the full packages (any package when there is no full one). */
    private static function newest(array $assets): ?string
    {
        $best = null;
        foreach ([true, false] as $fullOnly) {
            foreach ($assets as $a) {
                if ((!$fullOnly || $a['type'] === 'full') && $a['version'] !== '' && ($best === null || version_compare($a['version'], $best, '>'))) {
                    $best = $a['version'];
                }
            }
            if ($best !== null) {
                break;
            }
        }
        return $best;
    }

    /** Null when the file is what the list says it is; otherwise what differs. */
    private static function matches(string $path, array $asset): ?string
    {
        if ($asset['size'] > 0 && filesize($path) !== $asset['size']) {
            return 'boyutu listedekinden farklı';
        }
        if (preg_match('/^[0-9a-f]{64}$/', $asset['sha256']) === 1) {
            return hash_equals($asset['sha256'], (string) hash_file('sha256', $path)) ? null : 'içeriği listedekinden farklı';
        }
        if (preg_match('/^[0-9a-f]{40}$/', $asset['sha1']) === 1) {
            return hash_equals($asset['sha1'], (string) hash_file('sha1', $path)) ? null : 'içeriği listedekinden farklı';
        }
        return null;
    }

    private static function looksRight(string $kind, string $head): bool
    {
        if ($kind === 'setup') {
            return str_starts_with($head, 'MZ');
        }
        if ($kind === 'package') {
            return str_starts_with($head, "PK\x03\x04");
        }
        return str_starts_with(ltrim(str_starts_with($head, "\xEF\xBB\xBF") ? substr($head, 3) : $head), '{');
    }

    private function move(string $name): void
    {
        if (!@rename($this->stageDir() . DIRECTORY_SEPARATOR . $name, $this->root . DIRECTORY_SEPARATOR . $name)) {
            throw new Error(500, 'release.folder', $name . ' yerine taşınamadı; sürüm klasörü yazılabilir değil.');
        }
    }

    /** A program's own sub-folder when it holds an installer ('setup') or a list ('feed'); otherwise the shared folder. */
    private function dirFor(string $product, string $what): string
    {
        if ($product !== Products::RANDEVU && Products::valid($product)) {
            $own = Products::releaseDir($this->root, $product);
            foreach (self::files($own) as $name) {
                if (self::kind($name) === $what) {
                    return $own;
                }
            }
        }
        return $this->root;
    }

    /** @return list<string> plain file names in a folder (nothing when the folder is missing) */
    private static function files(string $dir): array
    {
        if ($dir === '' || !is_dir($dir)) {
            return [];
        }
        clearstatcache();
        $names = [];
        foreach (scandir($dir) ?: [] as $name) {
            if ($name[0] !== '.' && is_file($dir . DIRECTORY_SEPARATOR . $name)) {
                $names[] = $name;
            }
        }
        return $names;
    }
}

/** WordPress side: the folder, the "Sürümler" page under Vernuko Lisans, the upload endpoint and the publish button. */
final class Releases
{
    private const NONCE = 'vernuko_release';
    private const DIR_OPTION = 'vernuko_license_release_dir';
    private const LOG_OPTION = 'vernuko_license_release_log';
    public const PAGE = 'vernuko-releases';

    public static function boot(): void
    {
        add_action('admin_menu', [self::class, 'adminMenu'], 30);
        add_action('wp_ajax_vernuko_release_chunk', [self::class, 'chunk']);
        add_action('admin_post_vernuko_release', [self::class, 'adminAction']);
    }

    /** True when wp-config.php names the folder (VERNUKO_LICENSE_RELEASES_DIR); otherwise the plugin keeps its own. */
    public static function usesConstant(): bool
    {
        return defined('VERNUKO_LICENSE_RELEASES_DIR') && is_string(VERNUKO_LICENSE_RELEASES_DIR) && trim(VERNUKO_LICENSE_RELEASES_DIR) !== '';
    }

    /**
     * The release folder. Without the constant it is a folder under uploads whose name cannot be guessed and which
     * the web server is told not to serve; the files leave the site only through the plugin's download and update
     * addresses.
     */
    public static function root(): string
    {
        if (self::usesConstant()) {
            return rtrim(trim((string) VERNUKO_LICENSE_RELEASES_DIR), '/\\');
        }
        $name = get_option(self::DIR_OPTION);
        if (!is_string($name) || preg_match('/^[a-z0-9]{20}$/', $name) !== 1) {
            delete_option(self::DIR_OPTION);
            add_option(self::DIR_OPTION, strtolower(wp_generate_password(20, false)));
            $name = (string) get_option(self::DIR_OPTION);
        }
        $uploads = wp_upload_dir(null, false);
        return rtrim((string) $uploads['basedir'], '/\\') . DIRECTORY_SEPARATOR . 'vernuko-surumler-' . $name;
    }

    public static function store(): ReleaseStore
    {
        return new ReleaseStore(self::root(), static function (string $key, callable $work): string {
            $known = get_transient('vernuko_release_v_' . $key);
            if (is_string($known)) {
                return $known;
            }
            $version = (string) $work();
            set_transient('vernuko_release_v_' . $key, $version, DAY_IN_SECONDS);
            return $version;
        });
    }

    public static function pageUrl(): string
    {
        return admin_url('admin.php?page=' . self::PAGE);
    }

    /** Creates the plugin's own folder with the two files that keep a web server from listing or serving it. */
    private static function prepare(): void
    {
        $root = self::root();
        if (!is_dir($root)) {
            wp_mkdir_p($root);
        }
        if (self::usesConstant() || !is_dir($root)) {
            return;
        }
        if (!is_file($root . '/.htaccess')) {
            @file_put_contents($root . '/.htaccess', "# Vernuko: bu klasör doğrudan açılmaz; dosyaları eklenti verir.\n<IfModule mod_authz_core.c>\nRequire all denied\n</IfModule>\n<IfModule !mod_authz_core.c>\nOrder deny,allow\nDeny from all\n</IfModule>\n");
        }
        if (!is_file($root . '/index.php')) {
            @file_put_contents($root . '/index.php', "<?php\n// Silence is golden.\n");
        }
    }

    private static function can(): bool
    {
        return current_user_can('manage_woocommerce') || current_user_can('manage_options');
    }

    public static function adminMenu(): void
    {
        $cap = current_user_can('manage_woocommerce') ? 'manage_woocommerce' : 'manage_options';
        add_submenu_page('vernuko-license', 'Sürümler', 'Sürümler', $cap, self::PAGE, [self::class, 'page']);
    }

    /** One piece of a file, sent by the page's script (admin-ajax, signed-in managers only). */
    public static function chunk(): void
    {
        if (!self::can()) {
            wp_send_json_error(['message' => 'Yetkiniz yok.'], 403);
        }
        if (!check_ajax_referer(self::NONCE, '_vknonce', false)) {
            wp_send_json_error(['message' => 'Oturumun süresi doldu; sayfayı yenileyip yeniden deneyin.'], 403);
        }
        $name = isset($_POST['ad']) && is_string($_POST['ad']) ? wp_unslash($_POST['ad']) : '';
        $piece = $_FILES['parca'] ?? null;
        if (!is_array($piece) || (int) ($piece['error'] ?? UPLOAD_ERR_NO_FILE) !== UPLOAD_ERR_OK || !is_uploaded_file((string) $piece['tmp_name'])) {
            wp_send_json_error(['message' => 'Dosyanın bir parçası sunucuya ulaşmadı. Yeniden deneyin; sürerse barındırma firmasına yükleme sınırını sorun.'], 400);
        }
        self::prepare();
        $store = self::store();
        try {
            wp_send_json_success($store->append($name, (int) ($_POST['konum'] ?? -1), (int) ($_POST['toplam'] ?? 0), (string) file_get_contents((string) $piece['tmp_name'])));
        } catch (Error $e) {
            wp_send_json_error(['message' => $e->getMessage(), 'code' => $e->errorCode, 'size' => $store->partSize($name)], $e->status);
        }
    }

    /** "Yayınla" and "Yüklenenleri sil". */
    public static function adminAction(): void
    {
        check_admin_referer(self::NONCE);
        if (!self::can()) {
            wp_die('Yetkiniz yok.', 403);
        }
        $op = sanitize_key($_POST['op'] ?? '');
        $store = self::store();
        $notice = '';
        try {
            if ($op === 'yayinla') {
                $done = $store->publish();
                update_option(self::LOG_OPTION, ['version' => (string) $done['version'], 'time' => time(), 'user' => get_current_user_id()], false);
                $notice = 'Sürüm ' . $done['version'] . ' yayınlandı. İndirme düğmesi bu sürümü verir; kurulu programlar bir sonraki denetimde güncellenir.'
                    . ($done['removed'] ? ' Eski sürümün ' . count($done['removed']) . ' dosyası silindi.' : '');
            } elseif ($op === 'sil') {
                $store->discard();
                $notice = 'Yüklenen dosyalar silindi; yayındaki sürüm değişmedi.';
            }
        } catch (Error $e) {
            $notice = $e->getMessage();
        }
        set_transient('vernuko_release_notice_' . get_current_user_id(), $notice, 300);
        wp_safe_redirect(self::pageUrl());
        exit;
    }

    private static function size(int $bytes): string
    {
        if ($bytes < 1024) {
            return $bytes . ' bayt';
        }
        $mb = $bytes / 1048576;
        return $mb < 0.1 ? number_format($bytes / 1024, 0, ',', '.') . ' KB' : number_format($mb, $mb < 10 ? 1 : 0, ',', '.') . ' MB';
    }

    public static function page(): void
    {
        if (!self::can()) {
            wp_die('Yetkiniz yok.', 403);
        }
        $store = self::store();
        $now = $store->published();
        $review = $store->review();
        $log = get_option(self::LOG_OPTION);

        echo '<div class="wrap"><h1>Sürümler</h1>';
        if ($n = get_transient('vernuko_release_notice_' . get_current_user_id())) {
            delete_transient('vernuko_release_notice_' . get_current_user_id());
            echo '<div class="notice notice-info"><p>' . esc_html($n) . '</p></div>';
        }
        echo '<p style="max-width:52rem">Windows programının kurulum dosyası ve güncellemeleri buradan yayınlanır. Randevu, Stok ve Teknik Servis aynı kurulum dosyasını kullanır; bir kez yayınlamak üçüne de yeter.</p>';

        echo '<h2>Yayındaki sürüm</h2>';
        if ($now['installer'] === null && !$now['packages']) {
            echo '<p>Henüz sürüm yayınlanmadı. Sitedeki indirme düğmesi "kurulum dosyası henüz yayınlanmadı" yazar.</p>';
        } else {
            echo '<table class="widefat striped" style="max-width:52rem"><tbody>';
            echo '<tr><th scope="row" style="width:14rem">Sürüm</th><td>' . ($now['version'] !== null ? '<strong>' . esc_html($now['version']) . '</strong>' : 'bilinmiyor') . '</td></tr>';
            echo '<tr><th scope="row">Kurulum dosyası (indirme düğmesi)</th><td>' . ($now['installer'] !== null ? esc_html($now['installer']['name'] . ', ' . self::size($now['installer']['size'])) : 'yok') . '</td></tr>';
            $packages = array_map(static fn (array $p): string => $p['name'] . ', ' . self::size($p['size']) . ($p['present'] ? '' : ' (eksik)'), $now['packages']);
            echo '<tr><th scope="row">Güncelleme paketleri</th><td>' . ($packages ? esc_html(implode('; ', $packages)) : 'yok') . '</td></tr>';
            if (is_array($log) && ($log['version'] ?? '') === (string) $now['version'] && !empty($log['time'])) {
                echo '<tr><th scope="row">Yayınlanma</th><td>' . esc_html(wp_date('j F Y H:i', (int) $log['time'])) . '</td></tr>';
            }
            echo '</tbody></table>';
        }
        foreach ($now['problems'] as $problem) {
            echo '<div class="notice notice-error inline" style="max-width:50rem"><p>' . esc_html($problem) . '</p></div>';
        }

        echo '<h2>Yeni sürüm yayınla</h2>';
        echo '<ol style="max-width:52rem"><li>Yeni sürümün üç dosyasını bilgisayarınıza indirin: <code>VernukoApp-win-Setup.exe</code>, <code>VernukoApp-…-full.nupkg</code> ve <code>releases.win.json</code>. GitHub\'da deponun Releases sayfasında, sürümün "Assets" başlığı altında dururlar.</li>'
            . '<li>Aşağıdan üçünü birden seçip <strong>Dosyaları yükle</strong> düğmesine basın. Yükleme bitene kadar bu sayfayı kapatmayın.</li>'
            . '<li>Sayfa dosyaları denetler. Eksik ya da bozuk dosya yoksa <strong>Yayınla</strong> düğmesi açılır; basana kadar sitede hiçbir şey değişmez.</li></ol>';

        $chunk = (int) max(65536, min(2097152, floor(wp_max_upload_size() * 0.8)));
        echo '<p><input type="file" id="vk-surum-dosya" multiple accept=".exe,.nupkg,.json"> <button type="button" class="button button-primary" id="vk-surum-yukle">Dosyaları yükle</button></p>';
        echo '<div id="vk-surum-ilerleme" role="status" aria-live="polite"></div>';
        echo '<noscript><p>Dosya yüklemek için tarayıcıda JavaScript açık olmalıdır.</p></noscript>';

        if ($review['files'] || $review['uploading']) {
            echo '<h3>Yüklenen dosyalar' . ($review['version'] !== null ? ': sürüm ' . esc_html($review['version']) : '') . '</h3>';
            echo '<table class="widefat striped" style="max-width:52rem"><thead><tr><th>Dosya</th><th>Boyut</th><th>Durum</th></tr></thead><tbody>';
            foreach ($review['files'] as $f) {
                echo '<tr><td><code>' . esc_html($f['name']) . '</code></td><td>' . esc_html(self::size($f['size'])) . '</td><td>' . ($f['ok'] ? 'Tamam' : '<strong>Sorunlu</strong>') . ($f['note'] !== '' ? ': ' . esc_html($f['note']) : '') . '</td></tr>';
            }
            foreach ($review['uploading'] as $u) {
                echo '<tr><td><code>' . esc_html($u['name']) . '</code></td><td>' . esc_html(self::size($u['size'])) . '</td><td><strong>Yarım kaldı</strong></td></tr>';
            }
            echo '</tbody></table>';
            foreach ($review['problems'] as $problem) {
                echo '<div class="notice notice-error inline" style="max-width:50rem"><p>' . esc_html($problem) . '</p></div>';
            }
            foreach ($review['warnings'] as $warning) {
                echo '<div class="notice notice-warning inline" style="max-width:50rem"><p>' . esc_html($warning) . '</p></div>';
            }
            echo '<form method="post" action="' . esc_url(admin_url('admin-post.php')) . '" style="margin-top:1rem">';
            wp_nonce_field(self::NONCE);
            echo '<input type="hidden" name="action" value="vernuko_release">';
            if ($review['ready']) {
                echo '<p>Dosyalar eksiksiz. Yayınlayınca indirme düğmesi sürüm ' . esc_html((string) $review['version']) . ' kurulumunu verir, kurulu programlar bu sürüme güncellenir ve eski sürümün dosyaları silinir.</p>';
                echo '<button type="submit" name="op" value="yayinla" class="button button-primary">Sürüm ' . esc_html((string) $review['version']) . ' yayınla</button> ';
            }
            echo '<button type="submit" name="op" value="sil" class="button">Yüklenenleri sil</button></form>';
        }

        echo '<h2>Dosyaların yeri</h2><p style="max-width:52rem">';
        if (self::usesConstant()) {
            echo 'Dosyalar <code>wp-config.php</code> dosyasındaki <code>VERNUKO_LICENSE_RELEASES_DIR</code> satırının gösterdiği klasörde durur: <code>' . esc_html($store->root) . '</code>.'
                . (is_dir($store->root) && is_writable($store->root) ? '' : ' <strong>Bu klasör yok ya da yazılabilir değil; yükleme çalışmaz.</strong>') . ' O satırı silerseniz eklenti kendi klasörünü kullanır.';
        } else {
            echo 'Dosyaları eklenti kendi klasöründe saklar; <code>wp-config.php</code> dosyasına bir şey yazmanız gerekmez. Klasör: <code>' . esc_html($store->root) . '</code>. Kurulum dosyası herkese açıktır; güncelleme paketlerini yalnızca lisansı süren kurulumlar indirebilir.';
        }
        echo '</p>';

        $config = ['url' => admin_url('admin-ajax.php'), 'nonce' => wp_create_nonce(self::NONCE), 'chunk' => $chunk, 'feed' => ReleaseStore::FEED];
        echo '<script>(' . self::script() . ')(' . wp_json_encode($config) . ');</script></div>';
    }

    /** The uploader: sends each chosen file in pieces, carries on after a dropped connection, then reloads the page. */
    private static function script(): string
    {
        return <<<'JS'
function (cfg) {
    var input = document.getElementById('vk-surum-dosya');
    var button = document.getElementById('vk-surum-yukle');
    var out = document.getElementById('vk-surum-ilerleme');
    if (!input || !button || !out || !window.fetch || !window.FormData) { return; }

    function line(text) { var p = document.createElement('p'); p.textContent = text; out.appendChild(p); return p; }
    function wanted(name) {
        return /^[A-Za-z0-9][A-Za-z0-9._-]*$/.test(name) && (name === cfg.feed || /-Setup\.exe$/.test(name) || /-(full|delta)\.nupkg$/.test(name));
    }
    function wait(ms) { return new Promise(function (done) { setTimeout(done, ms); }); }

    async function piece(file, offset) {
        var body = new FormData();
        body.append('action', 'vernuko_release_chunk');
        body.append('_vknonce', cfg.nonce);
        body.append('ad', file.name);
        body.append('konum', String(offset));
        body.append('toplam', String(file.size));
        body.append('parca', file.slice(offset, Math.min(offset + cfg.chunk, file.size)), 'parca');
        var response = await fetch(cfg.url, { method: 'POST', body: body, credentials: 'same-origin' });
        var json = null;
        try { json = await response.json(); } catch (e) { json = null; }
        if (!json || typeof json !== 'object') {
            var error = new Error('Sunucu beklenmeyen bir yanıt verdi (' + response.status + ').');
            error.retry = response.status >= 500;
            throw error;
        }
        return json;
    }

    async function upload(file, row) {
        var offset = 0, failures = 0;
        while (offset < file.size) {
            var json;
            try {
                json = await piece(file, offset);
            } catch (e) {
                failures++;
                if (failures > 4 || e.retry === false) { throw e; }
                row.textContent = file.name + ': bağlantı koptu, yeniden deneniyor…';
                await wait(1500 * failures);
                continue;
            }
            if (json.success && json.data) {
                failures = 0;
                offset = json.data.size;
                row.textContent = file.name + ': %' + Math.floor(offset * 100 / file.size);
                if (json.data.done) { break; }
                continue;
            }
            var data = json.data || {};
            // The piece arrived but its answer was lost: carry on from what the server has.
            if (data.code === 'release.offset' && typeof data.size === 'number' && data.size > 0 && data.size <= file.size && failures < 4) {
                failures++;
                offset = data.size;
                continue;
            }
            throw new Error(data.message || 'Yükleme başarısız.');
        }
        row.textContent = file.name + ': yüklendi';
    }

    button.addEventListener('click', async function () {
        var files = Array.prototype.slice.call(input.files || []);
        out.textContent = '';
        if (!files.length) { line('Önce dosyaları seçin.'); return; }
        button.disabled = true;
        input.disabled = true;
        var ok = 0, failed = 0;
        // The small list first: a wrong file is caught before the long uploads.
        files.sort(function (a, b) { return a.size - b.size; });
        for (var i = 0; i < files.length; i++) {
            var file = files[i];
            if (!wanted(file.name)) { line(file.name + ': bu dosya sitede kullanılmaz, atlandı.'); continue; }
            if (!file.size) { line(file.name + ': dosya boş, atlandı.'); continue; }
            var row = line(file.name + ': %0');
            try {
                await upload(file, row);
                ok++;
            } catch (e) {
                failed++;
                row.textContent = file.name + ': yüklenemedi. ' + (e && e.message ? e.message : '');
            }
        }
        if (ok > 0 && failed === 0) {
            line('Dosyalar denetleniyor…');
            window.location.reload();
            return;
        }
        // A failure stays on screen; the files that did arrive are listed after a reload.
        button.disabled = false;
        input.disabled = false;
        if (ok > 0) {
            var again = line('Yüklenebilen dosyaları görmek için ');
            var link = document.createElement('a');
            link.href = window.location.href;
            link.textContent = 'sayfayı yenileyin';
            again.appendChild(link);
            again.appendChild(document.createTextNode('.'));
        }
    });
}
JS;
    }
}
