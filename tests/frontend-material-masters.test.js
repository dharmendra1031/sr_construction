const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const root = path.resolve(__dirname, "..");
const context = vm.createContext({ window: {} });
vm.runInContext(fs.readFileSync(path.join(root, "assets/data.js"), "utf8"), context);
vm.runInContext(fs.readFileSync(path.join(root, "assets/api-contract.js"), "utf8"), context);
const contract = context.window.SR_API_CONTRACT;

test("material catalogs are served by existing API client and frontend", () => {
  assert.equal(contract.routes.classifications, "/api/material-catalog/classifications");
  assert.equal(contract.routes.units, "/api/material-catalog/units");
  const html = fs.readFileSync(path.join(root, "index.html"), "utf8");
  assert.ok(html.indexOf("assets/api-client.js") < html.indexOf("assets/material-masters.js"));
  assert.ok(html.indexOf("assets/material-masters.js") < html.indexOf("assets/app.js"));
  assert.doesNotThrow(() => new vm.Script(
    fs.readFileSync(path.join(root, "assets/material-masters.js"), "utf8")));
});

test("material requests retain legacy strings and include controlled numeric keys", () => {
  const request = contract.createRequest("items", {
    code: "MAT-3", name: "OPC", category: "Cement", unit: "BAG",
    categoryId: "13", unitId: "7", rate: "350", min: "5"
  });
  assert.equal(request.classificationId, 13);
  assert.equal(request.unitId, 7);
  assert.equal(request.category, "Cement");
  assert.equal(request.unit, "BAG");
  const legacy = contract.createRequest("items", {
    code: "OLD", name: "Old", category: "Steel", unit: "MT", rate: 1, min: 0
  });
  assert.equal(legacy.classificationId, undefined);
  assert.equal(legacy.unitId, undefined);
  const row = contract.mapList("items", { items: [{
    id: 3, code: "MAT-3", name: "OPC", category: "Cement", unit: "BAG",
    standardRate: 350, reorderLevel: 5, isActive: true,
    classificationId: 13, unitId: 7
  }], total: 1, page: 1, pageSize: 20 }).items[0];
  assert.equal(row.categoryId, 13);
  assert.equal(row.unitId, 7);
});

test("inactive classification editor retains its parent and avoids broken empty dropdown", () => {
  const source = fs.readFileSync(path.join(root, "assets/material-masters.js"), "utf8");
  assert.match(source, /item\.isActive \|\| item\.id === row\?\.parentId/);
  assert.match(source, /const editingType = currentType/);
  assert.match(source, /const availableCategories = allClasses\.some/);
});
