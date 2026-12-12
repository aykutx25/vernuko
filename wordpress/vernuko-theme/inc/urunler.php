<?php
/**
 * Vernuko programları: tanıtım bilgileri ve satış durumu.
 *
 * Kimlikler lisans eklentisindekilerle aynıdır (Vernuko\License\Products). Bir program "satışta" sayılır, o programa
 * ait fiyatı olan en az bir "Yeni lisans" varsa: WooCommerce etkinse mağazada bir lisans ürünü (inc/magaza.php),
 * değilse eklentinin "Paketler ve satış" sayfasında bir paket. Eklendiği an ürün sayfası "geliştiriliyor" notu yerine
 * fiyat fişini ve (kurulum dosyası yüklendiyse) indirme düğmesini gösterir; temada bir şey değişmez.
 *
 * Yeni program: "vernuko_tema_urunler" süzgeciyle buraya, "vernuko_license_products" süzgeciyle eklentiye eklenir.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

defined('ABSPATH') || exit;

const VERNUKO_RANDEVU = 'vernuko-desktop';

/**
 * What the site says about each program. One place: the home page's showcase, the program pages, the price list,
 * the footer and the header all read it.
 *
 *  slogan     the headline, as lines (the same as on the WhatsApp adverts)
 *  kime       who it is for, one line
 *  ozellikler six features: [icon, text]
 *  ekran      the program's main screen: a real screenshot in assets/img/ekran/ (demo data), with its description
 *  tur        the screen tour on the program's page: heading, points, screenshot, description
 *  yapmaz     what the program does not do (said plainly, next to what it does)
 *  isletmeler the trades it is written for
 *  fis        the receipt's lines that differ by program (what other programs charge "per …", what they limit)
 *
 * @return array<string, array<string,mixed>>
 */
