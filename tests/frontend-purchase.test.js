const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const path=require("node:path");
const vm=require("node:vm");
const root=path.resolve(__dirname,"..");
const context=vm.createContext({window:{}});
vm.runInContext(fs.readFileSync(path.join(root,"assets/data.js"),"utf8"),context);
vm.runInContext(fs.readFileSync(path.join(root,"assets/api-contract.js"),"utf8"),context);
const contract=context.window.SR_API_CONTRACT;

test("purchase draft form preserves numeric IDs and multiple lines",()=>{
  const payload=contract.createRequest("purchase",{
    supplierId:"3",siteId:"17",invoiceNumber:" INV-2026-20 ",
    invoiceDate:"2026-11-14",notes:" Delivery pending ",
    lines:[
      {materialId:"11",quantity:"12.5",unitPrice:"410.25"},
      {materialId:"12",quantity:"2",unitPrice:"100"}
    ],
    amount:"99999",status:"Posted",balance:"0"
  });
  assert.equal(payload.supplierId,3);
  assert.equal(payload.siteId,17);
  assert.equal(payload.invoiceNumber,"INV-2026-20");
  assert.equal(payload.lines.length,2);
  assert.equal(payload.lines[0].materialId,11);
  assert.equal(payload.lines[0].quantity,12.5);
  assert.equal(payload.lines[0].unitPrice,410.25);
  assert.equal(payload.lines[1].materialId,12);
  assert.equal(payload.notes,"Delivery pending");
  assert.ok(!Object.hasOwn(payload,"amount"));
  assert.ok(!Object.hasOwn(payload,"balance"));
  assert.ok(!Object.hasOwn(payload,"status"));
});

test("Save & Receive is an explicit purchase form choice, default remains draft",()=>{
  const fields={supplierId:"3",siteId:"17",invoiceNumber:"INV",invoiceDate:"2026-11-14",notes:"",
    lines:[{materialId:"8",quantity:"5",unitPrice:"100"}]};
  assert.ok(!Object.hasOwn(contract.createRequest("purchase",fields),"receiveNow"));
  assert.equal(contract.createRequest("purchase",{...fields,receiveNow:"yes"}).receiveNow,true);
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.match(app,/mayReceiveNow=state\.user\?\.role==="Admin"/);
  assert.match(app,/receiveButton\.textContent="Save & Receive"/);
  assert.match(app,/submit\.after\(receiveButton\)/);
  assert.match(app,/fields\.receiveNow=event\.submitter\?\.id==="purchaseReceiveButton"&&state\.user\?\.role==="Admin"\?"yes":""/);
  assert.doesNotMatch(app,/id="purchaseReceiveNow"/);
  assert.match(app,/clearPurchaseReceiveButton\(\);\s*resetFormContext\(\);/);
});

test("purchase API mapping never invents an outstanding balance",()=>{
  const data=contract.mapList("purchase",{
    items:[{
      id:9,supplierId:3,supplierName:"Supplier A",
      siteId:17,siteName:"East",projectId:5,projectName:"Tower",
      invoiceNumber:"INV-20",invoiceDate:"2026-11-14",
      notes:"Draft",status:"Draft",amount:5328.13,
      lines:[
        {id:2,materialId:11,materialName:"Cement",unit:"Bag",quantity:12.5,unitPrice:410.25,amount:5128.13},
        {id:3,materialId:12,materialName:"Sand",unit:"MT",quantity:2,unitPrice:100,amount:200}
      ]
    }],
    total:1,page:1,pageSize:20
  });
  const invoice=data.items[0];
  assert.equal(invoice.number,"INV-20");
  assert.equal(invoice.amount,5328.13);
  assert.equal(invoice.balance,null);
  assert.equal(invoice.status,"Draft");
  assert.equal(invoice.material,"Cement, Sand");
  assert.equal(invoice.lines.length,2);
  for(const column of context.window.SR_DATA.screens.purchase.columns)
    assert.ok(Object.hasOwn(invoice,column.key),column.key);
});

