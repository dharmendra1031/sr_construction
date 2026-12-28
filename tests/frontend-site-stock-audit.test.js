const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const path=require("node:path");
const vm=require("node:vm");
const read=p=>fs.readFileSync(path.resolve(__dirname,"..",p),"utf8");
test("actual invoice/site labels are mapped without fictitious project names",()=>{
  const data=read("assets/data.js"),contract=read("assets/api-contract.js");
  assert.match(data,/\["invoice","Purchase invoice"\]/);
  const metadata=vm.createContext({window:{}});
  vm.runInContext(data,metadata);
  assert.equal(metadata.window.SR_DATA.screens.purchaseReturns.columns.find(x=>x.key==="site").label,"Stock location");
  assert.match(contract,/invoice: item\.invoiceNumber/);
  const context=vm.createContext({window:{}});
  vm.runInContext(contract,context);
  const api=context.window.SR_API_CONTRACT;
  const record={id:1,postedUtc:"2026-11-29T10:00:00Z",siteName:"Site A",invoiceNumber:"INV-1"};
  const map=item=>api.mapList("purchaseReturns",{items:[item],total:1,page:1,pageSize:20}).items[0];
  assert.equal(map(record).site,"Site A");
  assert.equal(map({...record,siteName:null,warehouseId:7,warehouseName:"Main Godown"}).site,"Warehouse / Main Godown");
});
test("valuation exposes existing material reorder threshold and source IDs",()=>{
  const c=read("assets/api-contract.js");
  assert.match(c,/minimum: item\.reorderLevel \?\? 0/);
  assert.match(c,/stockState:/);
  assert.match(c,/siteId: item\.siteId/);
  assert.match(c,/materialId: item\.materialId/);
});
test("ledger party clearing cancels pending loads",()=>{
  const app=read("assets/app.js");
  assert.match(app,/requestVersion\+\+;state\.loading=false;table\(\)/);
  assert.doesNotThrow(()=>new vm.Script(app));
});

test("stock filters and site navigation are wired to scoped API parameters",()=>{
  const app=read("assets/app.js");
  assert.match(app,/id="stockSite"/);
  assert.match(app,/id="stockMaterial"/);
  assert.match(app,/id="historySupplier"/);
  assert.match(app,/params\.siteId=Number\(state\.site\)/);
  assert.match(app,/params\.materialId=Number\(state\.material\)/);
  assert.match(app,/params\.supplierId=Number\(state\.historySupplier\)/);
  assert.match(app,/id="siteStockLink"/);
  assert.match(app,/Visible stock value \(this page\)/);
  assert.doesNotThrow(()=>new vm.Script(app));
});

test("payment register uses existing received invoice selector and payment API",()=>{
  const app=read("assets/app.js");
  assert.match(read("assets/data.js"),/purchasePayments:\{[^\n]*action:"Record payment"/);
  assert.match(app,/purchasePayments:\["Admin","Accountant"\]/);
  assert.match(app,/if\(payment\)showPurchasePaymentForm\(row,body\)/);
  assert.match(app,/\["purchase","purchasePayments"\]\.includes\(page\) && state\.paymentInvoiceId/);
  assert.doesNotThrow(()=>new vm.Script(app));
});

test("draft invoices show line totals and prevent duplicates before posting",()=>{
  const app=read("assets/app.js");
  assert.match(app,/class="[^"]*purchase-line-total/);
  assert.match(app,/class="[^"]*ra-line-total/);
  assert.match(app,/id="purchaseDuplicateNote"/);
  assert.match(app,/note\.hidden=!duplicate;setActionsDisabled\(duplicate/);
  assert.match(app,/if\(receiveButton\)receiveButton\.disabled=disabled/);
  assert.match(app,/id="receiptImpact"/);
  assert.match(app,/Cash\/Bank before:/);
  assert.doesNotThrow(()=>new vm.Script(app));
});
test("bank reconciliation uses existing unmatchedOnly backend filter",()=>{
  const bank=read("assets/bank-reconciliation.js");
  assert.match(bank,/id="reconUnmatchedOnly"/);
  assert.match(bank,/bankAccountId: bankId, unmatchedOnly/);
  assert.doesNotThrow(()=>new vm.Script(bank));
});

test("sales history reconciles credits/collections/outstanding without changing invoices",()=>{
  const data=read("assets/data.js"),contract=read("assets/api-contract.js");
  assert.match(data,/\["credits","Credited","money"\]/);
  assert.match(data,/\["received","Collected","money"\]/);
  assert.match(data,/\["balance","Still due","money"\]/);
  assert.match(contract,/received: item\.openAmount == null \? null/);
  assert.match(contract,/Math\.max\(0,Math\.round/);
});
test("accounts and supplier statements can reach existing source registers",()=>{
  const app=read("assets/app.js");
  assert.match(app,/id="accountDayBook"/);
  assert.match(app,/pendingDayBookAccount=String\(r\.id\)/);
  assert.match(app,/purchasePayments","supplierLedger"/);
  assert.doesNotThrow(()=>new vm.Script(app));
});

test("supplier return checks physical site availability before allowing posting",()=>{
  const app=read("assets/app.js");
  assert.match(app,/stockQty=Math\.max\(0,Number\(response\.items\?\.\[0\]\?\.quantity\?\?0\)\)/);
  assert.match(app,/warehouseId:invoice\.warehouseId/);
  assert.match(app,/siteId:invoice\.siteId\}/);
  assert.match(app,/Maximum return now:/);
  assert.match(app,/if\(positions\.size!==rows\.length\)\{\s*submit\.disabled=true/);
  assert.match(app,/failed\.add\(row\);previewReturn\(\)/);
  assert.match(app,/Return from:/);
  assert.doesNotThrow(()=>new vm.Script(app));
});
test("CSV preview is local and never posts a bank transaction",()=>{
  const src=read("assets/bank-reconciliation.js");
  assert.match(src,/id="reconImportPreview"/);
  assert.match(src,/root\.SR_BANK_CSV\.parse\(await chosen\.text\(\)\)/);
  assert.match(src,/Preview only; duplicates against saved bank records/);
  assert.doesNotThrow(()=>new vm.Script(src));
});

test("Day Book account context survives navigation, and reports export all pages",()=>{
  const app=read("assets/app.js");
  assert.match(app,/pendingDayBookAccount=String\(r\.id\)/);
  assert.match(app,/state\.dayBookAccountId=next==="dayBook" \?/);
  assert.match(app,/pageSize:100/);
  assert.match(app,/fetchEveryFilteredRow\(page,params,stillCurrent\)/);
  assert.match(app,/reportSnapshot\(page\)/);
  assert.match(app,/Total across filtered pages/);
  assert.doesNotThrow(()=>new vm.Script(app));
});
