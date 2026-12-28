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
const screens = context.window.SR_DATA.screens;

test("customer form uses numeric master API without invented receivable", () => {
  const request = contract.createRequest("customers", {
    code: "C-001", name: "Builder", contact: "Manager",
    phone: "9000000000", city: "Kanpur", balance: 90000
  });
  assert.equal(request.name, "Builder");
  assert.equal(request.contactName, "Manager");
  assert.ok(!Object.hasOwn(request, "balance"));

  const mapped = contract.mapList("customers", {
    items: [{ id: 12, code: "C-001", name: "Builder",
      contactName: "Manager", phone: "9000000000",
      city: "Kanpur", isActive: true, receivableBalance: null }],
    page: 1, pageSize: 20, total: 1
  }).items[0];
  assert.equal(mapped.id, 12);
  assert.equal(mapped.status, "Active");
  assert.equal(mapped.balance, null);
  for (const column of screens.customers.columns)
    assert.ok(Object.hasOwn(mapped, column.key), column.key);
  assert.equal(contract.routes.customers, "/api/customers");
});

test("purchase history displays returned and net received quantity", () => {
  const mapped = contract.mapList("purchaseHistory", {
    items: [{
      id: 19, purchaseInvoiceId: 5, invoiceNumber: "INV-42",
      invoiceDate: "2026-11-14", supplierName: "Supplier",
      projectName: "Project", siteName: "Site",
      materialName: "Cement", unit: "Bag", quantity: 10,
      returnedQuantity: 3, netQuantity: 7,
      unitPrice: 100, grossAmount: 1000,
      returnedAmount: 300, netAmount: 700
    }],
    page: 1, pageSize: 20, total: 1
  }).items[0];
  assert.equal(mapped.id, 19);
  assert.equal(mapped.invoiceId, 5);
  assert.equal(mapped.qty, 7);
  assert.equal(mapped.returned, 3);
  assert.equal(mapped.gross, 1000);
  assert.equal(mapped.amount, 700);
  assert.equal(mapped.status, "Received");
  for (const column of screens.purchaseHistory.columns)
    assert.ok(Object.hasOwn(mapped, column.key), column.key);
  assert.equal(contract.routes.purchaseHistory, "/api/purchase-history");
});

test("customer CRUD and purchase-history filters are connected to live screens", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /customers:\["Admin","Accountant"\]/);
  assert.match(app, /customers:\["name","contact","phone","city"\]/);
  assert.match(app, /"purchaseHistory","purchaseReturns","sales","salesHistory"\]\)/);
  assert.match(app, /projectScopedScreens\.has\(page\)&&state\.project/);
  assert.match(app, /params\.fromDate=state\.historyFrom/);
  assert.match(app, /params\.toDate=state\.historyTo/);
});

test("invoice-wise history keeps complete invoice amounts and individual quantities",()=>{
  const lines=[{purchaseInvoiceId:5,invoiceNumber:"INV-42",materialName:"Cement",unit:"Bag",netQuantity:7},{purchaseInvoiceId:5,invoiceNumber:"INV-42",materialName:"Steel",unit:"Kg",netQuantity:3}];
  const row=contract.mapList("purchaseHistory",{items:[{id:5,lines,lineCount:2,grossAmount:1500,returnedAmount:300,netAmount:1200}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.invoiceId,5);assert.equal(row.lineCount,2);assert.equal(row.qty,null);assert.equal(row.amount,1200);
  for(const column of screens.purchaseHistory.invoiceColumns)assert.ok(Object.hasOwn(row,column.key),column.key);
});
