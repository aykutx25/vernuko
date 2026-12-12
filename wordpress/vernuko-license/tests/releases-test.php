<?php
/** Sürüm klasörü testleri (PHPUnit ve WordPress gerektirmez): php tests/releases-test.php */

require __DIR__ . '/../src/Core.php';
require __DIR__ . '/../src/Releases.php';

use Vernuko\License\Error;
use Vernuko\License\Products;
use Vernuko\License\ReleaseStore;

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

function freshDir(): string
{
    $dir = sys_get_temp_dir() . '/vernuko-surum-test-' . bin2hex(random_bytes(6));
    mkdir($dir, 0700, true);
    return $dir;
}

function removeDir(string $dir): void
{
    foreach (scandir($dir) ?: [] as $name) {
        if ($name === '.' || $name === '..') {
            continue;
        }
        is_dir("$dir/$name") ? removeDir("$dir/$name") : unlink("$dir/$name");
    }
    rmdir($dir);
}

function setupBytes(int $n = 3000): string
{
    return 'MZ' . random_bytes($n);
}

function packageBytes(int $n = 5000): string
{
    return "PK\x03\x04" . random_bytes($n);
}

/** A Velopack list for the given packages: name => [version, type, bytes]. */
function feedJson(array $packages, bool $sha256 = true): string
{
    $assets = [];
    foreach ($packages as $name => [$version, $type, $bytes]) {
        $a = ['PackageId' => 'VernukoApp', 'Version' => $version, 'Type' => $type, 'FileName' => $name, 'SHA1' => strtoupper(sha1($bytes)), 'Size' => strlen($bytes)];
        if ($sha256) {
            $a['SHA256'] = strtoupper(hash('sha256', $bytes));
        }
        $assets[] = $a;
    }
    return json_encode(['Assets' => $assets]);
}

/** Uploads a whole file in pieces, the way the admin page's script does. */
function upload(ReleaseStore $store, string $name, string $bytes, int $piece = 1024): array
{
    $result = ['size' => 0, 'done' => false];
    for ($offset = 0; $offset < strlen($bytes); $offset += $piece) {
        $result = $store->append($name, $offset, strlen($bytes), substr($bytes, $offset, $piece));
    }
    return $result;
}

function problems(array $review): string
{
    return implode(' | ', $review['problems']);
}

// ---------------------------------------------------------------- Dosya adları

check(ReleaseStore::kind('VernukoApp-win-Setup.exe') === 'setup', 'kurulum dosyası adı tanınır');
check(ReleaseStore::kind('VernukoApp-0.18.0-full.nupkg') === 'package', 'tam paket adı tanınır');
check(ReleaseStore::kind('VernukoApp-0.18.0-delta.nupkg') === 'package', 'fark paketi adı tanınır');
check(ReleaseStore::kind('releases.win.json') === 'feed', 'güncelleme listesi adı tanınır');
check(ReleaseStore::kind('VernukoApp-0.18.0-ci.100-full.nupkg') === 'package', 'CI sürüm adındaki paket tanınır');
foreach (['', 'VernukoApp-win-Portable.zip', 'RELEASES', 'assets.win.json', 'kabuk.php', 'x-Setup.exe.php', 'kabuk.php-Setup.exe', 'kabuk.php.x-Setup.exe', 'a.PHTML.b-full.nupkg', 'x.php5-full.nupkg', '.htaccess', '../x-Setup.exe', 'a/b-Setup.exe', 'a\\b-Setup.exe',
    'x -Setup.exe', "x\n-Setup.exe", 'releases.win.json.bak', '-Setup.exe', str_repeat('a', 160) . '-Setup.exe'] as $bad) {
    check(ReleaseStore::kind($bad) === null, 'kullanılmayan ya da tehlikeli ad reddedilir: ' . json_encode($bad));
}

// ---------------------------------------------------------------- Yayındaki dosyalar

