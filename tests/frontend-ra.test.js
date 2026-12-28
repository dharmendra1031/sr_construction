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

test("RA measurement draft preserves numeric project and work lines",()=>{
  const request=contract.createRequest("sales",{
    projectId:"14",billNumber:" RA-001 ",billDate:"2026-11-14",
    periodStart:"2026-11-01",periodEnd:"2026-11-12",
    notes:" Measured work ",amount:500000,balance:10000,
    lines:[
      {description:" RCC slab ",unit:"m3",quantity:"12.5",rate:"410.25"},
      {description:" Steel ",unit:"kg",quantity:"200",rate:"75"}
    ]
  });
  assert.equal(request.projectId,14);
  assert.equal(request.billNumber,"RA-001");
  assert.equal(request.lines.length,2);
  assert.equal(request.lines[0].quantity,12.5);
  assert.equal(request.lines[1].rate,75);
  assert.equal(request.notes,"Measured work");
  assert.equal(request.lines[0].description,"RCC slab");
  assert.ok(!Object.hasOwn(request,"amount"));
  assert.ok(!Object.hasOwn(request,"balance"));
});

test("RA direct issue sends explicit verification and expected project client only when selected",()=>{
  const fields={projectId:"14",billNumber:"RA-001",billDate:"2026-11-14",
    periodStart:"2026-11-01",periodEnd:"2026-11-12",lines:[{unit:"m3",quantity:"2",rate:"10"}],
    expectedCustomerId:"25"};
  assert.equal(Object.hasOwn(contract.createRequest("sales",fields),"issueNow"),false);
  const issued=contract.createRequest("sales",{...fields,issueNow:"on"});
  assert.equal(issued.issueNow,true);
  assert.equal(issued.measurementVerified,true);
  assert.equal(issued.expectedCustomerId,25);
  assert.equal(Object.hasOwn(issued,"customerId"),false);
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.match(app,/clearIssueConfirmation/);
  assert.match(app,/state.user\?\.role==="Admin"\)fields.insertAdjacentHTML/);
});

test("RA table uses server calculated amount and no invented receivable",()=>{
  const row=contract.mapList("sales",{
    items:[{
      id:5,projectId:14,projectName:"Tower A",clientName:"Owner",
      billNumber:"RA-005",billDate:"2026-11-14",
      periodStart:"2026-11-01",periodEnd:"2026-11-12",
      status:"Draft",amount:5128.13,notes:"Pending certification",
      lines:[{id:8,description:"RCC slab",unit:"m3",
        quantity:12.5,rate:410.25,amount:5128.13}]
    }],total:1,page:1,pageSize:20
  }).items[0];
  assert.equal(row.number,"RA-005");
  assert.equal(row.customer,"Owner");
  assert.equal(row.amount,5128.13);
  assert.equal(row.balance,null);
  assert.equal(row.status,"Draft");
  assert.equal(row.lines[0].quantity,12.5);
  for(const column of context.window.SR_DATA.screens.sales.columns)
    assert.ok(Object.hasOwn(row,column.key),column.key);
});

test("Bootstrap RA form uses existing authenticated save flow",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/showRaDraftForm/);
  assert.match(app,/sales:\["Admin","ProjectManager"\]/);
  assert.match(app,/\.ra-line/);
  assert.match(app,/page==="sales"/);
  assert.match(app,/Draft only\. The customer does not owe this amount yet\./);
  assert.equal(contract.routes.sales,"/api/ra-bills");
});

test("issued RA bills retain customer identity and never invent receipts",()=>{
  const issued={
    id:19,projectId:5,projectName:"Block A",clientName:"Project text client",
    billNumber:"RA-19",billDate:"2026-11-14",periodStart:"2026-11-01",
    periodEnd:"2026-11-12",notes:"",status:"Issued",amount:2000,
    customerId:9,issuedCustomerName:"Billing Customer",
    issuedUtc:"2026-11-14T10:00:00Z",
    lines:[{id:12,description:"Concrete",quantity:2,unit:"m3",rate:1000,amount:2000}]
  };
  const row=contract.mapList("sales",{items:[issued],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.customer,"Billing Customer");
  assert.equal(row.customerId,9);
  assert.equal(row.status,"Issued");
  assert.equal(row.amount,2000);
  assert.equal(row.balance,null);
  assert.equal(row.issuedUtc,issued.issuedUtc);
  const history=contract.mapList("salesHistory",{
    items:[issued],total:1,page:1,pageSize:20
  }).items[0];
  assert.equal(history.number,"RA-19");
  assert.equal(history.status,"Issued");
  assert.equal(history.received,null);
  for(const column of context.window.SR_DATA.screens.salesHistory.columns)
    assert.ok(Object.hasOwn(history,column.key),column.key);
});

test("RA issue UI requires verified customer selection and uses authenticated API",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const client=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.doesNotThrow(()=>new vm.Script(client));
  assert.match(app,/showRaIssueForm/);
  assert.match(app,/state\.user\?\.role==="Admin"/);
  assert.match(app,/name="measurementVerified" type="checkbox" required/);
  assert.match(app,/api\.issueRaBill\(state\.issueRaId,Number\(fields\.customerId\)\)/);
  assert.match(app,/\["purchaseHistory","salesHistory","dayBook"\]\.includes\(page\)/);
  assert.equal(contract.routes.salesHistory,"/api/sales-history");
});

