const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const root = path.resolve(__dirname, "..");
const read = p => fs.readFileSync(path.join(root, "assets", p), "utf8");

test("all changed UI scripts parse without a browser", () => {
  for (const file of ["app.js", "invoice-tax.js", "bank-reconciliation.js", "material-masters.js"])
    assert.doesNotThrow(() => new vm.Script(read(file)), file);
});

test("tax filters do not silently merge with all-time adjustments", () => {
  const source = read("invoice-tax.js");
  assert.match(source, /Filtered invoice totals/);
  assert.match(source, /All-time adjustments and TDS withholding/);
  assert.match(source, /do not subtract them from filtered invoice totals/);
  assert.match(source, /escape\(fromDate\|\|"Any"\)/);
});

test("transfers preview both book balances and preserve server authority", () => {
  const source = read("app.js");
  assert.match(source, /id="transferPreview"/);
  assert.match(source, /Math\.round\(account\.balance\*100\)-cents/);
  assert.match(source, /Math\.round\(destination\.balance\*100\)\+cents/);
  assert.match(source, /server rechecks current funds/);
  assert.match(source, /Payment and funding status/);
});

test("bank reconciliation has sequenced UX and legacy UOM restriction help", () => {
  assert.match(read("bank-reconciliation.js"), /Reconciliation workflow/);
  assert.match(read("bank-reconciliation.js"), /4\. Record closing/);
  assert.match(read("material-masters.js"), /Base unit cannot be changed after stock has been posted/);
});


test("ledger toolbar escapes party names before inserting HTML", () => {
  const source = read("app.js");
  for (const party of ["Customer", "Supplier"]) {
    assert.ok(source.includes('e(state.ledger' + party + 'Name)+" ·'), party);
    assert.ok(!source.includes('state.ledger' + party + 'Name+" ·'), party);
  }
});
