const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const path=require("node:path");
const vm=require("node:vm");
const root=path.resolve(__dirname,"..");
const ctx=vm.createContext({window:{}});
vm.runInContext(fs.readFileSync(path.join(root,"assets/data.js"),"utf8"),ctx);
vm.runInContext(fs.readFileSync(path.join(root,"assets/api-contract.js"),"utf8"),ctx);
const contract=ctx.window.SR_API_CONTRACT;

test("opening stock uses site/material numeric IDs and no client total",()=>{
  const request=contract.createRequest("opening",{
    siteId:"8",materialId:"12",quantity:"3.125",unitCost:"420.50",value:"99999"
  });
  assert.equal(request.siteId,8);
  assert.equal(request.materialId,12);
  assert.equal(request.quantity,3.125);
  assert.equal(request.unitCost,420.5);
  assert.ok(!Object.hasOwn(request,"value"));
});

test("opening API records have the approved table fields",()=>{
  const mapped=contract.mapList("opening",{items:[{
    id:19,postedUtc:"2026-11-14T10:00:00Z",siteId:8,siteName:"Yard",
    projectName:"Tower A",materialName:"Cement",quantity:10,unit:"Bag",
    unitCost:420,value:4200
  }],total:1,page:1,pageSize:20});
  assert.equal(mapped.items[0].number,"OS-000019");
  assert.equal(mapped.items[0].project,"Tower A / Yard");
  for(const column of ctx.window.SR_DATA.screens.opening.columns)
    assert.ok(Object.hasOwn(mapped.items[0],column.key),column.key);
});

test("valuation maps site balances without fake values",()=>{
  const mapped=contract.mapList("valuation",{items:[{
    id:19,siteId:8,materialId:12,materialCode:"MAT-12",materialName:"Cement",
    siteName:"Yard",projectName:"Tower A",quantity:4.5,unit:"Bag",
    averageCost:420,value:1890
  }],total:1,page:1,pageSize:20});
  assert.equal(mapped.items[0].id,19);
  assert.equal(mapped.items[0].code,"MAT-12");
  assert.equal(mapped.items[0].value,1890);
  for(const column of ctx.window.SR_DATA.screens.valuation.columns)
    assert.ok(Object.hasOwn(mapped.items[0],column.key),column.key);
});

test("inventory app uses dedicated posting and disables editing posted entries",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/showOpeningForm/);
  assert.match(app,/\["projects","sites","warehouses","items","suppliers","customers"\]\.includes\(state\.page\)/);
  assert.match(app,/opening:\["Admin","StoreKeeper"\]/);
});

test("adjustments and issues map every table column",()=>{
  const base={
    id:24,postedUtc:"2026-11-14T10:00:00Z",siteId:2,siteName:"North",
    projectName:"Tower A",materialId:5,materialName:"Cement",unit:"Bag"
  };
  const adjustment=contract.mapList("adjustment",{
    items:[{...base,bookQuantity:50,physicalQuantity:46,difference:-4,reason:"Count"}],
    total:1,page:1,pageSize:20
  }).items[0];
  const issue=contract.mapList("siteIssues",{
    items:[{...base,quantity:5,balanceAfter:45,workFront:"Level 1",issuedTo:"Foreman"}],
    total:1,page:1,pageSize:20
  }).items[0];
  for(const [screen,row] of [["adjustment",adjustment],["siteIssues",issue]])
    for(const column of ctx.window.SR_DATA.screens[screen].columns)
      assert.ok(Object.hasOwn(row,column.key),screen+": "+column.key);
  assert.equal(adjustment.number,"ADJ-000024");
  assert.equal(issue.qty,5);
  assert.equal(issue.status,"Issued");
});

test("inventory requests send numeric foreign keys and not calculated balances",()=>{
  const adjustment=contract.createRequest("adjustment",{
    siteId:"3",materialId:"8",physicalQuantity:"41.125",reason:"  Counted  ",
    difference:-2,bookQuantity:43.125
  });
  assert.equal(adjustment.siteId,3);
  assert.equal(adjustment.physicalQuantity,41.125);
  assert.equal(adjustment.reason,"Counted");
  assert.ok(!Object.hasOwn(adjustment,"difference"));
  const issue=contract.createRequest("siteIssues",{
    siteId:"3",materialId:"8",quantity:"2.5",workFront:" Tower ",issuedTo:" Foreman "
  });
  assert.equal(issue.materialId,8);
  assert.equal(issue.quantity,2.5);
  assert.equal(issue.workFront,"Tower");
  assert.equal(issue.issuedTo,"Foreman");
});

test("the app uses inventory posting forms and project filters",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/showStockForm/);
  assert.match(app,/siteIssues:\["Admin","StoreKeeper"\]/);
  assert.match(app,/api\.list\("valuation",\{siteId,materialId,page:1,pageSize:1\}\)/);
});