$root = freshDir();
$store = new ReleaseStore($root . '/');
check($store->root === $root, 'klasör yolunun sonundaki bölü atılır');
check($store->installer() === null, 'boş klasörde kurulum dosyası yok');
check((new ReleaseStore(''))->installer() === null, 'klasör tanımsızken kurulum dosyası yok');
check((new ReleaseStore($root . '/olmayan'))->installer() === null, 'olmayan klasörde kurulum dosyası yok');
check($store->published() === ['version' => null, 'installer' => null, 'packages' => [], 'problems' => []], 'boş klasör: yayında sürüm yok, sorun yok');

$oldPackage = packageBytes();
file_put_contents("$root/VernukoApp-0.17.0-full.nupkg", $oldPackage);
file_put_contents("$root/VernukoApp-win-Setup.exe", setupBytes(2000));
file_put_contents("$root/releases.win.json", feedJson(['VernukoApp-0.17.0-full.nupkg' => ['0.17.0', 'Full', $oldPackage]]));

$i = $store->installer();
check($i !== null && $i['name'] === 'VernukoApp-win-Setup.exe' && $i['size'] === 2002 && $i['version'] === '0.17.0' && $i['shared'] === true, 'Randevu: ortak kurulum dosyası ve sürümü');
$i = $store->installer(Products::STOK);
check($i !== null && $i['path'] === "$root/VernukoApp-win-Setup.exe" && $i['shared'] === true, 'Stok: kendi dosyası yokken ortak kurulum dosyasını alır');
$i = $store->installer(Products::SERVIS);
check($i !== null && $i['shared'] === true && $i['version'] === '0.17.0', 'Teknik Servis: ortak kurulum dosyasını alır');
check($store->installer('bilinmeyen-program') === null, 'bilinmeyen program için kurulum dosyası yok');

check($store->updateFile(Products::STOK, 'releases.win.json') === "$root/releases.win.json", 'Stok kurulumu güncelleme listesini ortak klasörden alır');
check($store->updateFile(Products::SERVIS, 'VernukoApp-0.17.0-full.nupkg') === "$root/VernukoApp-0.17.0-full.nupkg", 'Teknik Servis kurulumu paketi ortak klasörden alır');
check($store->updateFile(Products::RANDEVU, 'olmayan.nupkg') === null, 'olmayan güncelleme dosyası verilmez');
foreach (['../wp-config.php', '_yukleme/x', '.htaccess', '', 'a/b'] as $bad) {
    check($store->updateFile(Products::RANDEVU, $bad) === null, 'klasör dışına çıkan ya da gizli ad verilmez: ' . json_encode($bad));
}
check((new ReleaseStore(''))->updateFile(Products::RANDEVU, 'releases.win.json') === null, 'klasör tanımsızken güncelleme dosyası verilmez');
file_put_contents("$root/index.php", "<?php\n");
file_put_contents("$root/RELEASES", 'x');
check($store->updateFile(Products::RANDEVU, 'index.php') === null, 'klasördeki PHP dosyası güncelleme adresinden verilmez');
check($store->updateFile(Products::RANDEVU, 'RELEASES') === "$root/RELEASES", 'eski biçimli RELEASES listesi verilir');
unlink("$root/RELEASES");

// A program's own sub-folder still wins when it holds its own files (sites set up before 1.8.0).
mkdir("$root/" . Products::STOK);
file_put_contents("$root/" . Products::STOK . '/Stok-win-Setup.exe', setupBytes(900));
$i = $store->installer(Products::STOK);
check($i !== null && $i['name'] === 'Stok-win-Setup.exe' && $i['shared'] === false && $i['version'] === null, 'Stok: kendi alt klasöründeki kurulum dosyası önceliklidir');
check($store->updateFile(Products::STOK, 'releases.win.json') === "$root/releases.win.json", 'Stok alt klasöründe liste yokken güncellemeler ortak klasörden gelir');
file_put_contents("$root/" . Products::STOK . '/releases.win.json', feedJson(['Stok-0.3.0-full.nupkg' => ['0.3.0', 'Full', 'x']]));
check($store->updateFile(Products::STOK, 'releases.win.json') === "$root/" . Products::STOK . '/releases.win.json', 'Stok alt klasöründe liste varsa güncellemeler oradan gelir');
check($store->installer(Products::STOK)['version'] === '0.3.0', 'Stok alt klasörünün sürümü kendi listesinden okunur');
check($store->installer(Products::SERVIS)['shared'] === true, 'Stok alt klasörü Teknik Servis\'i etkilemez');

