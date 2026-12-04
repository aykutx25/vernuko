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
    for (const d of document.querySelectorAll(".durum")) {
      const kutu = d.getBoundingClientRect();
      // İçerik, alttaki boşluğa (WhatsApp'ın yanıt kutusu) ve sağ kenara taşmamalı; şimdi çizgisi bilerek taşar.
      for (const el of d.querySelectorAll(":scope > *")) {
        const r = el.getBoundingClientRect();
        if (r.bottom - kutu.top > 1920 - 250 + 1) out.push(`${d.id}: ${el.className || el.tagName} alta taşıyor (${Math.round(r.bottom - kutu.top)})`);
      }
      for (const el of d.querySelectorAll("h1, p, li, b, small, dt, dd, span")) {
        if (el.scrollWidth > el.clientWidth + 1 && getComputedStyle(el).display !== "inline") out.push(`${d.id}: "${el.textContent.trim().slice(0, 30)}" sığmıyor`);
        const r = el.getBoundingClientRect();
        if (r.right - kutu.left > 1080 - 80 + 1) out.push(`${d.id}: "${el.textContent.trim().slice(0, 30)}" sağa taşıyor`);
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
