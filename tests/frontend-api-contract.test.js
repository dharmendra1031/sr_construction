const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const root = path.resolve(__dirname, "..");
const context = vm.createContext({ window: {} });
vm.runInContext(fs.readFileSync(path.join(root, "assets/data.js"), "utf8"), context);
vm.runInContext(fs.readFileSync(path.join(root, "assets/api-contract.js"), "utf8"), context);

const screens = context.window.SR_DATA.screens;
const contract = context.window.SR_API_CONTRACT;
const keys = ["projects", "sites", "items", "suppliers"];

for (const screen of keys) {
  test(`${screen}: mapped API data has every frontend table column`, () => {
    const apiSample = {
      id: 19,
      code: "TEST-019",
      name: "Concrete",
      clientName: "Client",
      location: "Kanpur",
      managerName: "Manager",
      progressPercentage: 20,
      contractValue: 12000,
      projectId: 4,
      projectName: "Tower A",
      supervisorName: "Site Supervisor",
      workStage: "Foundation",
      category: "Civil",
      unit: "Bag",
      standardRate: 410,
      reorderLevel: 50,
      contactName: "Vendor Contact",
      phone: "9999999999",
      city: "Kanpur",
      outstandingBalance: null,
      isActive: true
    };

    const result = contract.mapList(screen, {
      items: [apiSample], total: 1, page: 1, pageSize: 20
    });
    assert.equal(result.total, 1);
    assert.equal(result.items[0].id, 19);
    for (const column of screens[screen].columns) {
      assert.ok(Object.hasOwn(result.items[0], column.key),
        `${screen} missing ${column.key}`);
    }
    assert.equal(result.items[0].status, "Active");
  });
}

test("projects: writes use API property names", () => {
  const request = contract.createRequest("projects", {
    code: "PRJ-01", name: "Tower A", customerId: "19", location: "Kanpur",
    manager: "Supervisor", budget: "120000", progress: "25"
  });

  assert.equal(request.customerId, 19);
  assert.ok(!Object.hasOwn(request, "clientName"));
  assert.equal(request.managerName, "Supervisor");
  assert.equal(request.contractValue, 120000);
  assert.equal(request.progressPercentage, 25);
  assert.ok(!Object.hasOwn(request, "budget"));
});

test("sites: writes use numeric foreign keys, never project names", () => {
  const request = contract.createRequest("sites", {
    projectId: "7", code: "SITE-1", site: "North Wing",
    location: "Kanpur", supervisor: "Manager", stage: "Masonry"
  });

  assert.equal(request.projectId, 7);
  assert.equal(request.name, "North Wing");
  assert.equal(request.workStage, "Masonry");
  assert.ok(!Object.hasOwn(request, "project"));
});

test("items: material identity never submits rate or reorder level", () => {
  const request = contract.createRequest("items", {
    code: "MAT-1", name: "Cement", category: "Civil",
    unit: "Bag", rate: "415.50", min: "40"
  });

  assert.ok(!Object.hasOwn(request, "standardRate"));
  assert.ok(!Object.hasOwn(request, "reorderLevel"));
  assert.ok(!screens.items.columns.some(c => ["rate","min"].includes(c.key)));
  assert.ok(!Object.hasOwn(request, "qty"));
});

test("suppliers: writable master excludes computed financial balances", () => {
  const request = contract.createRequest("suppliers", {
    code: "SUP-1", name: "Steel Trader", contact: "Mr. Kumar",
    phone: "9999999999", city: "Kanpur", balance: 999999
  });
  assert.equal(request.contactName, "Mr. Kumar");
  assert.ok(!Object.hasOwn(request, "balance"));
  const mapped = contract.mapList("suppliers", {
    items: [{
      id: 1, code: "SUP-1", name: "Steel Trader",
      contactName: "Mr. Kumar", phone: "", city: "Kanpur",
      isActive: true, outstandingBalance: null
    }], total: 1, page: 1, pageSize: 20
  });
  assert.equal(mapped.items[0].balance, null);
});

test("incomplete API response fails instead of showing fake records", () => {
  assert.throws(() => contract.mapList("projects", { items: [] }));
  assert.throws(() => contract.mapList("projects", null));
});

test("all frontend navigation entries resolve to screen definitions", () => {
  const nav = context.window.SR_DATA.groups.flatMap(group => group.items);
  const ids = nav.map(([id]) => id);
  assert.equal(new Set(ids).size, ids.length, "Duplicate sidebar entries");
  assert.equal(ids.length, 24);
  const reachable = new Set(ids);
  for (const [parent, tabs] of Object.entries(context.window.SR_DATA.tabs)) {
    assert.ok(ids.includes(parent), "Missing tab parent " + parent);
    assert.ok(tabs.some(([id])=>id===parent), "Missing parent view " + parent);
    for (const [id] of tabs) {
      assert.ok(screens[id], "Unregistered tab " + id);
      assert.ok(id === parent || !ids.includes(id), "Duplicate sidebar tab " + id);
      reachable.add(id);
    }
  }
  for (const id of reachable)
    assert.ok(id === "overview" || screens[id], "Unregistered screen " + id);
  for (const id of Object.keys(screens))
    assert.ok(reachable.has(id), "Unreachable screen " + id);
});

test("screen registry contains no fabricated company records",()=>{
  assert.equal(Object.keys(screens).length,31);
  assert.ok(Object.values(screens).every(screen=>screen.rows.length===0));
  assert.equal(context.window.SR_DATA.projects,undefined);
  assert.equal(context.window.SR_DATA.purchaseInvoices,undefined);
});

test("blank project contract value is optional, numeric values remain unchanged",()=>{
  const fields={code:"PRJ",name:"Site",customerId:"1",location:"Kanpur",manager:"Manager",progress:"0"};
  for(const budget of [undefined,""," "])assert.equal(contract.createRequest("projects",{...fields,budget}).contractValue,null);
  assert.equal(contract.createRequest("projects",{...fields,budget:"1234.50"}).contractValue,1234.5);
});


test("daily navigation is role-focused and setup is separate without deleting routes",()=>{
  const data=context.window.SR_DATA;
  const ids=role=>data.navigationGroups(role).flatMap(group=>group.items.map(([id])=>id));
  assert.equal(ids("Admin").length,21);
  for(const id of ["sales","salesReturns","customerReceipts"])assert.ok(!ids("Admin").includes(id),id);
  assert.deepEqual(Array.from(data.groups.find(group=>group.label==="Setup").items.map(([id])=>id)),["warehouses","opening","materialGroups"]);
  assert.ok(ids("StoreKeeper").includes("opening"));
  assert.ok(ids("StoreKeeper").includes("materialTransfers"));
  for(const id of ["cash","customerLedger","supplierLedger","dayBook","outstanding","purchasePayments"])
    assert.ok(!ids("StoreKeeper").includes(id),id);
  assert.ok(ids("ProjectManager").includes("materialGroups"));
  assert.ok(!ids("ProjectManager").includes("cash"));
  assert.ok(ids("Accountant").includes("purchasePayments"));
  assert.ok(ids("Accountant").includes("cash"));
  assert.ok(!ids("Accountant").includes("opening"));
  assert.ok(data.screens.cash && data.screens.opening);
});