$now = $store->published();
check($now['version'] === '0.17.0' && count($now['packages']) === 1 && $now['packages'][0]['present'] === true && $now['problems'] === [], 'yayındaki sürüm: 0.17.0, paket yerinde');

// ---------------------------------------------------------------- Parça parça yükleme

$review = $store->review();
check($review['files'] === [] && $review['ready'] === false && $review['problems'] === [] && $review['version'] === null, 'bekleyen dosya yokken denetim boştur');

$setup = setupBytes(4000);
$r = $store->append('VernukoApp-win-Setup.exe', 0, strlen($setup), substr($setup, 0, 1500));
check($r === ['size' => 1500, 'done' => false], 'ilk parça yazılır');
check($store->partSize('VernukoApp-win-Setup.exe') === 1500, 'yarım yüklemenin boyutu okunur');
expectError(fn () => $store->append('VernukoApp-win-Setup.exe', 3000, strlen($setup), substr($setup, 3000)), 'release.offset', 'atlanan parça kabul edilmez');
expectError(fn () => $store->append('VernukoApp-win-Setup.exe', 1000, strlen($setup), substr($setup, 1000, 500)), 'release.offset', 'yinelenen parça kabul edilmez');
check($store->partSize('VernukoApp-win-Setup.exe') === 1500, 'reddedilen parça dosyayı değiştirmez');
$r = $store->append('VernukoApp-win-Setup.exe', 1500, strlen($setup), substr($setup, 1500, 1500));
check($r === ['size' => 3000, 'done' => false], 'sıradaki parça eklenir');
check(problems($store->review()) !== '' && $store->review()['ready'] === false && $store->review()['uploading'][0]['name'] === 'VernukoApp-win-Setup.exe', 'yarım kalan dosya denetimde görünür ve yayını engeller');
$r = $store->append('VernukoApp-win-Setup.exe', 3000, strlen($setup), substr($setup, 3000));
check($r === ['size' => strlen($setup), 'done' => true], 'son parça dosyayı tamamlar');
check(file_get_contents("$root/_yukleme/VernukoApp-win-Setup.exe") === $setup, 'parçalar birleşince dosya özgün dosyayla aynıdır');
check(!file_exists("$root/_yukleme/VernukoApp-win-Setup.exe.part"), 'tamamlanan yüklemenin yarım dosyası kalmaz');
check($store->partSize('VernukoApp-win-Setup.exe') === 0, 'tamamlanan yüklemenin yarım boyutu sıfırdır');
check($store->installer()['size'] === 2002, 'yüklenen dosya yayınlanana kadar indirme düğmesi eski dosyayı verir');
check($store->updateFile(Products::RANDEVU, 'VernukoApp-win-Setup.exe') === "$root/VernukoApp-win-Setup.exe", 'bekleyen dosya güncelleme adresinden verilmez');

