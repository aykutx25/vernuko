<?php
/**
 * Sitenin bölümleri: ana sayfanın program vitrini, program sayfalarının üst bölümü ve ekran turu, platformlar,
 * kayıtların yeri, işletmeler ve fiyat listesi. Hepsi sunucuda çizilen bloklardır (functions.php'de kaydedilir);
 * metinler ve ekran görüntüleri inc/urunler.php'deki tek listeden gelir, fiyatlar mağazadaki ürünlerden.
 *
 * Tasarım dili WhatsApp tanıtım görselleriyle aynıdır: lacivert zemin, programın gerçek ekranı, sarı fiyat şeridi.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

defined('ABSPATH') || exit;

/** A full-width section around a server-rendered part. $sinif: the section's own classes. */
function vernuko_bolum(string $sinif, string $html, string $id = ''): string
{
    if ($html === '') {
        return '';
    }
    $ek = ['class' => 'vk-bolum alignfull ' . $sinif];
    if ($id !== '') {
        $ek['id'] = $id;
    }
    return '<section ' . get_block_wrapper_attributes($ek) . '>' . $html . '</section>';
}

/** "399 TL" — a price without the kuruş when there are none (the adverts write it so). */
function vernuko_kisa_fiyat(float $tutar, bool $magaza): string
{
    if ($magaza && function_exists('get_woocommerce_currency') && get_woocommerce_currency() !== 'TRY') {
        return vernuko_magaza_fiyat_metni($tutar);
    }
    $tam = abs($tutar - round($tutar)) < 0.005;
    return number_format($tutar, $tam ? 0 : 2, ',', '.') . ' TL';
}

/**
 * A program's monthly and yearly price, from what is on sale. Empty when the program has no plans yet.
 * avantaj: twelve months minus the yearly price, when both exist and the year is cheaper.
 * @return array{aylik:?array{metin:string,href:string}, yillik:?array{metin:string,href:string}, avantaj:string, cihaz:int}
 */
function vernuko_urun_fiyati(string $id): array
{
    $v = vernuko_fis_verisi($id);
    $ay = null;
    $yil = null;
    foreach ($v['plans'] as $p) {
        if ($p['days'] === 30 && $ay === null) {
            $ay = $p;
        } elseif ($p['days'] === 365 && $yil === null) {
            $yil = $p;
        }
    }
    $hucre = static fn (?array $p): ?array => $p === null ? null : ['metin' => vernuko_kisa_fiyat((float) $p['amount'], $v['shop']), 'href' => (string) $p['href']];
    $fark = $ay !== null && $yil !== null ? (float) $ay['amount'] * 12 - (float) $yil['amount'] : 0.0;
    return [
        'aylik' => $hucre($ay),
        'yillik' => $hucre($yil),
        'avantaj' => $fark > 0.5 ? vernuko_kisa_fiyat($fark, $v['shop']) : '',
        'cihaz' => (int) (($yil ?? $ay)['devices'] ?? 1),
    ];
}

/** A real screenshot of the program, as its window. On a phone it is shown larger than the screen and scrolls sideways. */
function vernuko_ekran_html(array $ekran, bool $hemen = false, string $sinif = ''): string
{
    $dosya = preg_replace('/[^a-z0-9-]/', '', (string) ($ekran['dosya'] ?? ''));
    if ($dosya === '' || !is_readable(get_template_directory() . '/assets/img/ekran/' . $dosya . '.webp')) {
        return '';
    }
    return '<figure class="vk-ekran' . ($sinif !== '' ? ' ' . esc_attr($sinif) : '') . '"><div class="vk-ekran__kaydir" data-vk-kaydir>'
        . '<img src="' . esc_url(get_template_directory_uri() . '/assets/img/ekran/' . $dosya . '.webp') . '" alt="' . esc_attr((string) ($ekran['alt'] ?? '')) . '" width="1366" height="768"'
        . ($hemen ? ' fetchpriority="high" decoding="async"' : ' loading="lazy" decoding="async"') . '>'
        . '</div></figure>';
}

