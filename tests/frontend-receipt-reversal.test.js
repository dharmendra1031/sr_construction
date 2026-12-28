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

test("customer receipt history preserves original record and reversal status", () => {
  const posted = {
    id: 19, raBillId: 5, raBillNumber: "RA-5",
    customerId: 3, customerName: "Builder",
    moneyAccountId: 7, moneyAccountName: "Office Cash",
    reference: "COL-19", receiptDate: "2026-11-14",
    amount: 400, notes: "", isReversed: false,
    reversalDate: null, reversalReason: null
  };
  const rows = contract.mapList("customerReceipts", {
    items: [posted, {
      ...posted, id: 20, isReversed: true,
      reversalDate: "2026-11-15", reversalReason: "Duplicate receipt"
    }], page: 1, pageSize: 20, total: 2
  }).items;
  assert.equal(rows[0].id, 19);
  assert.equal(rows[0].status, "Recorded");
  assert.equal(rows[1].status, "Reversed");
  assert.equal(rows[1].reversalReason, "Duplicate receipt");
  assert.equal(rows[1].reversalDate, "2026-11-15");
  for (const row of rows)
    for (const column of screens.customerReceipts.columns)
      assert.ok(Object.hasOwn(row, column.key), column.key);
  assert.equal(contract.routes.customerReceipts, "/api/customer-receipts");
});

test("only admin receives correction action and form demands confirmation", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  const client = fs.readFileSync(path.join(root, "assets/api-client.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.doesNotThrow(() => new vm.Script(client));
  assert.match(app, /state\.page==="customerReceipts" && r\.status==="Recorded"/);
  assert.match(app, /state\.user\?\.role==="Admin"/);
  assert.match(app, /showReceiptReversalForm/);
  assert.match(app, /name="confirmed" required/);
  assert.match(app, /api\.reverseCustomerReceipt\(/);
  assert.match(client, /customer-receipt-reversals\/receipt\//);
  assert.match(app, /Receipt reversal posted and balances corrected/);
});

test("receipt screen can start the existing RA bill receipt flow", () => {
  const items = context.window.SR_DATA.groups
    .find(group => group.label === "Sales & Billing").items;
  assert.ok(items.some(([id]) => id === "customerReceipts"));
  assert.equal(screens.customerReceipts.action, "Record receipt");
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.match(app, /showReturnSourcePicker\(state\.page\)/);
  assert.match(app, /showCustomerReceiptForm\(row,body\)/);
  assert.match(app, /\["sales","customerReceipts"\]\.includes\(page\)/);
});

test("purchase return, supplier payment and customer receipt select eligible source inside the same drawer", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  const source = app.slice(app.indexOf("async function showInlineReturnReceiptPicker("),app.indexOf("async function showReturnSourcePicker("));
  assert.match(source,/id="receiptSourceCustomer"/);
  assert.match(source,/customerId:Number\(customer.value\)/);
  assert.match(source,/row.customerId===Number\(customer.value\)&&row.status==="Issued"&&row.balance>0/);
  assert.match(source,/row.status==="Received"&&\(payment\?row.balance>0:row.lines.some/);
  assert.match(source,/showPurchaseReturnForm\(row,body\)/);
  assert.match(source,/showPurchasePaymentForm\(row,body\)/);
  assert.match(source,/showCustomerReceiptForm\(row,body\)/);
  assert.match(source,/loadedPage\*100>=result.total/);
  assert.match(source,/previous.replaceWith\(body\)/);
  assert.match(source,/Discard unsaved changes/);
  assert.doesNotMatch(source,/returnSourceNext/);
  assert.match(app,/if\(\["purchaseReturns","purchasePayments","customerReceipts"\].includes\(page\)\)return showInlineReturnReceiptPicker\(page\)/);
});