test("sales credit note request uses numeric bill ID and exact user fields",()=>{
  const request=contract.createRequest("salesReturns",{
    raBillId:"12",creditNumber:" CN-001 ",creditDate:"2026-11-14",
    amount:"175.50",reason:" Work correction ",balance:5000
  });
  assert.equal(request.raBillId,12);
  assert.equal(request.creditNumber,"CN-001");
  assert.equal(request.amount,175.5);
  assert.equal(request.reason,"Work correction");
  assert.ok(!Object.hasOwn(request,"balance"));

  const credit=contract.mapList("salesReturns",{
    items:[{
      id:3,raBillId:12,raBillNumber:"RA-12",
      customerId:2,customerName:"Owner",
      projectId:5,projectName:"Tower",creditNumber:"CN-001",
      creditDate:"2026-11-14",amount:175.5,
      reason:"Work correction",postedUtc:"2026-11-14T08:00:00Z"
    }],total:1,page:1,pageSize:20
  }).items[0];
  assert.equal(credit.reference,"RA-12");
  assert.equal(credit.amount,175.5);
  assert.equal(credit.status,"Posted");
  for(const column of context.window.SR_DATA.screens.salesReturns.columns)
    assert.ok(Object.hasOwn(credit,column.key),column.key);
  assert.equal(contract.routes.salesReturns,"/api/sales-credit-notes");
});

test("customer ledger is a receipt-free statement with real running balances",()=>{
  const result=contract.mapList("customerLedger",{
    items:[
      {id:5,type:"RA Bill",date:"2026-11-14",number:"RA-12",
       customerName:"Owner",projectName:"Tower",description:"Measured work",
       debit:1000,credit:0,balance:1000},
      {id:8,type:"Credit Note",date:"2026-11-14",number:"CN-001",
       customerName:"Owner",projectName:"Tower",description:"Correction",
       debit:0,credit:175.5,balance:824.5}
    ],total:2,page:1,pageSize:20
  }).items;
  assert.equal(result[0].id,"RA Bill-5");
  assert.equal(result[1].balance,824.5);
  assert.equal(result[1].credit,175.5);
  for(const column of context.window.SR_DATA.screens.customerLedger.columns)
    assert.ok(Object.hasOwn(result[1],column.key),column.key);
  assert.equal(contract.routes.customerLedger,"/api/customer-ledger");
});

test("issued RA bills expose open amount and credit history",()=>{
  const row=contract.mapList("sales",{
    items:[{
      id:12,projectName:"Tower",clientName:"Owner",issuedCustomerName:"Owner",
      billNumber:"RA-12",billDate:"2026-11-14",periodStart:"2026-11-01",
      periodEnd:"2026-11-14",amount:1000,status:"Issued",
      creditedAmount:175.5,openAmount:824.5,lines:[],notes:""
    }],page:1,pageSize:20,total:1
  }).items[0];
  assert.equal(row.balance,824.5);
  assert.equal(row.creditedAmount,175.5);
  assert.equal(row.status,"Issued");
});

test("Bootstrap UI links credit entry and customer billing statement",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/showSalesCreditForm/);
  assert.match(app,/api\.save\("salesReturns",payload\)/);
  assert.match(app,/customerStatement/);
  assert.match(app,/params\.customerId=state\.ledgerCustomerId/);
});

test("sales credit uses the same inline source selector and validates the issued bill before posting",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const picker=app.slice(app.indexOf("async function showReturnSourcePicker("),app.indexOf("function showSalesCreditForm("));
  const credit=app.slice(app.indexOf("function showSalesCreditForm("),app.indexOf("function wireFinancialAllocations("));
  assert.match(picker,/credit\?row.status==="Issued"&&row.balance>0/);
  assert.match(picker,/showSalesCreditForm\(row,body\)/);
  assert.match(picker,/fields.oncreditrevalidate=null/);
  assert.match(picker,/state.creditRaId=null/);
  assert.match(picker,/Discard unsaved changes/);
  assert.doesNotMatch(app,/returnSourceNext|Continue to credit note/);
  assert.match(credit,/state.user\?\.role!=="Admin"/);
  assert.match(credit,/bill.status!=="Issued"/);
  assert.match(credit,/inlineBody\|\|root/);
  assert.match(credit,/if\(!inlineBody\)form.reset\(\)/);
  assert.match(credit,/min="\$\{e\(bill.date\)\}"/);
  assert.match(credit,/!date.checkValidity\(\)/);
  assert.match(credit,/!reason.value.trim\(\)/);
  assert.match(credit,/fields.isConnected/);
  assert.match(credit,/No money is refunded and no stock is returned/);
});