/** The lockup in white, for the navy fields. */
function vernuko_urun_logosu_beyaz(string $id): string
{
    return str_replace('vernuko-yazi.svg', 'vernuko-yazi-beyaz.svg', vernuko_urun_logosu($id));
}

function vernuko_ozellikler_html(array $ozellikler): string
{
    $li = '';
    foreach ($ozellikler as $o) {
        $li .= '<li>' . vernuko_simge((string) $o[0]) . '<span>' . esc_html((string) $o[1]) . '</span></li>';
    }
    return $li === '' ? '' : '<ul class="vk-ozellik">' . $li . '</ul>';
}

/** The yellow price strip under a program: monthly, yearly with the saving, the trial; where to buy. */
function vernuko_serit_html(string $id, string $satinAl): string
{
    $u = vernuko_urun($id);
    $f = vernuko_urun_fiyati($id);
    $hucre = '';
    if ($f['aylik'] !== null) {
        $hucre .= '<div class="vk-serit__fiyat"><span>Aylık</span><b>' . esc_html($f['aylik']['metin']) . '</b></div>';
    }
    if ($f['yillik'] !== null) {
        $hucre .= '<div class="vk-serit__fiyat"><span>Yıllık' . ($f['avantaj'] !== '' ? ' <em>' . esc_html($f['avantaj']) . ' avantaj</em>' : '') . '</span><b>' . esc_html($f['yillik']['metin']) . '</b></div>';
    }
    if ($hucre === '') {
        // No plans yet: say what is true (the trial), and tell the owner where prices come from.
        $not = current_user_can('manage_options')
            ? '<p class="vk-serit__yonetici">' . esc_html($u['ad']) . ' fiyatı burada görünür: <a href="' . esc_url(vernuko_kurulum_adres()) . '">Vernuko kurulumu</a> sayfasından lisans ürünlerini oluşturun. (Bu notu yalnızca yöneticiler görür.)</p>'
            : '';
        return '<div class="vk-serit vk-serit--fiyatsiz"><p class="vk-serit__deneme"><b>30 gün ücretsiz deneme</b><span>Kart bilgisi istenmez.</span></p>' . $not . '</div>';
    }
    return '<div class="vk-serit">' . $hucre
        . '<p class="vk-serit__deneme"><b>30 gün ücretsiz deneme</b><span>Kart bilgisi istenmez.</span></p>'
        . '<p class="vk-serit__al"><a class="vk-dugme vk-dugme--koyu" href="' . esc_url($satinAl) . '">Satın al</a></p>'
        . '</div>';
}

/**
 * One program as a poster: name, headline, who it is for, six features, the real screen, the price strip.
 * $sayfada: on the program's own page (the headline is the page's h1 and the links stay on the page).
 */
function vernuko_panel_html(string $id, bool $sayfada, bool $ilk): string
{
    $u = vernuko_urun($id);
    if ($u === null) {
        return '';
    }
    $sayfa = home_url($u['sayfa']);
    $slogan = implode('<br>', array_map('esc_html', (array) $u['slogan']));
    $baslik = $sayfada
        ? '<h1 class="vk-panel__baslik"><span class="vk-panel__ad">' . vernuko_urun_logosu_beyaz($id) . '</span> <span class="vk-panel__slogan">' . $slogan . '</span></h1>'
        : '<p class="vk-panel__ad">' . vernuko_urun_logosu_beyaz($id) . '</p><h2 class="vk-panel__slogan">' . $slogan . '</h2>';
    $ikinci = $sayfada
        ? '<a class="vk-bag" href="#ekranlar">Ekranlarını görün</a>'
        : '<a class="vk-bag" href="' . esc_url($sayfa) . '">' . esc_html($u['ad']) . ' ekranlarını görün</a>';
    return '<article class="vk-panel" id="' . esc_attr($sayfada ? 'program' : (string) $u['cipa']) . '"' . ($sayfada ? '' : ' data-vk-panel') . '>'
        . '<div class="vk-panel__ust">'
        . '<div class="vk-panel__metin">' . $baslik
        . '<p class="vk-panel__kime">' . esc_html((string) $u['kime']) . '</p>'
        . vernuko_ozellikler_html((array) $u['ozellikler'])
        . '<p class="vk-panel__dugmeler"><a class="vk-dugme vk-dugme--sari" href="' . esc_url(home_url('/indir/')) . '">Deneme sürümünü indir</a>' . $ikinci . '</p>'
        . '</div>'
        . vernuko_ekran_html((array) $u['ekran'], $ilk, 'vk-panel__ekran')
        . '</div>'
        . vernuko_serit_html($id, $sayfada ? '#satin-al' : $sayfa . '#satin-al')
        . '</article>';
}