test("purchase page creates drafts without stock or payment posting calls",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/showPurchaseDraftForm/);
  assert.match(app,/purchase:\["Admin","Accountant"\]/);
  assert.match(app,/Draft only/);
  assert.match(app,/new Set\(fields.lines.map/);
  assert.match(app,/page==="purchase"/);
  assert.equal(contract.routes.purchase,"/api/purchase-invoices");
});

test("received invoices show derived outstanding and status",()=>{
  const row=contract.mapList("purchase",{
    items:[{
      id:9,supplierName:"Supplier A",siteName:"East",projectName:"Tower",
      invoiceNumber:"INV-20",invoiceDate:"2026-11-14",notes:"",
      status:"Received",amount:1400,outstanding:400,
      lines:[{materialName:"Cement",amount:1400}]
    }],total:1,page:1,pageSize:20
  }).items[0];
  assert.equal(row.status,"Received");
  assert.equal(row.balance,400);
  assert.equal(row.amount,1400);
});

test("payment request sends only recorded details with numeric invoice ID",()=>{
  const payment=contract.createRequest("purchasePayments",{
    purchaseInvoiceId:"12",amount:"450.50",paymentDate:"2026-11-14",
    method:"BankTransfer",reference:"  bank-450  ",notes:"  Payment received  ",
    outstanding:99999
  });
  assert.equal(payment.purchaseInvoiceId,12);
  assert.equal(payment.amount,450.5);
  assert.equal(payment.method,"BankTransfer");
  assert.equal(payment.reference,"bank-450");
  assert.equal(payment.notes,"Payment received");
  assert.ok(!Object.hasOwn(payment,"outstanding"));
});

test("supplier payment and outstanding screens match real API columns",()=>{
  const payment=contract.mapList("purchasePayments",{
    items:[{
      id:6,purchaseInvoiceId:12,supplierName:"Vendor A",
      invoiceNumber:"INV-12",paymentDate:"2026-11-14",
      amount:450,method:"Cash",reference:"CASH-1"
    }],total:1,page:1,pageSize:20
  }).items[0];
  const outstanding=contract.mapList("supplierOutstanding",{
    items:[{
      supplierId:3,supplierCode:"SUP-3",supplierName:"Vendor A",
      invoiced:1000,paid:450,outstanding:550
    }],total:1,page:1,pageSize:20
  }).items[0];
  assert.equal(payment.number,"PAY-000006");
  assert.equal(outstanding.balance,550);
  for(const [screen,row] of [["purchasePayments",payment],["supplierOutstanding",outstanding]])
    for(const column of context.window.SR_DATA.screens[screen].columns)
      assert.ok(Object.hasOwn(row,column.key),screen+": "+column.key);
});

test("receipt confirmation and partial payment UI are wired to API",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const client=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.doesNotThrow(()=>new vm.Script(client));
  assert.match(app,/api\.receivePurchase\(r\.id,r\.draftVersion\)/);
  assert.match(app,/showPurchasePaymentForm/);
  assert.match(app,/api\.save\("purchasePayments",payment\)/);
  assert.match(app,/window\.confirm/);
  assert.equal(contract.routes.purchasePayments,"/api/purchase-payments");
  assert.equal(contract.routes.supplierOutstanding,"/api/supplier-outstanding");
});

test("supplier return maps posted records and numeric invoice line",()=>{
  const row=contract.mapList("purchaseReturns",{
    items:[{
      id:7,purchaseInvoiceId:9,purchaseInvoiceLineId:13,
      supplierName:"Vendor A",invoiceNumber:"INV-9",siteName:"Site A",
      materialName:"Cement",quantity:3,amount:300,
      reason:"Damaged",postedUtc:"2026-11-14T10:00:00Z"
    }],total:1,page:1,pageSize:20
  }).items[0];
  assert.equal(row.number,"RET-000007");
  assert.equal(row.qty,3);
  assert.equal(row.amount,300);
  for(const column of context.window.SR_DATA.screens.purchaseReturns.columns)
    assert.ok(Object.hasOwn(row,column.key),column.key);

  const payload=contract.createRequest("purchaseReturns",{
    purchaseInvoiceLineId:"13",quantity:"1.250",reason:"  Supplier damage  "
  });
  assert.equal(payload.purchaseInvoiceLineId,13);
  assert.equal(payload.quantity,1.25);
  assert.equal(payload.reason,"Supplier damage");
});