// The last piece arrived but its answer was lost: the browser sends it again and must hear "done", not an error.
$r = $store->append('VernukoApp-win-Setup.exe', 3000, strlen($setup), substr($setup, 3000));
check($r === ['size' => strlen($setup), 'done' => true], 'yanıtı kaybolan son parça yeniden gelince dosya tamam sayılır');
check(file_get_contents("$root/_yukleme/VernukoApp-win-Setup.exe") === $setup && !file_exists("$root/_yukleme/VernukoApp-win-Setup.exe.part"), 'yinelenen son parça dosyayı değiştirmez, yarım dosya bırakmaz');
expectError(fn () => $store->append('VernukoApp-win-Setup.exe', 3000, strlen($setup), str_repeat('x', strlen($setup) - 3000)), 'release.offset', 'tamamlanmış dosyaya farklı bir son parça kabul edilmez');
expectError(fn () => $store->append('VernukoApp-win-Setup.exe', 1500, strlen($setup), substr($setup, 1500, 1500)), 'release.offset', 'tamamlanmış dosyaya ara parça kabul edilmez');
expectError(fn () => $store->append('Yeni-win-Setup.exe', 500, 1000, str_repeat('x', 500)), 'release.offset', 'başlamamış bir yüklemeye ara parça kabul edilmez');
check(!file_exists("$root/_yukleme/VernukoApp-win-Setup.exe.part") && !file_exists("$root/_yukleme/Yeni-win-Setup.exe.part"), 'reddedilen parça boş bir yarım dosya bırakmaz');
check($store->review()['uploading'] === [], 'reddedilen parçalardan sonra yarım kalmış dosya görünmez');

expectError(fn () => $store->append('kabuk.php', 0, 10, '<?php echo'), 'release.name', 'PHP dosyası yüklenemez');
expectError(fn () => $store->append('../x-Setup.exe', 0, 10, 'MZ12345678'), 'release.name', 'klasör dışına çıkan ad yüklenemez');
expectError(fn () => $store->append('VernukoApp-win-Portable.zip', 0, 10, "PK\x03\x04123456"), 'release.name', 'gerekmeyen dosya yüklenemez');
expectError(fn () => $store->append('Sahte-win-Setup.exe', 0, 12, '<?php echo 1'), 'release.content', 'MZ ile başlamayan kurulum dosyası reddedilir');
expectError(fn () => $store->append('Sahte-1.0.0-full.nupkg', 0, 12, 'MZ0123456789'), 'release.content', 'zip olmayan paket reddedilir');
expectError(fn () => $store->append('releases.win.json', 0, 12, '<html>123456'), 'release.content', 'JSON olmayan liste reddedilir');
expectError(fn () => $store->append('Sahte-win-Setup.exe', 0, 0, ''), 'release.size', 'boş dosya reddedilir');
expectError(fn () => $store->append('Sahte-win-Setup.exe', 0, ReleaseStore::MAX_BYTES + 1, 'MZ'), 'release.size', 'sınırdan büyük dosya reddedilir');
expectError(fn () => $store->append('releases.win.json', 0, ReleaseStore::MAX_FEED_BYTES + 1, '{'), 'release.size', 'sınırdan büyük liste reddedilir');
expectError(fn () => $store->append('Sahte-win-Setup.exe', 0, 4, 'MZ12345'), 'release.piece', 'bildirilen boyutu aşan parça reddedilir');
expectError(fn () => $store->append('Sahte-win-Setup.exe', -1, 4, 'MZ12'), 'release.piece', 'eksi konum reddedilir');
check(!file_exists("$root/_yukleme/Sahte-win-Setup.exe") && !file_exists("$root/_yukleme/Sahte-win-Setup.exe.part") && !file_exists("$root/_yukleme/kabuk.php"), 'reddedilen dosyalardan iz kalmaz');

// Starting again at 0 replaces both a half and a finished upload.
upload($store, 'VernukoApp-win-Setup.exe', setupBytes(700), 300);
check(filesize("$root/_yukleme/VernukoApp-win-Setup.exe") === 702, 'aynı dosya yeniden yüklenince eskisinin yerini alır');
upload($store, 'VernukoApp-win-Setup.exe', $setup);

// ---------------------------------------------------------------- Denetim

$review = $store->review();
check($review['ready'] === false && str_contains(problems($review), 'releases.win.json') && $review['version'] === null, 'liste yüklenmeden sürüm yayınlanamaz');
expectError(fn () => $store->publish(), 'release.not_ready', 'eksik sürüm yayınlanmaz');