function vernuko_urunler(): array
{
    $urunler = [
        VERNUKO_RANDEVU => [
            'ad' => 'Vernuko Randevu',
            'kisa' => 'Randevu',
            'cipa' => 'randevu',
            'sayfa' => '/randevu/',
            'slogan' => ['Randevularınız', 'tek ekranda.'],
            'kime' => 'Kuaför, güzellik merkezi ve klinikler için',
            'ozet' => 'Randevu, müşteri kartı, paket seansları, kasa ve prim.',
            'kimler' => 'Kuaför, güzellik merkezi, klinik, psikolog, avukat, oto servis',
            'ozellikler' => [
                ['takvim', 'Günlük, haftalık ve aylık takvim'],
                ['katman', 'Paket ve seans takibi'],
                ['mesaj', 'Müşteriye randevu hatırlatması'],
                ['kart', 'Tahsilat, kapora ve kasa'],
                ['grafik', 'Personel primi ve raporlar'],
                ['kalkan', 'İnternetsiz çalışır, yedeği şifrelidir'],
            ],
            'ekran' => ['dosya' => 'randevu-gun', 'alt' => 'Vernuko Randevu, günün randevuları: saat, müşteri, hizmet, personel ve oda; sağda yaklaşan randevular.'],
            'tur' => [
                ['baslik' => 'Takvim ve yeni randevu', 'dosya' => 'randevu-hafta', 'alt' => 'Haftalık takvim ve yeni randevu paneli: müşteri, hizmet, personel, oda ve uygun saatler.',
                    'maddeler' => ['Gün, hafta ve ay görünümü; çakışan randevu denetlenir.', 'Yeni randevuda uygun saatler önerilir.', 'Tekrarlayan randevu ve bekleme listesi.', 'Personele, odaya ve hizmete göre süzülür.']],
                ['baslik' => 'Müşteri kartı', 'dosya' => 'randevu-musteri', 'alt' => 'Müşteriler ekranı: solda müşteri listesi, sağda seçilen müşterinin kartı ve randevu geçmişi.',
                    'maddeler' => ['Randevu geçmişi, paketler ve hesap hareketleri tek kartta.', 'Türkçe harflere duyarlı arama; aynı müşteri ikinci kez yazılırken uyarır.', 'Onam formları, şifreli fotoğraf ve belgeler.', 'KVKK için kişi bazında dışa aktarma ve anonimleştirme.']],
                ['baslik' => 'Kasa ve tahsilat', 'dosya' => 'randevu-kasa', 'alt' => 'Ödemeler ekranı: günün hareketleri, günlük kasa ve hediye kartları.',
                    'maddeler' => ['Tahsilat, kapora, iade ve günlük kasa.', 'Paket satışı ve seans takibi.', 'Hediye kartı ve kurumsal müşteri hesabı.', 'Personel primi tanımladığınız kurala göre hesaplanır.']],
            ],
            'yapmaz' => 'Fatura kesmez. Vernuko Randevu tahsilat kaydı tutar; e-Arşiv ve e-Fatura için fatura programınız ya da mali müşaviriniz gerekir.',
            'isletmeler' => ['Kuaför ve berber', 'Güzellik merkezi', 'Klinik ve muayenehane', 'Psikolog ve danışman', 'Avukat', 'Oto servis'],
            'fis' => ['komisyon' => 'Randevu başına komisyon', 'sinir' => 'Müşteri ve randevu sınırı'],
        ],
        'vernuko-stok' => [
            'ad' => 'Vernuko Stok',
            'kisa' => 'Stok',
            'cipa' => 'stok',
            'sayfa' => '/stok/',
            'slogan' => ['Stok ve satış', 'tek programda.'],
            'kime' => 'Dükkân, mağaza ve hırdavatlar için',
            'ozet' => 'Stok, satış, mal kabul, sayım ve cari hesap.',
            'kimler' => 'Hırdavat, kırtasiye, yedek parça, toptancı',
            'ozellikler' => [
                ['barkod', 'Barkod okutarak satış'],
                ['kutu', 'Stok takibi ve kritik seviye uyarısı'],
                ['kamyon', 'Alış ve tedarikçi kayıtları'],
                ['pano', 'Sayım ve sipariş önerisi'],
                ['kisiler', 'Veresiye ve kasa takibi'],
                ['kalkan', 'İnternetsiz çalışır, yedeği şifrelidir'],
            ],
            'ekran' => ['dosya' => 'stok-satis', 'alt' => 'Vernuko Stok, satış ekranı: barkod alanı, sepetteki ürün, müşteri, nakit, kart ve havale tutarları, toplam.'],
            'tur' => [
                ['baslik' => 'Satış, gün sonu ve iade', 'dosya' => 'stok-gun-sonu', 'alt' => 'Satış ekranının Bugün ve iade sekmesi: gün sonu toplamları (net satış, nakit, kart, veresiye) ve günün satışları.',
                    'maddeler' => ['Barkod okuyucuyla ya da elle; aynı ürün tekrar okutulunca adet artar.', 'Nakit, kart ve havale aynı satışta birlikte girilebilir.', 'Kayıtlı müşteride ödenmeyen kısım hesabına yazılır (veresiye).', 'Gün sonu: nakit, kart, havale ve veresiye ayrı; KDV oranına göre döküm.', 'Satış seçilip iade alınır; ürün stoğa döner.']],
                ['baslik' => 'Ürünler ve stok', 'dosya' => 'stok-urunler', 'alt' => 'Ürünler ve Stok ekranı: ürün listesi, stok adedi, kritik seviye ve ürün bilgileri.',
                    'maddeler' => ['Barkod, KDV oranı, raf ve kritik seviye.', 'Kritik seviyenin altına düşen ürünler işaretlenir.', 'Her ürünün stok hareketleri ayrı görünür.']],
                ['baslik' => 'Alış ve tedarikçi', 'dosya' => 'stok-alis', 'alt' => 'Alış ve Tedarikçiler ekranı: tedarikçi listesi ve mal kabul formu.',
                    'maddeler' => ['Mal kabul: fatura numarası ve tarihi, KDV hariç birim maliyet.', 'İsterseniz ürünün maliyeti bu faturaya göre güncellenir.', 'Tedarikçinin hesabı: hareketler, bakiye ve ödeme.']],
                ['baslik' => 'Sayım ve sipariş önerisi', 'dosya' => 'stok-sayim', 'alt' => 'Sayım ve Sipariş ekranı: ürün çeşidi, raftaki adet, maliyet ve satış değeri; altında sayım listesi.',
                    'maddeler' => ['Saydığınızı yazarsınız; yalnızca farklar, gerekçesiyle kaydedilir.', 'Sipariş önerisi tedarikçiye göre toplanır.', 'Stok değeri maliyet ve satış fiyatıyla görünür.']],
            ],
            'yapmaz' => 'Mali fiş kesmez. Perakende satışta fiş, yazar kasa POS\'tan (ÖKC) ya da e-Arşiv faturadan düzenlenir; Vernuko Stok\'un ÖKC bağlantısı ve e-Arşiv\'i yok. Programı nasıl kullanacağınızı mali müşavirinize danışın.',
            'isletmeler' => ['Hırdavat ve nalbur', 'Kırtasiye', 'Yedek parça', 'Mağaza', 'Toptancı'],
            'fis' => ['komisyon' => 'Satış başına komisyon', 'sinir' => 'Ürün ve cari sınırı'],
        ],
        'vernuko-teknik-servis' => [
            'ad' => 'Vernuko Teknik Servis',
            'kisa' => 'Teknik Servis',
            'cipa' => 'teknik-servis',
            'sayfa' => '/teknik-servis/',
            'slogan' => ['Her cihaz kabulden', 'teslime kayıtlı.'],
            'kime' => 'Telefon, bilgisayar ve elektronik servisleri için',
            'ozet' => 'Servis fişi, cihaz takibi, parça, fiyat onayı ve teslim.',
            'kimler' => 'Telefon, bilgisayar, beyaz eşya ve klima servisleri',
            'ozellikler' => [
                ['cihaz', 'Cihaz kabul ve servis fişi'],
                ['adimlar', 'Onarım durumu adım adım'],
                ['onay', 'Fiyat onayı, parça ve işçilik'],
                ['para', 'Kapora ve teslim tahsilatı'],
                ['yazici', 'Kabul belgesi ve teslim fişi yazdırma'],
                ['kalkan', 'İnternetsiz çalışır, yedeği şifrelidir'],
            ],
            'ekran' => ['dosya' => 'servis-fisler', 'alt' => 'Vernuko Teknik Servis, servis fişleri: solda açık fişler ve durumları, sağda seçilen fişin cihazı, arızası ve yapılan işlem.'],
            'tur' => [
                ['baslik' => 'Servis fişleri ve cihaz kabul', 'dosya' => 'servis-kabul', 'alt' => 'Servis Fişleri ekranı: solda açık fişler ve durumları, sağda cihaz kabul formu (müşteri, cihaz türü, marka, model, seri no, arıza, aksesuarlar, teslim sözü).',
                    'maddeler' => ['Her fişin durumu listede görünür: onay bekliyor, parça bekliyor, onarımda, hazır.', 'Fiş no, müşteri, telefon ya da seri numarasıyla aranır; teslim sözü geçen fiş "gecikti" diye işaretlenir.', 'Kabulde seri no ya da IMEI, aksesuarlar, cihazın görünür durumu ve müşterinin anlattığı arıza yazılır.', 'Cihaz şifresi yalnızca gerekiyorsa alınır; şifreli saklanır, teslimde silinir.', 'Kabul belgesi yazdırılır.']],
                ['baslik' => 'Parça, işçilik ve fiyat onayı', 'dosya' => 'servis-parca', 'alt' => 'Servis fişinin Parça ve işçilik sekmesi: kullanılan parçalar, işçilik ve toplam.',
                    'maddeler' => ['Kullanılan parça stoktan düşer.', 'Fiyat onayı kaydedilir: nasıl alındı, kim verdi, ne zaman.', 'Aynı cihaz 12 ay içinde yeniden gelirse fiş uyarır; garantili onarımda işçilik yazılmaz.']],
                ['baslik' => 'Kapora ve teslim', 'dosya' => 'servis-teslim', 'alt' => 'Servis fişinin Kapora ve teslim sekmesi: alınan kapora, kalan tutar ve teslim tahsilatı.',
                    'maddeler' => ['Kapora kasaya girer, teslimde toplamdan düşülür.', 'Teslimde nakit ve kart ayrı yazılır.', 'Servis fişi yazdırılır.', 'Mesajlar ayarlıysa cihaz hazır olunca müşteriye kendi SMS hesabınızdan haber gider.']],
            ],
            'yapmaz' => 'Fatura kesmez. Kabul belgesi ve servis fişi mali belge değildir; e-Arşiv ve e-Fatura için fatura programınız ya da mali müşaviriniz gerekir.',
            'isletmeler' => ['Telefon servisi', 'Bilgisayar servisi', 'Beyaz eşya servisi', 'Klima servisi', 'Elektronik tamircisi'],
            'fis' => ['komisyon' => 'Servis fişi başına komisyon', 'sinir' => 'Müşteri ve fiş sınırı'],
        ],
    ];
    return (array) apply_filters('vernuko_tema_urunler', $urunler);
}

