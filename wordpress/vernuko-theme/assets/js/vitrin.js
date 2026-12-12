/* The home page's program showcase: the three program names switch the panel below them.
   Without this script all three panels are on the page, one under the other, and the names are links to them. */
(function () {
	'use strict';

	document.querySelectorAll('[data-vk-secim]').forEach(function (secim) {
		var kok = secim.closest('.vk-vitrin');
		if (!kok) { return; }
		var dugmeler = Array.prototype.slice.call(secim.querySelectorAll('[data-vk-sec]'));
		var paneller = Array.prototype.slice.call(kok.querySelectorAll('[data-vk-panel]'));
		if (dugmeler.length < 2 || dugmeler.length !== paneller.length) { return; }

		secim.setAttribute('role', 'tablist');
		dugmeler.forEach(function (d, i) {
			d.setAttribute('role', 'tab');
			d.id = 'vk-sec-' + d.dataset.vkSec;
			d.setAttribute('aria-controls', paneller[i].id);
			paneller[i].setAttribute('role', 'tabpanel');
			paneller[i].setAttribute('aria-labelledby', d.id);
		});

		function goster(i, odak) {
			dugmeler.forEach(function (d, n) {
				var secili = n === i;
				d.setAttribute('aria-selected', secili ? 'true' : 'false');
				d.tabIndex = secili ? 0 : -1;
				paneller[n].hidden = !secili;
			});
			if (odak) { dugmeler[i].focus(); }
		}

		function sira(ad) {
			for (var n = 0; n < dugmeler.length; n++) {
				if (dugmeler[n].dataset.vkSec === ad) { return n; }
			}
			return -1;
		}

		dugmeler.forEach(function (d, i) {
			d.addEventListener('click', function (e) {
				e.preventDefault();
				goster(i, false);
				if (window.history && window.history.replaceState) {
					window.history.replaceState(null, '', '#' + d.dataset.vkSec);
				}
			});
			d.addEventListener('keydown', function (e) {
				var yon = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0;
				if (e.key === 'Home') { e.preventDefault(); goster(0, true); return; }
				if (e.key === 'End') { e.preventDefault(); goster(dugmeler.length - 1, true); return; }
				if (!yon) { return; }
				e.preventDefault();
				goster((i + yon + dugmeler.length) % dugmeler.length, true);
			});
		});

		// A link such as /#stok (from an advert or the menu) opens that program.
		function adresten() {
			var i = sira(window.location.hash.replace('#', ''));
			if (i >= 0) { goster(i, false); }
			return i >= 0;
		}
		kok.classList.add('is-secmeli');
		if (!adresten()) { goster(0, false); }
		window.addEventListener('hashchange', adresten);
	});

	// A screenshot wider than its box scrolls sideways: let the keyboard reach it too.
	function kaydirilanlar() {
		document.querySelectorAll('[data-vk-kaydir]').forEach(function (k) {
			if (k.scrollWidth > k.clientWidth + 1) {
				k.tabIndex = 0;
				k.setAttribute('role', 'group');
				var img = k.querySelector('img');
				k.setAttribute('aria-label', (img && img.alt ? img.alt + ' ' : '') + 'Yana kaydırılabilir.');
			} else {
				k.removeAttribute('tabindex');
				k.removeAttribute('role');
				k.removeAttribute('aria-label');
			}
		});
	}
	kaydirilanlar();
	window.addEventListener('resize', kaydirilanlar);
})();