$package = packageBytes(9000);
$feed = feedJson(['VernukoApp-0.18.0-full.nupkg' => ['0.18.0', 'Full', $package]]);
upload($store, 'releases.win.json', $feed);
$review = $store->review();
check($review['ready'] === false && $review['version'] === '0.18.0' && str_contains(problems($review), 'VernukoApp-0.18.0-full.nupkg yüklenmedi'), 'listede adı geçen paket yüklenmeden yayınlanamaz');

// A package that lost a few bytes on the way.
upload($store, 'VernukoApp-0.18.0-full.nupkg', substr($package, 0, 8000));
$review = $store->review();
check($review['ready'] === false && str_contains(problems($review), 'boyutu listedekinden farklı'), 'boyutu tutmayan paket yayınlanamaz');
// The right size but different bytes.
$damaged = $package;
$damaged[5000] = $damaged[5000] === 'a' ? 'b' : 'a';
upload($store, 'VernukoApp-0.18.0-full.nupkg', $damaged);
$review = $store->review();
check($review['ready'] === false && str_contains(problems($review), 'içeriği listedekinden farklı'), 'içeriği bozuk paket yayınlanamaz');
$row = array_values(array_filter($review['files'], static fn (array $f): bool => $f['name'] === 'VernukoApp-0.18.0-full.nupkg'))[0];
check($row['ok'] === false, 'bozuk paket listede sorunlu görünür');

upload($store, 'VernukoApp-0.18.0-full.nupkg', $package);
$review = $store->review();
check($review['ready'] === true && $review['problems'] === [] && $review['warnings'] === [] && $review['version'] === '0.18.0' && count($review['files']) === 3, 'üç dosya tamam: sürüm 0.18.0 yayına hazır');

// A second installer and a package the list does not name.
upload($store, 'Baska-win-Setup.exe', setupBytes(500));
check($store->review()['ready'] === false && str_contains(problems($store->review()), 'Birden çok kurulum dosyası'), 'iki kurulum dosyası varken yayınlanamaz');
unlink("$root/_yukleme/Baska-win-Setup.exe");
upload($store, 'VernukoApp-0.16.0-full.nupkg', packageBytes(400));
$review = $store->review();
check($review['ready'] === true && count($review['warnings']) === 1 && str_contains($review['warnings'][0], 'VernukoApp-0.16.0-full.nupkg'), 'listede olmayan paket uyarıdır, yayını engellemez');

// SHA1-only lists (older Velopack) are checked with SHA1.
$sha1Feed = feedJson(['VernukoApp-0.18.0-full.nupkg' => ['0.18.0', 'Full', $package]], false);
upload($store, 'releases.win.json', $sha1Feed);
check($store->review()['ready'] === true, 'yalnızca SHA1 içeren liste de doğrulanır');
upload($store, 'VernukoApp-0.18.0-full.nupkg', $damaged);
check($store->review()['ready'] === false, 'SHA1 ile de bozuk paket yakalanır');
upload($store, 'VernukoApp-0.18.0-full.nupkg', $package);

// Lists that are not what they claim.
upload($store, 'releases.win.json', '{"Assets":[]}');
check($store->review()['ready'] === false && str_contains(problems($store->review()), 'okunamadı ya da boş'), 'boş liste yayınlanamaz');
upload($store, 'releases.win.json', '{"Assets":[{"FileName":"../../wp-config.php","Version":"9.9.9","Type":"Full","Size":1}]}');
check($store->review()['ready'] === false && str_contains(problems($store->review()), 'geçersiz bir dosya adı'), 'klasör dışını gösteren liste yayınlanamaz');
upload($store, 'releases.win.json', '{"Assets":[{"FileName":"VernukoApp-0.18.0-delta.nupkg","Version":"0.18.0","Type":"Delta","Size":1}]}');
check($store->review()['ready'] === false && str_contains(problems($store->review()), 'tam paket'), 'tam paketi olmayan liste yayınlanamaz');
upload($store, 'releases.win.json', '{ bozuk');
check($store->review()['ready'] === false, 'bozuk JSON yayınlanamaz');
upload($store, 'releases.win.json', "\xEF\xBB\xBF" . $feed);
check($store->review()['ready'] === true, 'başında BOM olan liste okunur');
upload($store, 'releases.win.json', $feed);