/**
 * Where the programs run. "var": on sale now; "yakinda": being written, no date promised.
 * When a phone or Mac version is published, change its line here (or with the "vernuko_tema_platformlar" filter):
 * the home page, the questions and the download page follow.
 * @return list<array{ad:string, ayrinti:string, durum:string, simge:string}>
 */
function vernuko_platformlar(): array
{
    return (array) apply_filters('vernuko_tema_platformlar', [
        ['ad' => 'Windows', 'ayrinti' => 'Windows 10 ve 11', 'durum' => 'var', 'simge' => 'ekran'],
        ['ad' => 'iPhone ve iPad', 'ayrinti' => 'iOS', 'durum' => 'yakinda', 'simge' => 'tablet'],
        ['ad' => 'Android', 'ayrinti' => 'telefon ve tablet', 'durum' => 'yakinda', 'simge' => 'cihaz'],
        ['ad' => 'Mac', 'ayrinti' => 'macOS', 'durum' => 'yakinda', 'simge' => 'dizustu'],
    ]);
}

/** "iPhone ve iPad, Android ve Mac" — the platforms that are not out yet, as one phrase ('' when all are out). */
function vernuko_yakinda_metni(): string
{
    $adlar = array_values(array_map(static fn (array $p): string => $p['ad'], array_filter(vernuko_platformlar(), static fn (array $p): bool => $p['durum'] !== 'var')));
    if (!$adlar) {
        return '';
    }
    $son = array_pop($adlar);
    return $adlar ? implode(', ', $adlar) . ' ve ' . $son : $son;
}