/** vernuko/vitrin — the home page's opening: the three programs, one shown at a time (all three without JavaScript). */
function vernuko_vitrin_html(): string
{
    $secim = '';
    $paneller = '';
    $ilk = true;
    foreach (vernuko_urunler() as $id => $u) {
        $secim .= '<a href="#' . esc_attr((string) $u['cipa']) . '" data-vk-sec="' . esc_attr((string) $u['cipa']) . '">' . esc_html((string) $u['kisa']) . '</a>';
        $paneller .= vernuko_panel_html((string) $id, false, $ilk);
        $ilk = false;
    }
    wp_enqueue_script('vernuko-vitrin');
    return vernuko_bolum('vk-vitrin vk-koyu',
        '<div class="vk-ic vk-vitrin__ust">'
        . '<h1 class="vk-vitrin__baslik">İşletmeniz için Windows programları</h1>'
        . '<nav class="vk-secim" aria-label="Programlar" data-vk-secim>' . $secim . '</nav>'
        . '</div>'
        . '<div class="vk-vitrin__paneller" data-vk-paneller>' . $paneller . '</div>');
}

/** vernuko/urun-ust — a program page's opening. */
function vernuko_urun_ust_html(string $id): string
{
    wp_enqueue_script('vernuko-vitrin');
    return vernuko_bolum('vk-vitrin vk-vitrin--tek vk-koyu', vernuko_panel_html($id, true, true));
}

/** vernuko/urun-tur — the program's screens, one after another: what each does, and the screen itself. */
function vernuko_urun_tur_html(string $id): string
{
    $u = vernuko_urun($id);
    if ($u === null || empty($u['tur'])) {
        return '';
    }
    $satirlar = '';
    foreach ((array) $u['tur'] as $t) {
        $li = '';
        foreach ((array) $t['maddeler'] as $m) {
            $li .= '<li>' . esc_html((string) $m) . '</li>';
        }
        $satirlar .= '<div class="vk-tur__satir"><div class="vk-tur__metin"><h3>' . esc_html((string) $t['baslik']) . '</h3><ul>' . $li . '</ul></div>'
            . vernuko_ekran_html($t) . '</div>';
    }
    wp_enqueue_script('vernuko-vitrin');
    return vernuko_bolum('vk-tur',
        '<div class="vk-ic"><h2>' . esc_html((string) $u['ad']) . ' ekranları</h2>'
        . '<p class="vk-bolum__giris">Görüntüler programın kendisinden alındı; içindeki kayıtlar örnek veridir.</p>'
        . $satirlar . '</div>', 'ekranlar');
}

