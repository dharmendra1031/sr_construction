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

test("customer receipts and supplier allocations use numeric foreign keys", () => {
  const receipt = contract.createRequest("customerReceipts", {
    raBillId: "12", moneyAccountId: "4", reference: " RCPT-01 ",
    receiptDate: "2026-11-14", amount: "250.50", notes: " Paid on site "
  });
  assert.equal(receipt.raBillId, 12);
  assert.equal(receipt.moneyAccountId, 4);
  assert.equal(receipt.amount, 250.5);
  assert.equal(receipt.reference, "RCPT-01");
  assert.equal(receipt.notes, "Paid on site");
  const allocation = contract.createRequest("supplierPaymentAllocations", {
    purchasePaymentId: "19", moneyAccountId: "7", amount: 9000
  });
  assert.equal(allocation.purchasePaymentId, 19);
  assert.equal(allocation.moneyAccountId, 7);
  assert.ok(!Object.hasOwn(allocation, "amount"));
  assert.equal(contract.routes.customerReceipts, "/api/customer-receipts");
  assert.equal(contract.routes.supplierPaymentAllocations,
    "/api/supplier-payment-allocations");
});

test("payment list distinguishes recorded supplier amounts from funded payments", () => {
  const row = {
    id: 7, paymentDate: "2026-11-14", supplierName: "Vendor",
    invoiceNumber: "INV-7", method: "Cash", amount: 200,
    reference: "SUP-7"
  };
  const unfunded = contract.mapList("purchasePayments", {
    items: [{ ...row, moneyAccountId: null }],
    total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(unfunded.status, "Unallocated");
  assert.equal(unfunded.moneyAccountId, null);
  assert.equal(unfunded.referenceNumber, "SUP-7");

  const funded = contract.mapList("purchasePayments", {
    items: [{ ...row, moneyAccountId: 3 }],
    total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(funded.status, "Funded");
  assert.equal(funded.moneyAccountId, 3);
});

test("supplier ledger maps real debit credit and running balance", () => {
  const ledger = contract.mapList("supplierLedger", {
    items: [{
      id: "Payment-2", supplierId: 8, supplierName: "Vendor",
      type: "Supplier Payment", number: "PAY-2",
      date: "2026-11-14", invoiceNumber: "INV-1",
      description: "Recorded payment", debit: 200,
      credit: 0, balance: 800
    }],
    total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(ledger.id, "Payment-2");
  assert.equal(ledger.balance, 800);
  assert.equal(ledger.debit, 200);
  for (const column of screens.supplierLedger.columns)
    assert.ok(Object.hasOwn(ledger, column.key), column.key);
  assert.equal(contract.routes.supplierLedger, "/api/supplier-ledger");
});

test("day book maps cash in/out without inventing bank reconciliation", () => {
  const row = contract.mapList("dayBook", {
    items: [{
      id: "CustomerReceipt-5", moneyAccountId: 2,
      accountName: "Cash Office", accountType: "Cash",
      type: "Customer Receipt", number: "RCPT-5",
      date: "2026-11-14", party: "Owner",
      description: "Construction payment", debit: 1200, credit: 0
    }],
    total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(row.debit, 1200);
  assert.equal(row.credit, 0);
  assert.equal(row.party, "Owner / Cash Office");
  for (const column of screens.dayBook.columns)
    assert.ok(Object.hasOwn(row, column.key), column.key);
  assert.equal(contract.routes.dayBook, "/api/day-book");
});

test("Bootstrap forms record customer receipts and explicit supplier funding", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /showCustomerReceiptForm/);
  assert.match(app, /api\.save\("customerReceipts",payload\)/);
  assert.match(app, /showSupplierAllocationForm/);
  assert.match(app, /api\.save\("supplierPaymentAllocations",payload\)/);
  assert.match(app, /supplierStatement/);
  assert.match(app, /params\.supplierId=state\.ledgerSupplierId/);
  assert.match(app, /"purchaseHistory","salesHistory","dayBook"/);
});

test("supplier payment reversal maps status and demands admin confirmation", () => {
  const row = {
    id: 31, paymentDate: "2026-11-14", supplierName: "Vendor",
    invoiceNumber: "INV-31", method: "BankTransfer", amount: 200,
    moneyAccountId: 8, reference: "PAY-31", isReversed: true,
    reversalDate: "2026-11-15", reversalReason: "Incorrect funding"
  };
  const mapped = contract.mapList("purchasePayments", {
    items: [row], total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(mapped.status, "Reversed");
  assert.equal(mapped.reversalReason, "Incorrect funding");
  assert.equal(mapped.moneyAccountId, 8);

  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  const client = fs.readFileSync(path.join(root, "assets/api-client.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /showSupplierPaymentReversalForm/);
  assert.match(app, /state\.user\?\.role==="Admin"/);
  assert.match(app, /name="fundsRestoredConfirmed" required/);
  assert.match(app, /api\.reverseSupplierPayment\(/);
  assert.match(client, /supplier-payment-reversals\/payment\//);
});

test("multi-bill receipt maps a single voucher and sends only allocations",()=>{
  const lines=[{id:10,raBillId:4,raBillNumber:"RA-4",customerName:"Customer",moneyAccountName:"Bank",reference:"RCPT-1",receiptDate:"2026-11-14",amount:300},{id:11,raBillId:5,raBillNumber:"RA-5",amount:500}];
  const row=contract.mapList("customerReceipts",{items:[{id:10,lines,lineCount:2,amount:800}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.number,"2 RA bills");assert.equal(row.amount,800);assert.equal(row.lines.length,2);
  const payload=contract.createRequest("customerReceipts",{moneyAccountId:"3",reference:" RCPT-1 ",receiptDate:"2026-11-14",lines});
  assert.equal(payload.moneyAccountId,3);assert.equal(payload.lines[1].raBillId,5);assert.equal(payload.lines[1].amount,500);assert.equal(payload.amount,undefined);
});

test("multi-invoice supplier payment maps a single voucher and sends only allocations",()=>{
  const lines=[{id:10,purchaseInvoiceId:4,invoiceNumber:"INV-4",supplierName:"Vendor",method:"Cash",reference:"PAY-1",paymentDate:"2026-11-14",amount:300,moneyAccountId:7},{id:11,purchaseInvoiceId:5,invoiceNumber:"INV-5",amount:500,moneyAccountId:7}];
  const row=contract.mapList("purchasePayments",{items:[{id:10,lines,lineCount:2,amount:800}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.reference,"2 invoices");assert.equal(row.amount,800);assert.equal(row.status,"Funded");assert.equal(row.lines.length,2);
  const payload=contract.createRequest("purchasePayments",{method:"Cash",reference:" PAY-1 ",paymentDate:"2026-11-14",lines});
  assert.equal(payload.lines[1].purchaseInvoiceId,5);assert.equal(payload.lines[1].amount,500);assert.equal(payload.amount,undefined);
});

test("customer ledger shows direct cash independently of invoice amounts",()=>{
  const data=contract.mapList("customerLedger",{items:[{id:1,type:"Cash In",date:"2026-12-28",number:"CC-000001",customerName:"Customer",projectName:null,description:"Cash",debit:0,credit:75,balance:-75,cashIn:75,cashOut:0}],total:1,page:1,pageSize:20});
  assert.equal(data.items[0].cashIn,75);
  assert.equal(data.items[0].cashOut,null);
  assert.equal(data.items[0].balance,-75);
});

test("direct customer cash shows net credit without inventing an invoice; supplier columns remain separate",()=>{
  const result=contract.mapList("outstanding",{items:[
    {partyId:7,partyCode:"C7",partyName:"Customer",type:"Customer",openDocuments:0,billed:0,adjustments:0,paid:0,directCashIn:75,directCashOut:25,outstanding:-50},
    {partyId:8,partyCode:"S8",partyName:"Supplier",type:"Supplier",openDocuments:1,billed:100,adjustments:0,paid:0,outstanding:100}
  ],total:2,page:1,pageSize:20});
  assert.equal(result.items[0].invoices,0);
  assert.equal(result.items[0].directCashIn,75);
  assert.equal(result.items[0].directCashOut,25);
  assert.equal(result.items[0].amount,-50);
  assert.equal(result.items[0].status,"Credit");
  assert.equal(result.items[1].directCashIn,null);
  assert.equal(result.items[1].directCashOut,null);
});

test("supplier ledger is read-only and only customer has direct cash controls", () => {
  assert.ok(!screens.supplierLedger.action);
  assert.ok(!screens.supplierLedger.columns.some(x => ["cashIn","cashOut"].includes(x.key)));
  assert.ok(screens.customerLedger.columns.some(x => x.key === "cashIn"));
  assert.ok(screens.customerLedger.columns.some(x => x.key === "cashOut"));
  const historical = contract.mapList("supplierOutstanding", {
    items: [{supplierId: 1, invoiced: 1000, paid: 200, directCashIn: 100, directCashOut: 300, outstanding: 600}],
    total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(historical.priorAdjustment, -200);
  assert.equal(historical.balance, 600);
});