test("P1 inventory previews use source balances without client-side posting",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.match(app,/openingStockPreview/);
  assert.match(app,/previewOpening/);
  assert.match(app,/contract\.lineAmount\(qty,cost\)/);
  assert.match(app,/function previewStock\(\)/);
  assert.match(app,/stock\.qty-qty/);
  assert.match(app,/qty-stock\.qty/);
  assert.match(app,/Insufficient site stock/);
  assert.match(app,/maximumFractionDigits:3/);
});

test("warehouse opening stock retains a typed location and existing site request",()=>{
  const request=contract.createRequest("opening",{siteId:"warehouse:7",materialId:"12",quantity:"5",unitCost:"100"});
  assert.equal(request.warehouseId,7);
  assert.ok(!Object.hasOwn(request,"siteId"));
  const row=contract.mapList("valuation",{items:[{id:1,warehouseId:7,warehouseName:"Main Godown",materialId:12,quantity:5,value:500}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.project,"Warehouse / Main Godown");
});

test("posted material issue cost is mapped; missing historic cost stays null",()=>{
  const record={id:10,postedUtc:"2026-11-29T10:00:00Z",issueCost:1750};
  const map=item=>contract.mapList("siteIssues",{items:[item],total:1,page:1,pageSize:20}).items[0];
  assert.equal(map(record).issueCost,1750);
  assert.equal(map({...record,issueCost:null}).issueCost,null);
});
test("company stock total includes transit and issue totals disclose missing cost",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.match(app,/api.companyInventoryValue\(params.materialId\)/);
  assert.match(app,/summary.inTransitValue/);
  assert.match(app,/summary.unvaluedIssueCount/);
  assert.doesNotThrow(()=>new vm.Script(app));
});

test("multi-material issue voucher keeps mixed units separate and posts only numeric IDs and quantities",()=>{
  const lines=[{materialId:5,materialName:"Cement",unit:"Bag",quantity:2},{materialId:8,materialName:"Steel",unit:"Kg",quantity:20}];
  const row=contract.mapList("siteIssues",{items:[{id:9,postedUtc:"2026-11-30T00:00:00Z",lines,issueCost:500}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.lineCount,2);assert.equal(row.qty,null);assert.equal(row.unit,null);assert.equal(row.lines.length,2);
  const request=contract.createRequest("siteIssues",{siteId:"3",requestId:"request",workFront:" Floor ",issuedTo:" Foreman ",lines});
  assert.equal(request.siteId,3);assert.equal(request.lines[0].materialId,5);assert.equal(request.lines[1].quantity,20);assert.equal(request.lines[0].unit,undefined);
});

test("opening stock voucher maps a single register row and sends no calculated total",()=>{
  const lines=[{materialId:1,materialName:"Cement",quantity:2,unit:"Bag",unitCost:100,value:200},{materialId:2,materialName:"Steel",quantity:5,unit:"Kg",unitCost:50,value:250}];
  const row=contract.mapList("opening",{items:[{id:8,lines,lineCount:2,value:450}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.number,"OS-000008");assert.equal(row.lineCount,2);assert.equal(row.qty,null);assert.equal(row.value,450);
  const payload=contract.createRequest("opening",{siteId:"warehouse:4",requestId:"retry",lines});
  assert.equal(payload.warehouseId,4);assert.equal(payload.lines.length,2);assert.equal(payload.lines[1].value,undefined);
});

test("adjustment voucher maps one record without combining different units and sends the observed book quantity",()=>{
  const lines=[{materialId:1,materialName:"Cement",unit:"Bag",bookQuantity:10,physicalQuantity:8,difference:-2,warehouseId:7,warehouseName:"Store",reason:"Count"},{materialId:2,materialName:"Steel",unit:"Kg",bookQuantity:15,physicalQuantity:20,difference:5}];
  const row=contract.mapList("adjustment",{items:[{id:9,lineCount:2,lines}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.number,"ADJ-000009");assert.equal(row.project,"Warehouse / Store");assert.equal(row.lineCount,2);assert.equal(row.difference,null);
  const request=contract.createRequest("adjustment",{siteId:"warehouse:7",reason:"Count",requestId:"retry",lines});
  assert.equal(request.warehouseId,7);assert.equal(request.lines[0].bookQuantity,10);assert.equal(request.lines[1].physicalQuantity,20);
  assert.equal(request.lines[0].difference,undefined);
});

test("line previews use server-equivalent paise rounding for purchase, RA and opening stock",()=>{
  assert.equal(contract.lineAmount(1.005,1),1.01);
  assert.equal(contract.lineAmount("0.125","0.04"),0.01);
  assert.equal(contract.lineAmount(10,100),1000);
  assert.equal(contract.lineAmount(999999.999,999999.99),999999989000.00);
  assert.equal(contract.lineAmount("",0),0);
  assert.equal(contract.lineAmount(-1,4),0);
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.equal((app.match(/contract\.lineAmount\(qty,rate\)/g)||[]).length,2);
});