// ---------------------------------------------------------------- Yayınlama

file_put_contents("$root/notlar.txt", 'dokunma');
file_put_contents("$root/Eski-win-Setup.exe", setupBytes(100));
$done = $store->publish();
sort($done['removed']);
check($done['version'] === '0.18.0', 'yayınlanan sürüm bildirilir');
check($done['removed'] === ['Eski-win-Setup.exe', 'VernukoApp-0.17.0-full.nupkg'], 'yeni listenin adını anmadığı eski paket ve eski kurulum dosyası silinir: ' . json_encode($done['removed']));
check(file_get_contents("$root/VernukoApp-win-Setup.exe") === $setup, 'yeni kurulum dosyası yerinde');
check(file_get_contents("$root/VernukoApp-0.18.0-full.nupkg") === $package, 'yeni paket yerinde');
check(file_get_contents("$root/releases.win.json") === $feed, 'yeni liste yerinde');
check(!is_dir("$root/_yukleme"), 'yayından sonra bekleme klasörü kalmaz (listede olmayan paket de atılır)');
check(!file_exists("$root/VernukoApp-0.16.0-full.nupkg"), 'listede olmayan paket yayınlanmaz');
check(file_get_contents("$root/notlar.txt") === 'dokunma', 'eklentinin tanımadığı dosyalara dokunulmaz');
check(file_exists("$root/" . Products::STOK . '/Stok-win-Setup.exe') && file_exists("$root/" . Products::STOK . '/releases.win.json'), 'programların kendi alt klasörlerine dokunulmaz');

$now = $store->published();
check($now['version'] === '0.18.0' && $now['installer']['size'] === strlen($setup) && $now['problems'] === [] && $now['packages'][0]['name'] === 'VernukoApp-0.18.0-full.nupkg', 'yayındaki sürüm artık 0.18.0');
check($store->installer(Products::SERVIS)['version'] === '0.18.0', 'Teknik Servis de yeni sürümü indirir');
check($store->updateFile(Products::SERVIS, 'VernukoApp-0.18.0-full.nupkg') === "$root/VernukoApp-0.18.0-full.nupkg", 'kurulu programlar yeni paketi alır');
check($store->updateFile(Products::RANDEVU, 'VernukoApp-0.17.0-full.nupkg') === null, 'eski paket artık verilmez');
check($store->review()['files'] === [] && $store->review()['ready'] === false, 'yayından sonra bekleyen dosya kalmaz');
expectError(fn () => $store->publish(), 'release.not_ready', 'bekleyen dosya yokken yayınlanmaz');

// A newer list that keeps naming a package already published: only the new files have to be uploaded.
$next = packageBytes(7000);
$delta = packageBytes(300);
$nextFeed = feedJson([
    'VernukoApp-0.18.0-full.nupkg' => ['0.18.0', 'Full', $package],
    'VernukoApp-0.19.0-delta.nupkg' => ['0.19.0', 'Delta', $delta],
    'VernukoApp-0.19.0-full.nupkg' => ['0.19.0', 'Full', $next],
]);
upload($store, 'releases.win.json', $nextFeed);
upload($store, 'VernukoApp-win-Setup.exe', setupBytes(4100));
upload($store, 'VernukoApp-0.19.0-full.nupkg', $next);
check($store->review()['ready'] === false && str_contains(problems($store->review()), 'VernukoApp-0.19.0-delta.nupkg yüklenmedi'), 'listedeki fark paketi de yüklenmelidir');
upload($store, 'VernukoApp-0.19.0-delta.nupkg', $delta);
$review = $store->review();
check($review['ready'] === true && $review['version'] === '0.19.0', 'yayındaki paketi yeniden yüklemeden 0.19.0 hazır');
$done = $store->publish();
check($done['version'] === '0.19.0' && $done['removed'] === [], 'yeni listenin andığı eski paket silinmez');
check($store->published()['version'] === '0.19.0' && count($store->published()['packages']) === 3 && $store->published()['problems'] === [], '0.19.0 yayında, üç paket yerinde');
check($store->installer()['size'] === 4102, 'indirme düğmesi yeni kurulum dosyasını verir');