/** "Vernuko Stok" as a lockup: the wordmark (alt "Vernuko") and the program's short name; read aloud as one name. */
function vernuko_urun_logosu(string $id): string
{
    $u = vernuko_urun($id);
    if ($u === null) {
        return '';
    }
    return '<span class="vk-urun-logo"><img src="' . esc_url(get_template_directory_uri() . '/assets/img/vernuko-yazi.svg') . '" alt="Vernuko" width="90" height="20"><span>' . esc_html($u['kisa']) . '</span></span>';
}

function vernuko_urun(string $id): ?array
{
    return vernuko_urunler()[$id] ?? null;
}

/** "satista" or "gelistiriliyor" — from what is on sale, so the site follows the shop without editing pages. */
function vernuko_urun_durumu(string $id): string
{
    if (vernuko_magaza_modu()) {
        $durum = 'gelistiriliyor';
        foreach (vernuko_magaza_urunler() as $u) {
            if ($u['tur'] === 'new' && $u['urun'] === $id) {
                $durum = 'satista';
                break;
            }
        }
        return (string) apply_filters('vernuko_urun_durumu', $durum, $id);
    }
    // Without the plugin there are no plans to read; Randevu, the program the site is about, still is on sale.
    $durum = $id === VERNUKO_RANDEVU && !class_exists('\Vernuko\License\Checkout') ? 'satista' : 'gelistiriliyor';
    if (class_exists('\Vernuko\License\Checkout')) {
        foreach (\Vernuko\License\Checkout::plans() as $p) {
            if ($p->kind === 'new' && $p->priceKurus > 0 && ($p->product ?? VERNUKO_RANDEVU) === $id) {
                $durum = 'satista';
                break;
            }
        }
    }
    return (string) apply_filters('vernuko_urun_durumu', $durum, $id);
}

