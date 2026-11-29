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
test("transfer request uses typed stock locations and never sends valuation",()=>{
  const payload=contract.createRequest("materialTransfers",{requestId:"test-id",fromLocation:"warehouse:7",toLocation:"7",materialId:"9",quantity:"50.125",remarks:" Surplus ",value:99999});
  assert.equal(payload.fromWarehouseId,7);
  assert.equal(payload.toSiteId,7);
  assert.equal(payload.materialId,9);
  assert.equal(payload.quantity,50.125);
  assert.equal(payload.remarks,"Surplus");
  assert.ok(!Object.hasOwn(payload,"fromSiteId"));
  assert.ok(!Object.hasOwn(payload,"toWarehouseId"));
  assert.ok(!Object.hasOwn(payload,"value"));
});
test("transfer table uses server-posted quantities and transit value",()=>{
  const row=contract.mapList("materialTransfers",{items:[{id:1,dispatchedUtc:"2026-11-29T10:00:00Z",fromLocation:"Site A",toLocation:"Warehouse / Main",materialName:"Cement",unit:"Bag",quantity:50,receivedQuantity:48,lostQuantity:0,remainingQuantity:2,remainingValue:700,value:17500,status:"PartiallyReceived",events:[]}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.remaining,2);
  assert.equal(row.remainingValue,700);
  assert.equal(row.value,17500);
  assert.equal(row.number,"MT-000001");
  for(const c of ctx.window.SR_DATA.screens.materialTransfers.columns)assert.ok(Object.hasOwn(row,c.key),c.key);
});
test("dispatch and receipt use separate operations and a stable form request ID",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const client=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.doesNotThrow(()=>new vm.Script(client));
  assert.match(app,/newTransferRequestId/);
  assert.match(app,/requestId:fields.requestId/);
  assert.match(app,/api.receiveMaterialTransfer/);
  assert.match(app,/api.resolveMaterialTransferLoss/);
  assert.match(client,/\/resolve-loss/);
});

test("multi-material voucher sends one shared request and distinct material lines",()=>{
  const payload=contract.createRequest("materialTransfers",{requestId:"voucher-id",fromLocation:"1",toLocation:"warehouse:1",lines:[{materialId:"3",quantity:"10"},{materialId:"4",quantity:"2.125"}]});
  assert.equal(payload.fromSiteId,1);
  assert.equal(payload.toWarehouseId,1);
  assert.equal(payload.lines.length,2);
  assert.equal(payload.lines[1].quantity,2.125);
  assert.ok(!Object.hasOwn(payload,"materialId"));
  const row=contract.mapList("materialTransfers",{items:[{id:10,voucherId:4}],total:1,page:1,pageSize:20}).items[0];
  assert.equal(row.number,"MV-000004");
  assert.equal(row.id,10);
});

test("voucher receipt is a single request with stable material-line request IDs",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const client=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  assert.match(app,/showVoucherReceipt/);
  assert.match(app,/requestId:x.dataset.requestId/);
  assert.match(app,/api.receiveMaterialVoucher\(Number\(fields.voucherId\),\{lines\}\)/);
  assert.match(client,/routes.materialTransfers \+ "\/vouchers\/" \+ id \+ "\/receive"/);
  assert.doesNotThrow(()=>new vm.Script(app));
});
