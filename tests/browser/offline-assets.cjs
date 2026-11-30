const assert = require("node:assert/strict");
const { chromium } = require("playwright");

async function run() {
  const url = process.env.SR_BROWSER_URL || "http://localhost:5055";
  const origin = new URL(url).origin;
  const browser = await chromium.launch({ headless: true });
  try {
    const context = await browser.newContext({ serviceWorkers: "block" });
    const external = [];
    const errors = [];
    await context.route("**/*", async route => {
      const requestUrl = new URL(route.request().url());
      if (["http:", "https:"].includes(requestUrl.protocol) && requestUrl.origin !== origin) {
        external.push(requestUrl.href);
        return route.abort();
      }
      return route.continue();
    });
    const page = await context.newPage();
    page.on("pageerror", error => errors.push(error.message));
    await page.goto(url, { waitUntil: "load" });
    await page.locator("#loginForm").waitFor({ state: "visible" });
    const assets = await page.evaluate(async () => {
      await document.fonts.load("16px bootstrap-icons");
      return {
        version: window.bootstrap?.Modal?.VERSION,
        fontLoaded: [...document.fonts].some(f => f.family === "bootstrap-icons" && f.status === "loaded"),
        cssLoaded: [...document.styleSheets].some(s => s.href?.includes("/bootstrap-5.3.8/bootstrap.min.css") && s.cssRules.length > 0)
      };
    });
    assert.equal(assets.version, "5.3.8");
    assert.ok(assets.fontLoaded, "Local Bootstrap Icons font must load");
    assert.ok(assets.cssLoaded, "Local Bootstrap CSS must load");
    await page.evaluate(() => window.bootstrap.Modal.getOrCreateInstance(document.querySelector("#detailModal")).show());
    await page.locator("#detailModal").waitFor({ state: "visible" });
    await page.evaluate(() => window.bootstrap.Modal.getInstance(document.querySelector("#detailModal")).hide());
    await page.locator("#detailModal").waitFor({ state: "hidden" });
    assert.deepEqual(external, [], "UI attempted to reach external servers");
    assert.deepEqual(errors, [], "Unexpected browser JavaScript error");
    console.log("Offline UI assets: PASS (external HTTP(S) blocked)");
  } finally {
    await browser.close();
  }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
