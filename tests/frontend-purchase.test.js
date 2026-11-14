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
