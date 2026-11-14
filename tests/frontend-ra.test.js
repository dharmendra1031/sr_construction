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
  assert.match(app,/No certification, customer receivable, tax or account journal/);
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
  assert.match(app,/\["purchaseHistory","salesHistory"\]\.includes\(page\)/);
  assert.equal(contract.routes.salesHistory,"/api/sales-history");
});