/** vernuko/urun-notlar — what every program shares, and what this one does not do. */
function vernuko_urun_notlar_html(string $id): string
{
    $u = vernuko_urun($id);
    if ($u === null) {
        return '';
    }
    $ortak = [
        ['kalkan', 'İnternet kesilse de çalışır; kayıtlar bu bilgisayarda durur.'],
        ['ag', 'Aynı işyerindeki diğer bilgisayarlar ana bilgisayara yerel ağdan bağlanır.'],
        ['kisiler', 'Kullanıcılar, roller ve yetkiler; kim neyi değiştirdi, denetim günlüğünde.'],
        ['kutu', 'Şifreli yedek: USB bellek, harici disk ya da kendi bulut klasörünüz.'],
    ];
    $yakinda = vernuko_yakinda_metni();
    return vernuko_bolum('vk-notlar',
        '<div class="vk-ic vk-notlar__izgara">'
        . '<div><h2>Üç programda da olanlar</h2>' . vernuko_ozellikler_html($ortak) . '</div>'
        . '<div><h2>Yapmadıkları</h2><p>' . esc_html((string) $u['yapmaz']) . '</p>'
        . ($yakinda !== '' ? '<p>Windows 10 ve 11\'de çalışır. ' . esc_html($yakinda) . ' sürümleri yakında.</p>' : '')
        . '</div></div>');
}

/** vernuko/platformlar — where the programs run today, and what is coming. */
function vernuko_platformlar_html(): string
{
    $li = '';
    foreach (vernuko_platformlar() as $p) {
        $var = $p['durum'] === 'var';
        $li .= '<li class="vk-platform" data-durum="' . ($var ? 'var' : 'yakinda') . '">' . vernuko_simge((string) $p['simge'])
            . '<span class="vk-platform__ad">' . esc_html((string) $p['ad']) . '</span>'
            . '<span class="vk-platform__ayrinti">' . esc_html((string) $p['ayrinti']) . '</span>'
            . '<span class="vk-platform__durum">' . ($var ? 'Şimdi' : 'Yakında') . '</span></li>';
    }
    $yakinda = vernuko_yakinda_metni();
    return vernuko_bolum('vk-platformlar',
        '<div class="vk-ic vk-platformlar__izgara"><div><h2>Hangi cihazlarda çalışır?</h2>'
        . '<p>Programlar bugün Windows bilgisayarda çalışır.' . ($yakinda !== '' ? ' ' . esc_html($yakinda) . ' sürümleri hazırlanıyor.' : '') . '</p></div>'
        . '<ul class="vk-platformlar__liste">' . $li . '</ul></div>', 'cihazlar');
}

/** vernuko/kayit — where the records are kept: programs that run over the internet, and Vernuko. */
function vernuko_kayit_html(): string
{
    $satirlar = [
        ['Kayıtlar nerede durur?', 'Programı satan firmanın sunucusunda', 'İşletmenizin bilgisayarında'],
        ['İnternet kesilince', 'Çoğu zaman programa ulaşılamaz', 'Çalışmaya devam eder'],
        ['Yedek', 'Firmanın sunucusunda', 'Şifreli; USB bellekte, harici diskte ya da kendi bulut klasörünüzde'],
        ['Birden fazla bilgisayar', 'İnternet üzerinden bağlanır', 'Aynı işyerinde yerel ağdan bağlanır'],
        ['İnternet ne için gerekir?', 'Her işlem için', 'Lisans yenilemesi, güncellemeler ve isterseniz SMS hatırlatması için'],
    ];
    $tr = '';
    foreach ($satirlar as $s) {
        $tr .= '<tr><th scope="row">' . esc_html($s[0]) . '</th><td data-baslik="İnternetten çalışan programlar">' . esc_html($s[1]) . '</td><td data-baslik="Vernuko">' . esc_html($s[2]) . '</td></tr>';
    }
    return vernuko_bolum('vk-kayit',
        '<div class="vk-ic"><h2>Kayıtlarınız kendi bilgisayarınızda durur.</h2>'
        . '<p class="vk-bolum__giris">Müşteri, stok ve kasa kayıtları başka bir şirketin sunucusuna gitmez. İnternet kesildiğinde iş durmaz.</p>'
        . '<table class="vk-tablo vk-kayit__tablo"><thead><tr><td></td><th scope="col">İnternetten çalışan programlar</th><th scope="col">Vernuko</th></tr></thead><tbody>' . $tr . '</tbody></table></div>', 'kayitlar');
}

