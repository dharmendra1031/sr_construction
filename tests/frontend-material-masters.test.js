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
  assert.match(source, /const availableCategories = allClasses\.filter/);
});

function selectStub() {
  const handlers = {};
  return {
    isConnected: true,
    disabled: true,
    value: "",
    addEventListener(name, fn) { handlers[name] = fn; },
    change(value) { this.value = String(value); handlers.change(); },
    set innerHTML(html) {
      this.html = html;
      this.value = html.match(/<option value="([^"]+)" selected>/)?.[1] || "";
    },
    get innerHTML() { return this.html; }
  };
}

async function prepareMaterialForm(classes, units, row = null, canManage = true) {
  const categoryId = selectStub(), unitId = selectStub();
  const submit = { disabled: true }, inserted = [];
  const controls = { categoryId, unitId, category: { value: "" }, unit: { value: "" } };
  const fields = {
    querySelector: selector => selector === "#field_categoryId" ? categoryId : null,
    insertAdjacentHTML: (position, html) => inserted.push(html)
  };
  const form = {
    querySelector: selector => selector === "#recordFormFields" ? fields : submit,
    elements: { namedItem: name => controls[name] }
  };
  const calls = [];
  const ctx = vm.createContext({
    window: { SR_API: { list: async (screen, params) => {
      calls.push(screen);
      const rows = screen === "classifications" ? classes : units;
      return { items: rows, total: rows.length };
    }}},
    document: { getElementById: id => ({ classList: { contains: cls => cls === "show" } }) },
    location: { hash: "#items" }
  });
  vm.runInContext(fs.readFileSync(path.join(root, "assets/material-masters.js"), "utf8"), ctx);
  await ctx.window.SR_MATERIAL_MASTERS.prepareForm(form, row, canManage);
  return { ...controls, submit, inserted, calls };
}

const classifications = [
  {id:1,code:"GRP-A",name:"Civil",level:"Group",isActive:true},
  {id:2,code:"SUB-A",name:"Binding",level:"Subgroup",parentId:1,isActive:true},
  {id:3,code:"CAT-A",name:"Cement",level:"Category",parentId:2,isActive:true},
  {id:4,code:"GRP-B",name:"Finishing",level:"Group",isActive:true},
  {id:5,code:"SUB-B",name:"Mortar",level:"Subgroup",parentId:4,isActive:true},
  {id:6,code:"CAT-B",name:"Cement",level:"Category",parentId:5,isActive:true},
  {id:7,code:"GRP-C",name:"Inactive group",level:"Group",isActive:false},
  {id:8,code:"SUB-C",name:"Under inactive group",level:"Subgroup",parentId:7,isActive:true},
  {id:9,code:"CAT-C",name:"Hidden because ancestor inactive",level:"Category",parentId:8,isActive:true},
  {id:10,code:"SUB-D",name:"Inactive subgroup",level:"Subgroup",parentId:1,isActive:false},
  {id:11,code:"CAT-D",name:"Hidden because parent inactive",level:"Category",parentId:10,isActive:true},
  {id:12,code:"CAT-E",name:"Inactive category",level:"Category",parentId:2,isActive:false},
  {id:13,code:"CAT-F",name:"Orphan category",level:"Category",parentId:999,isActive:true}
];
const units = [
  {id:20,code:"001",name:"Bag",symbol:"bag",isActive:true},
  {id:21,code:"MT",name:"Tonne",symbol:"t",isActive:true},
  {id:22,code:"OFF",name:"Inactive unit",symbol:"off",isActive:false}
];

test("material entry loads one direct category and unit selector with active parent paths", async () => {
  const form = await prepareMaterialForm(classifications, units);
  assert.equal(form.calls.sort().join(","), "classifications,units");
  assert.match(form.categoryId.html, /Civil \/ Binding \/ CAT-A · Cement/);
  assert.match(form.categoryId.html, /Finishing \/ Mortar \/ CAT-B · Cement/);
  assert.deepEqual([...form.categoryId.html.matchAll(/<option value="(\d+)"/g)].map(x=>Number(x[1])),[3,6]);
  assert.deepEqual([...form.unitId.html.matchAll(/<option value="(\d+)"/g)].map(x=>Number(x[1])),[20,21]);
  assert.equal(form.submit.disabled,false);
  form.categoryId.change(6);
  form.unitId.change(20);
  const request = contract.createRequest("items", {
    name:"Cement", category: form.category.value, unit: form.unit.value,
    categoryId: form.categoryId.value, unitId: form.unitId.value, rate:0, min:0
  });
  assert.equal(request.classificationId,6);
  assert.equal(request.category,"Cement");
  assert.equal(request.unitId,20);
  assert.equal(request.unit,"bag");
});

test("material edits retain category ID and historical unit text; unmapped legacy materials remain identified", async () => {
  const form = await prepareMaterialForm(classifications, units, { categoryId:3, unitId:20, category:"Cement", unit:"Bag" });
  assert.equal(form.categoryId.value,"3");
  assert.equal(form.unitId.value,"20");
  assert.equal(form.category.value,"Cement");
  assert.equal(form.unit.value,"Bag");
  assert.match(form.inserted.join(""), /Base unit cannot be changed/);
  form.unitId.change(21);
  assert.equal(form.unit.value,"MT");
  form.unitId.change(20);
  assert.equal(form.unit.value,"Bag");
  const legacy = await prepareMaterialForm(classifications,units,{category:"Legacy cement",unit:"MT"});
  assert.equal(legacy.categoryId.value,"");
  assert.equal(legacy.unitId.value,"");
  assert.match(legacy.inserted.join(""), /Legacy material: Legacy cement \/ MT/);
});

test("missing active hierarchy leaves save disabled and correct setup link", async () => {
  const form = await prepareMaterialForm(classifications.filter(x=>x.level!=="Category"), units);
  assert.equal(form.submit.disabled,true);
  assert.match(form.inserted.join(""), /href="#materialCategories"/);
  const noSetup = await prepareMaterialForm([], [], null, false);
  assert.equal(noSetup.submit.disabled,true);
  assert.match(noSetup.inserted.join(""), /Ask an Admin or Project Manager to set up: Group, Unit/);
  assert.doesNotMatch(noSetup.inserted.join(""), /<a /);
});
