const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const root = path.resolve(__dirname, "..");
const read = file => fs.readFileSync(path.join(root, file), "utf8");

test("UI resources are local and vendored", () => {
  const html = read("index.html");
  const sources = [...html.matchAll(/<(?:link|script|img)\b[^>]*\b(?:src|href)="([^"]+)"/gi)].map(m => m[1]);
  assert.ok(sources.length > 3);
  for (const source of sources) {
    assert.doesNotMatch(source, /^(?:https?:)?\/\//i);
    assert.ok(fs.existsSync(path.join(root, source.split("?")[0])), source);
  }
  const dir = "assets/vendor/bootstrap-icons-1.13.1/";
  assert.match(read(dir + "bootstrap-icons.min.css"), /Bootstrap Icons v1\.13\.1/);
  for (const ext of ["woff2", "woff"]) {
    const font = fs.readFileSync(path.join(root, dir, "fonts/bootstrap-icons." + ext));
    assert.equal(font.subarray(0, 4).toString(), ext === "woff2" ? "wOF2" : "wOFF");
  }
  assert.match(read("assets/vendor/bootstrap-5.3.8/bootstrap.min.css"), /Bootstrap\s+v5\.3\.8/);
  assert.match(read("assets/vendor/bootstrap-5.3.8/bootstrap.bundle.min.js"), /Bootstrap v5\.3\.8/);
});