test("return action is only linked from received invoice details",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/showPurchaseReturnForm/);
  assert.match(app,/state\.user\?\.role==="Admin"/);
  assert.match(app,/api\.postPurchaseReturnVoucher\(payload\)/);
  assert.equal(contract.routes.purchaseReturns,"/api/purchase-returns");
});


test("purchase and valuation labels reflect posted receipts and returns",()=>{
  const screens=context.window.SR_DATA.screens;
  assert.equal(screens.purchase.title,"Purchase Invoices");
  assert.match(screens.purchase.subtitle,/returns and outstanding/i);
  assert.match(screens.valuation.subtitle,/receipts, returns, issues and adjustments/i);
});


test("purchase entry omits advisory stock check and offers all active stock locations",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  const purchase=app.slice(app.indexOf("async function showPurchaseDraftForm("),app.indexOf("function showSupplierPaymentReversalForm"));
  assert.ok(purchase.length>0);
  assert.doesNotMatch(purchase,/purchase-stock-check|fetchEveryFilteredRow\("valuation"|Check stock/);
  assert.match(purchase,/loadActiveOptions\("stockLocations"\),/);
  assert.doesNotMatch(purchase,/loadActiveOptions\("stockLocations"\)\.then|close this form and select All projects/);
  assert.match(app,/if\(state\.project&&Number\(state\.project\)!==saved\.projectId\)/);
});

test("warehouse purchase uses warehouse ID and displays destination",()=>{
  const payload=contract.createRequest("purchase",{supplierId:"3",siteId:"warehouse:7",invoiceNumber:"WH-1",invoiceDate:"2026-11-29",notes:"",lines:[{materialId:"11",quantity:"10",unitPrice:"100"}]});
  assert.equal(payload.warehouseId,7);
  assert.ok(!Object.hasOwn(payload,"siteId"));
  const row=contract.mapList("purchase",{items:[{id:1,warehouseId:7,warehouseName:"Godown",lines:[],status:"Draft"}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.project,"Warehouse / Godown");
  assert.equal(row.warehouseId,7);
});

test("return voucher maps one row and posts all selected numeric invoice lines",()=>{
  const lines=[{purchaseInvoiceLineId:13,materialName:"Cement",quantity:2,amount:200},{purchaseInvoiceLineId:14,materialName:"Steel",quantity:3,amount:600}];
  const row=contract.mapList("purchaseReturns",{items:[{id:7,purchaseInvoiceId:9,postedUtc:"2026-11-30T00:00:00Z",lines,amount:800}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.number,"RET-000007");assert.equal(row.lineCount,2);assert.equal(row.qty,null);assert.equal(row.amount,800);
  const payload=contract.createRequest("purchaseReturns",{purchaseInvoiceId:"9",requestId:"retry",reason:"Defect",lines});
  assert.equal(payload.purchaseInvoiceId,9);assert.equal(payload.lines.length,2);assert.equal(payload.lines[0].purchaseInvoiceLineId,13);assert.equal(payload.lines[0].amount,undefined);
});

test("purchase draft version survives mapping and is sent on edit and receipt",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const client=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  const row=contract.mapList("purchase",{items:[{id:1,lines:[],status:"Draft",draftVersion:"ABC"}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.draftVersion,"ABC");
  assert.match(app,/state\.purchaseDraftVersion=invoice\?\.draftVersion/);
  assert.match(app,/api\.save\(page,payload,state\.editId,page==="purchase"\?state\.purchaseDraftVersion:null\)/);
  assert.match(client,/headers\["If-Match"\]/);
});

test("one-step supplier payment sends selected account for single and grouped vouchers",()=>{
  const base={purchaseInvoiceId:"7",amount:"10",paymentDate:"2026-12-28",method:"Cash",reference:"PAY-1",moneyAccountId:"9"};
  assert.equal(contract.createRequest("purchasePayments",base).moneyAccountId,9);
  const grouped=contract.createRequest("purchasePayments",{...base,lines:[{purchaseInvoiceId:"7",amount:"10"},{purchaseInvoiceId:"8",amount:"20"}]});
  assert.equal(grouped.moneyAccountId,9);
  assert.equal(grouped.lines.length,2);
});
