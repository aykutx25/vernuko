// durum.html içindeki her görseli 1080×1920 PNG olarak bu klasöre yazar.
// Kullanım: node ciz.js   (Playwright ve Chromium kurulu olmalı)
const { chromium } = require("playwright");
const path = require("path");

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1080, height: 1920 }, deviceScaleFactor: 1 });
  await page.goto("file://" + path.join(__dirname, "durum.html"));
  await page.evaluate(() => document.fonts.ready);

  const sorunlar = await page.evaluate(() => {
    const out = [];
    if (!document.fonts.check('800 40px "Schibsted Grotesk"')) out.push("yazı tipi yüklenmedi");
    for (const img of document.images) {
      if (!img.complete || img.naturalWidth === 0) out.push("resim yüklenmedi: " + img.getAttribute("src"));
    }
    for (const d of document.querySelectorAll(".durum")) {
      const kutu = d.getBoundingClientRect();
      // İçerik, üstteki ve alttaki boşluğa (WhatsApp'ın adı ve yanıt kutusu) taşmamalı.
      for (const el of d.querySelectorAll(":scope > *")) {
        const r = el.getBoundingClientRect();
        if (r.top - kutu.top < 210 - 1) out.push(`${d.id}: ${el.className || el.tagName} üste taşıyor (${Math.round(r.top - kutu.top)})`);
        if (r.bottom - kutu.top > 1920 - 250 + 1) out.push(`${d.id}: ${el.className || el.tagName} alta taşıyor (${Math.round(r.bottom - kutu.top)})`);
      }
      // Yazılar sağ kenar boşluğuna taşmamalı (ekran görüntüsü bilerek taşar, o bir yazı değil).
      for (const el of d.querySelectorAll("h1, p, li span, .fiyat b, .fiyat small, .marka em, .deneme")) {
        const r = el.getBoundingClientRect();
        if (r.right - kutu.left > 1080 - 80 + 1) out.push(`${d.id}: "${el.textContent.trim().slice(0, 30)}" sağa taşıyor (${Math.round(r.right - kutu.left)})`);
      }
    }
    return out;
  });

  for (const el of await page.$$(".durum")) {
    const id = await el.getAttribute("id");
    await el.screenshot({ path: path.join(__dirname, id + ".png") });
    console.log(id + ".png");
  }
  await browser.close();

  if (sorunlar.length) {
    console.error("SORUN:\n" + sorunlar.join("\n"));
    process.exit(1);
  }
})();
