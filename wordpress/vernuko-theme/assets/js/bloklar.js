/* Editor side of the theme's server-rendered blocks: a live preview and, where it applies, a program picker.
   Nothing is saved but the block comment and its attributes. */
(function (blocks, element, ServerSideRender, blockEditor, components) {
	'use strict';
	var el = element.createElement;
	var programlar = [
		{ label: 'Vernuko Randevu', value: 'vernuko-desktop' },
		{ label: 'Vernuko Stok', value: 'vernuko-stok' },
		{ label: 'Vernuko Teknik Servis', value: 'vernuko-teknik-servis' }
	];
	function blok(name, title, icon, alan, secenekler, etiket) {
		var attributes = {};
		if (alan) {
			attributes[alan] = { type: 'string', default: secenekler === null ? '' : secenekler[0].value };
		}
		blocks.registerBlockType(name, {
			apiVersion: 3,
			title: title,
			icon: icon,
			category: 'widgets',
			attributes: attributes,
			edit: function (props) {
				var ayar = null;
				if (alan) {
					var options = secenekler === null ? [{ label: 'Hepsi', value: '' }].concat(programlar) : secenekler;
					var degistir = {};
					ayar = el(blockEditor.InspectorControls, null,
						el(components.PanelBody, { title: 'Vernuko' },
							el(components.SelectControl, {
								label: etiket,
								value: props.attributes[alan],
								options: options,
								onChange: function (v) { degistir[alan] = v; props.setAttributes(degistir); }
							})));
				}
				return el(element.Fragment, null, ayar,
					el('div', blockEditor.useBlockProps(), el(ServerSideRender, { block: name, attributes: props.attributes })));
			},
			save: function () { return null; }
		});
	}

	blok('vernuko/fis', 'Vernuko fiyat fişi', 'money-alt', 'urun', programlar, 'Program');
	blok('vernuko/urunler', 'Vernuko programları', 'screenoptions', 'haric', null, 'Listede gösterme');
	blok('vernuko/urun-satis', 'Vernuko program satışı', 'cart', 'urun', programlar, 'Program');
	blok('vernuko/urun-logo', 'Vernuko program logosu', 'awards', 'urun', programlar, 'Program');
	blok('vernuko/vitrin', 'Vernuko ana sayfa vitrini', 'desktop', null);
	blok('vernuko/urun-ust', 'Vernuko program sayfası üst bölümü', 'desktop', 'urun', programlar, 'Program');
	blok('vernuko/urun-tur', 'Vernuko program ekranları', 'format-gallery', 'urun', programlar, 'Program');
	blok('vernuko/urun-notlar', 'Vernuko program notları', 'editor-ul', 'urun', programlar, 'Program');
	blok('vernuko/platformlar', 'Vernuko: hangi cihazlarda çalışır', 'smartphone', null);
	blok('vernuko/kayit', 'Vernuko: kayıtlar nerede durur', 'database', null);
	blok('vernuko/isletmeler', 'Vernuko: işletmeniz hangisi', 'store', null);
	blok('vernuko/fiyat-listesi', 'Vernuko fiyat listesi', 'money-alt', null);
})(window.wp.blocks, window.wp.element, window.wp.serverSideRender, window.wp.blockEditor, window.wp.components);
