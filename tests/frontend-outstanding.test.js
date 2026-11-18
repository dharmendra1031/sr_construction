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
const screen = context.window.SR_DATA.screens.outstanding;

test("outstanding report maps both numeric party identities and posted totals", () => {
  const response = contract.mapList("outstanding", {
    items: [{
      partyId: 14, partyCode: "CUS-14", partyName: "Owner",
      type: "Customer", openDocuments: 2, lastActivity: "2026-11-14",
      billed: 15000, adjustments: 2000, paid: 5000, outstanding: 8000
    }, {
      partyId: 7, partyCode: "SUP-7", partyName: "Materials Vendor",
      type: "Supplier", openDocuments: 1, lastActivity: "2026-11-13",
      billed: 10000, adjustments: 2500, paid: 4000, outstanding: 3500
    }],
    page: 1, pageSize: 20, total: 2
  });

  assert.equal(contract.routes.outstanding, "/api/outstanding-report");
  assert.equal(response.total, 2);
  assert.equal(response.items[0].id, 14);
  assert.equal(response.items[0].partyId, 14);
  assert.equal(response.items[0].amount, 8000);
  assert.equal(response.items[0].status, "Outstanding");
  assert.equal(response.items[1].id, 7);
  assert.equal(response.items[1].amount, 3500);
  assert.equal(response.items[1].type, "Supplier");

  for (const item of response.items)
    for (const column of screen.columns)
      assert.ok(Object.hasOwn(item, column.key), column.key);
});

test("settled and no-activity parties are visible without invented balances", () => {
  const records = contract.mapList("outstanding", {
    items: [{
      partyId: 1, partyCode: "CUS-1", partyName: "Settled Client",
      type: "Customer", openDocuments: 0, lastActivity: "2026-11-14",
      billed: 100, adjustments: 25, paid: 75, outstanding: 0
    }, {
      partyId: 2, partyCode: "SUP-2", partyName: "Unused Supplier",
      type: "Supplier", openDocuments: 0, lastActivity: null,
      billed: 0, adjustments: 0, paid: 0, outstanding: 0
    }],
    page: 1, pageSize: 20, total: 2
  }).items;

  assert.equal(records[0].status, "Settled");
  assert.equal(records[1].status, "No activity");
  assert.equal(records[1].lastDate, null);
  assert.equal(records[1].amount, 0);
  assert.ok(!Object.hasOwn(records[0], "project"));
});

test("outstanding page uses server filters and opens matching party statements", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /outstandingType:"All"/);
  assert.match(app, /id="outstandingType"/);
  assert.match(app, /params\.type=state\.outstandingType/);
  assert.match(app, /state\.ledgerCustomerId=r\.partyId/);
  assert.match(app, /state\.ledgerSupplierId=r\.partyId/);
  assert.match(app, /partyStatement/);
  assert.match(screen.subtitle, /across all projects/i);
});

test("P1 ledger selection, day book filtering and accessible form feedback reuse current APIs", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  const html = fs.readFileSync(path.join(root, "index.html"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /id="ledgerParty"/);
  assert.match(app, /populateLedgerParties/);
  assert.match(app, /params\.customerId=state\.ledgerCustomerId/);
  assert.match(app, /params\.supplierId=state\.ledgerSupplierId/);
  assert.match(app, /id="dayBookAccount"/);
  assert.match(app, /params\.moneyAccountId=Number\(state\.dayBookAccountId\)/);
  assert.match(html, /id="recordFormError".*role="alert"/);
  assert.match(html, /id="openMenu".*aria-expanded="false"/);
  assert.match(app, /event\.key==="Escape"/);
});

test("P1 purchase invoice preserves supplier identity for existing ledger drilldown",()=>{
  const result=contract.mapList("purchase",{
    items:[{id:11,supplierId:7,invoiceNumber:"PUR-11",
      invoiceDate:"2026-11-18",supplierName:"Material Vendor",
      siteName:"Site",projectName:"Project",status:"Received",
      amount:210,returnedAmount:0,outstanding:210,lines:[]}],
    page:1,pageSize:20,total:1
  });
  assert.equal(result.items[0].supplierId,7);
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.match(app,/state\.ledgerSupplierId=supplierId/);
  assert.match(app,/state\.ledgerCustomerId=customerId/);
  assert.match(fs.readFileSync(path.join(root,"assets/app.css"),"utf8"),/record-drawer:has\(#purchaseLines\)/);
});
