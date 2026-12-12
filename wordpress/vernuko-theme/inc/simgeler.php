<?php
/**
 * Çizgi simgeler (24×24, tek çizgi kalınlığı). WhatsApp tanıtım görsellerindekilerle aynıdır
 * (marketing/whatsapp-durum/durum.html); sitede satır içi SVG olarak basılır, dışarıdan dosya yüklenmez.
 *
 * SPDX-License-Identifier: AGPL-3.0-only
 */

defined('ABSPATH') || exit;

/** @return array<string,string> name => the shapes inside a 0 0 24 24 viewBox */
function vernuko_simgeler(): array
{
    return [
        'takvim' => '<rect x="3.5" y="5" width="17" height="15.5" rx="2.5"/><path d="M3.5 10.2h17M8 3v4M16 3v4"/>',
        'katman' => '<path d="M12 3.5 3.5 8l8.5 4.5L20.5 8 12 3.5Z"/><path d="m3.5 12.2 8.5 4.5 8.5-4.5"/><path d="m3.5 16.4 8.5 4.5 8.5-4.5"/>',
        'mesaj' => '<path d="M4 5h16v11.5h-9.5L6 20v-3.5H4V5Z"/><path d="M8 9.3h8M8 12.6h5"/>',
        'kart' => '<rect x="3" y="5.5" width="18" height="13" rx="2.5"/><path d="M3 10.2h18M7 14.6h4"/>',
        'grafik' => '<path d="M4 4v16h16"/><path d="M8.5 16v-4.5M12.5 16V8M16.5 16v-6"/>',
        'kalkan' => '<path d="M12 3.2 5 5.8v5.6c0 4.3 2.8 7.6 7 9.4 4.2-1.8 7-5.1 7-9.4V5.8l-7-2.6Z"/><path d="m8.8 12 2.3 2.3 4.2-4.6"/>',
        'barkod' => '<path d="M4 6v12M7.2 6v12M10.4 6v8.5M13.6 6v8.5M16.8 6v12M20 6v12"/><path d="M10.4 17.9v.1M13.6 17.9v.1"/>',
        'kutu' => '<path d="M12 3.2 4 7.3v9.4l8 4.1 8-4.1V7.3l-8-4.1Z"/><path d="m4 7.3 8 4.1 8-4.1M12 11.4v9.4"/>',
        'kamyon' => '<path d="M2.5 6.5h11V16h-11zM13.5 9.5h4.2l3.8 3.6V16h-8"/><circle cx="6.7" cy="18.6" r="1.7"/><circle cx="17.1" cy="18.6" r="1.7"/>',
        'pano' => '<rect x="5" y="4.8" width="14" height="16.2" rx="2.2"/><path d="M9.2 4.8V3h5.6v1.8M8.6 10.6l1.4 1.4 2.4-2.6M8.6 15.6l1.4 1.4 2.4-2.6M14.6 11.2H16M14.6 16.2H16"/>',
        'kisiler' => '<circle cx="9" cy="8.4" r="3.3"/><path d="M3 20c.5-3.6 2.8-5.4 6-5.4s5.5 1.8 6 5.4"/><path d="M15.6 5.3a3.3 3.3 0 0 1 0 6.2M17.8 14.9c1.8.7 2.9 2.4 3.2 5.1"/>',
        'cihaz' => '<rect x="6.5" y="2.8" width="11" height="18.4" rx="2.4"/><path d="M10.8 17.8h2.4"/>',
        'adimlar' => '<path d="m3.5 6.3 1.6 1.6 2.8-3M3.5 12.3l1.6 1.6 2.8-3M3.5 18.3l1.6 1.6 2.8-3"/><path d="M11.5 6.5h9M11.5 12.5h9M11.5 18.5h9"/>',
        'onay' => '<circle cx="12" cy="12" r="8.8"/><path d="m8.2 12.3 2.6 2.6 5-5.4"/>',
        'para' => '<rect x="2.8" y="6.3" width="18.4" height="11.4" rx="2.2"/><circle cx="12" cy="12" r="2.6"/><path d="M6.3 10.2v3.6M17.7 10.2v3.6"/>',
        'yazici' => '<path d="M7 8.8V3.5h10v5.3"/><path d="M7 17.2H5.2a1.7 1.7 0 0 1-1.7-1.7v-5a1.7 1.7 0 0 1 1.7-1.7h13.6a1.7 1.7 0 0 1 1.7 1.7v5a1.7 1.7 0 0 1-1.7 1.7H17"/><path d="M7 13.6h10v6.9H7z"/>',
        'ekran' => '<rect x="2.8" y="4" width="18.4" height="12.4" rx="1.8"/><path d="M8.5 20.2h7M12 16.4v3.8"/>',
        'tablet' => '<rect x="4.5" y="2.8" width="15" height="18.4" rx="2.2"/><path d="M10.8 17.9h2.4"/>',
        'dizustu' => '<path d="M5 5.2h14a1 1 0 0 1 1 1v9.3H4V6.2a1 1 0 0 1 1-1Z"/><path d="M2.2 18.8h19.6"/>',
        'ag' => '<rect x="3" y="3.5" width="7.5" height="5.5" rx="1.2"/><rect x="13.5" y="3.5" width="7.5" height="5.5" rx="1.2"/><rect x="8.25" y="15" width="7.5" height="5.5" rx="1.2"/><path d="M6.75 9v3h10.5V9M12 12v3"/>',
    ];
}

/** A decorative icon next to a text that says the same; hidden from screen readers. */
function vernuko_simge(string $ad): string
{
    $s = vernuko_simgeler()[$ad] ?? '';
    return $s === '' ? '' : '<svg class="vk-simge" viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">' . $s . '</svg>';
}