function vernuko_urun_durum_metni(string $durum): string
{
    return $durum === 'satista' ? 'Satışta' : 'Geliştiriliyor';
}

/**
 * [vernuko_urunler] / vernuko/urunler — the family as one ledger: program, what it keeps, for whom, status.
 * $haric: leave one program out (its own page lists "the others").
 */
function vernuko_urunler_html(string $haric = ''): string
{
    $satirlar = '';
    foreach (vernuko_urunler() as $id => $u) {
        if ($id === $haric) {
            continue;
        }
        $satirlar .= '<li class="vk-aile__satir">'
            . '<a class="vk-aile__ad" href="' . esc_url(home_url($u['sayfa'])) . '">' . vernuko_urun_logosu((string) $id) . '</a>'
            . '<span class="vk-aile__ozet">' . esc_html((string) $u['ozet']) . '</span>'
            . '<span class="vk-aile__kimler">' . esc_html((string) $u['kimler']) . '</span>'
            . '</li>';
    }
    return $satirlar === '' ? '' : '<ul class="vk-aile">' . $satirlar . '</ul>';
}

/** vernuko/urunler — "the other programs" at the foot of a program page, as a full-width section. */
function vernuko_diger_programlar_html(string $haric = ''): string
{
    $liste = vernuko_urunler_html($haric);
    return $liste === '' ? '' : vernuko_bolum('vk-diger', '<div class="vk-ic"><h2>' . ($haric === '' ? 'Vernuko programları' : 'Diğer Vernuko programları') . '</h2>' . $liste . '</div>');
}

/**
 * vernuko/urun-satis — a program page's buying section (#satin-al). On sale: the download button and the price
 * receipt. Not yet: an honest note (no date is promised, no e-mail is collected).
 */
function vernuko_urun_satis_html(string $id): string
{
    $u = vernuko_urun($id);
    if ($u === null) {
        return '';
    }
    if (vernuko_urun_durumu($id) === 'satista') {
        $indir = shortcode_exists('vernuko_indir') ? do_shortcode('[vernuko_indir urun="' . esc_attr($id) . '"]') : '';
        return vernuko_bolum('vk-satis',
            '<div class="vk-ic vk-urun-satis">'
            . '<div class="vk-urun-satis__indir"><h2>Önce 30 gün deneyin</h2><p>Deneme sürümünde her şey açıktır ve kart bilgisi istenmez. Satın aldığınızda gelen anahtarı programa girersiniz; kayıtlarınız olduğu gibi kalır.</p>' . $indir
            . '<p class="vk-urun-satis__not">Kurulum dosyası üç program için aynıdır; hangisini kullanacağınızı kurulumda seçersiniz.</p></div>'
            . '<div class="vk-urun-satis__fis"><h2>' . esc_html($u['ad']) . ' fiyatı</h2>' . vernuko_fis_shortcode(['urun' => $id]) . '</div>'
            . '</div>', 'satin-al');
    }
    return vernuko_bolum('vk-satis',
        '<div class="vk-ic"><div class="vk-yakinda" role="note">'
        . '<p class="vk-yakinda__durum">' . esc_html($u['ad']) . ' henüz satışta değil</p>'
        . '<p>Satış başladığında fiyatı ve satın alma düğmesi burada görünür. Lisansı diğer programlarınkinden ayrıdır: her program kendi anahtarıyla çalışır.</p>'
        . '</div></div>', 'satin-al');
}
