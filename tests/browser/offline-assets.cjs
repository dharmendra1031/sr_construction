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
    // Verify the common keyboard handler before authentication (including invalid
    // fields, dynamically added controls and quantity inputs).
    const email = page.locator("#loginEmail");
    const password = page.locator("#loginPassword");
    await email.fill("keyboard@example.test");
    await email.press("Enter");
    assert.equal(await password.evaluate(node => node === document.activeElement), true);
    await password.press("ArrowUp");
    assert.equal(await email.evaluate(node => node === document.activeElement), true,
      "Arrow Up must move back even from an empty required field");
    await email.press("ArrowUp");
    assert.equal(await email.evaluate(node => node === document.activeElement), true);
    await email.press("ArrowDown");
    assert.equal(await password.evaluate(node => node === document.activeElement), true);
    await password.fill("keyboard-test-password");
    await password.press("Enter");
    assert.equal(await page.locator("#loginButton").evaluate(node=>node===document.activeElement),true);
    await password.fill("");
    await page.evaluate(() => {
      const form = document.createElement("form");
      form.id = "keyboardFixture";
      form.innerHTML = '<input id="kbPrevious"><input type="hidden"><input disabled><input readonly><input hidden><select id="kbMaterial"><option value="1">Cement</option><option value="2">Steel</option></select><input id="kbQty" type="number" value="5"><textarea id="kbNotes">Line one\nLine two</textarea><button type="submit">Save</button>'.replace("Line one\nLine two","Line one&#10;Line two");
      document.body.appendChild(form);
    });
    const qty = page.locator("#kbQty"), material = page.locator("#kbMaterial");
    await material.selectOption("2");
    await qty.press("ArrowUp");
    assert.equal(await material.evaluate(node => node === document.activeElement), true);
    assert.equal(await qty.inputValue(), "5", "Arrow Up must not increment issue quantity");
    await material.press("ArrowUp");
    assert.equal(await page.locator("#kbPrevious").evaluate(node => node === document.activeElement), true,
      "Hidden, readonly and disabled fields must be skipped");
    assert.equal(await material.inputValue(), "2", "Arrow Up must not change selected material");
    await material.press("ArrowDown");
    assert.equal(await qty.evaluate(node=>node===document.activeElement),true);
    assert.equal(await material.inputValue(),"2","Arrow Down must not change selected material");
    await qty.press("ArrowDown");
    assert.equal(await page.locator("#kbNotes").evaluate(node=>node===document.activeElement),true);
    assert.equal(await qty.inputValue(),"5","Arrow Down must not decrement quantity");
    await page.locator("#kbNotes").press("ArrowUp");
    assert.equal(await page.locator("#kbNotes").evaluate(node => node === document.activeElement), true,
      "Multiline text retains native cursor navigation");
    await page.evaluate(() => {
      const form=document.querySelector("#keyboardFixture");
      form.dataset.submissions="0";
      form.addEventListener("submit",event=>{event.preventDefault();form.dataset.submissions=String(Number(form.dataset.submissions)+1);});
    });
    await page.locator("#kbNotes").press("Enter");
    const save=page.locator("#keyboardFixture button[type=submit]");
    assert.equal(await save.evaluate(node=>node===document.activeElement),true);
    assert.equal(await page.locator("#keyboardFixture").getAttribute("data-submissions"),"0","Final field must not submit");
    await save.press("ArrowUp");
    assert.equal(await page.locator("#kbNotes").evaluate(node=>node===document.activeElement),true);
    await page.locator("#kbNotes").press("Enter");
    await save.press("Enter");
    assert.equal(await page.locator("#keyboardFixture").getAttribute("data-submissions"),"1");
    await page.locator("#keyboardFixture").evaluate(node => node.remove());
    await email.fill("");
    console.log("Common Enter and Arrow Up/Down, deliberate Save: PASS");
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
    // Bootstrap ignores hide() while the show animation is still transitioning.
    await page.evaluate(() => new Promise(resolve => {
      const modal = document.querySelector("#detailModal");
      modal.addEventListener("shown.bs.modal", () => resolve(), { once: true });
      window.bootstrap.Modal.getOrCreateInstance(modal).show();
    }));
    await page.locator("#detailModal").waitFor({ state: "visible" });
    await page.evaluate(() => new Promise(resolve => {
      const modal = document.querySelector("#detailModal");
      modal.addEventListener("hidden.bs.modal", () => resolve(), { once: true });
      window.bootstrap.Modal.getInstance(modal).hide();
    }));
    await page.locator("#detailModal").waitFor({ state: "hidden" });
    assert.deepEqual(external, [], "UI attempted to reach external servers");
    assert.deepEqual(errors, [], "Unexpected browser JavaScript error");
    console.log("Offline UI assets: PASS (external HTTP(S) blocked)");
  } finally {
    await browser.close();
  }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