/** vernuko/isletmeler — which program is for which trade. */
function vernuko_isletmeler_html(): string
{
    $sutun = '';
    foreach (vernuko_urunler() as $id => $u) {
        $li = '';
        foreach ((array) ($u['isletmeler'] ?? []) as $i) {
            $li .= '<li>' . esc_html((string) $i) . '</li>';
        }
        $sutun .= '<div class="vk-isletme"><h3><a href="' . esc_url(home_url($u['sayfa'])) . '">' . vernuko_urun_logosu((string) $id) . '</a></h3>'
            . '<p>' . esc_html((string) $u['ozet']) . '</p><ul>' . $li . '</ul></div>';
    }
    return vernuko_bolum('vk-isletmeler',
        '<div class="vk-ic"><h2>İşletmeniz hangisi?</h2><div class="vk-isletmeler__izgara">' . $sutun . '</div></div>', 'isletmeler');
}

/** vernuko/fiyat-listesi — every program's price in one table, on the yellow field. */
function vernuko_fiyat_listesi_html(): string
{
    $tr = '';
    $cihaz = 1;
    $var = false;
    foreach (vernuko_urunler() as $id => $u) {
        $f = vernuko_urun_fiyati((string) $id);
        $sayfa = home_url($u['sayfa']);
        if ($f['aylik'] === null && $f['yillik'] === null) {
            $tr .= '<tr><th scope="row"><a href="' . esc_url($sayfa) . '">' . vernuko_urun_logosu((string) $id) . '</a></th><td colspan="3" class="vk-fiyatlar__yok">Henüz satışta değil</td></tr>';
            continue;
        }
        $var = true;
        $cihaz = $f['cihaz'];
        $tr .= '<tr><th scope="row"><a href="' . esc_url($sayfa) . '">' . vernuko_urun_logosu((string) $id) . '</a></th>'
            . '<td data-baslik="Aylık">' . ($f['aylik'] !== null ? '<b>' . esc_html($f['aylik']['metin']) . '</b>' : '') . '</td>'
            . '<td data-baslik="Yıllık">' . ($f['yillik'] !== null ? '<b>' . esc_html($f['yillik']['metin']) . '</b>' . ($f['avantaj'] !== '' ? ' <em>' . esc_html($f['avantaj']) . ' avantaj</em>' : '') : '') . '</td>'
            . '<td class="vk-fiyatlar__al"><a class="vk-dugme vk-dugme--koyu" href="' . esc_url($sayfa . '#satin-al') . '">Satın al</a></td></tr>';
    }
    if (!$var && !current_user_can('manage_options')) {
        return '';
    }
    $not = $var
        ? '<ul class="vk-fiyatlar__notlar"><li>Fiyat ' . (int) $cihaz . ' bilgisayar içindir; her programın lisansı ayrıdır.</li><li>Kurulum ücreti, kullanıcı başına ücret ve komisyon yok.</li><li>30 gün ücretsiz deneme; kart bilgisi istenmez.</li></ul>'
        : '<p class="vk-uyari">Fiyatlar burada görünür: <a href="' . esc_url(vernuko_kurulum_adres()) . '">Vernuko kurulumu</a> sayfasından lisans ürünlerini oluşturun. (Bu notu yalnızca yöneticiler görür.)</p>';
    return vernuko_bolum('vk-fiyatlar',
        '<div class="vk-ic"><h2>Fiyatlar</h2>'
        . '<table class="vk-tablo vk-fiyatlar__tablo"><thead><tr><th scope="col">Program</th><th scope="col">Aylık</th><th scope="col">Yıllık</th><td></td></tr></thead><tbody>' . $tr . '</tbody></table>'
        . $not
        . '<p class="vk-fiyatlar__indir"><a class="vk-bag" href="' . esc_url(home_url('/indir/')) . '">Önce deneyin: deneme sürümünü indirin</a></p></div>', 'fiyat');
}