// A published package that no longer matches a new list must be uploaded again.
$changed = packageBytes(7000);
upload($store, 'releases.win.json', feedJson(['VernukoApp-0.19.0-full.nupkg' => ['0.19.0', 'Full', $changed]]));
upload($store, 'VernukoApp-win-Setup.exe', setupBytes(4200));
check($store->review()['ready'] === false && str_contains(problems($store->review()), 'yayında ama listeyle uyuşmuyor'), 'yayındaki paket yeni listeyle uyuşmuyorsa yeniden yüklenmelidir');
$store->discard();
check(!is_dir("$root/_yukleme") && $store->published()['version'] === '0.19.0', 'yüklenenleri silmek yayındaki sürümü değiştirmez');

// An older version than the published one: a warning, not a block.
upload($store, 'releases.win.json', $feed);
upload($store, 'VernukoApp-win-Setup.exe', $setup);
upload($store, 'VernukoApp-0.18.0-full.nupkg', $package);
$review = $store->review();
check($review['ready'] === true && count($review['warnings']) === 1 && str_contains($review['warnings'][0], 'eski'), 'yayındakinden eski sürüm uyarıyla yayınlanabilir');
$store->discard();

// ---------------------------------------------------------------- Sürümün hatırlanması

$calls = [];
$memory = [];
$remembering = new ReleaseStore($root, function (string $key, callable $work) use (&$calls, &$memory): string {
    $calls[] = $key;
    return $memory[$key] ??= $work();
});
check($remembering->installer()['version'] === '0.19.0' && count($memory) === 1, 'sürüm listeden bir kez okunur ve hatırlanır');
$memory[$calls[0]] = '9.9.9';
check($remembering->installer(Products::SERVIS)['version'] === '9.9.9', 'liste değişmedikçe hatırlanan sürüm kullanılır');
file_put_contents("$root/releases.win.json", $feed);
touch("$root/releases.win.json", time() + 5);
check($remembering->installer()['version'] === '0.18.0' && count($memory) === 2, 'liste değişince sürüm yeniden okunur');
file_put_contents("$root/releases.win.json", $nextFeed);

// ---------------------------------------------------------------- Yayındaki klasörün sorunları

unlink("$root/VernukoApp-0.19.0-delta.nupkg");
$now = $store->published();
check(count($now['problems']) === 1 && str_contains($now['problems'][0], 'VernukoApp-0.19.0-delta.nupkg'), 'listede olup klasörde olmayan paket sorun olarak görünür');
unlink("$root/releases.win.json");
check(str_contains(implode(' ', $store->published()['problems']), 'Güncelleme listesi'), 'kurulum dosyası var, liste yok: sorun olarak görünür');
check($store->installer()['version'] === null, 'liste yokken sürüm bilinmez ama kurulum dosyası verilir');
file_put_contents("$root/releases.win.json", $nextFeed);
unlink("$root/VernukoApp-win-Setup.exe");
check(str_contains(implode(' ', $store->published()['problems']), 'Kurulum dosyası yok'), 'liste var, kurulum dosyası yok: sorun olarak görünür');

removeDir($root);

echo $failures === 0 ? "OK ($count kontrol)\n" : "$failures / $count kontrol başarısız\n";
exit($failures === 0 ? 0 : 1);
