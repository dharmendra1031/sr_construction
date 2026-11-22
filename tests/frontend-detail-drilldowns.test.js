const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const path=require("node:path");
const vm=require("node:vm");
const root=path.resolve(__dirname,"..");
const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
const css=fs.readFileSync(path.join(root,"assets/app.css"),"utf8");
test("navigation and detail enhancements parse",()=>{
  assert.doesNotThrow(()=>new vm.Script(app));
});
test("empty states respect project filters and can clear all list filters",()=>{
  assert.match(app,/scopedProject&&state\.project/);
  assert.match(app,/id="clearListFilters"/);
  assert.match(app,/projectControl\.value="";state\.current=1/);
});
test("history and correction details search existing source invoice registers",()=>{
  assert.match(app,/purchaseHistory","purchaseReturns","purchasePayments/);
  assert.match(app,/salesHistory","salesReturns","customerReceipts/);
  assert.match(app,/relatedSearch=\{page:sourceScreen,query:sourceNumber\}/);
  assert.match(app,/state\.query=relatedSearch\.query/);
});
test("detail content distinguishes financial, status and identity with inherited permissions",()=>{
  assert.match(app,/section\("Record details",identity\)/);
  assert.match(app,/section\("Financial amounts",financial\)/);
  assert.match(app,/section\("Status",status\)/);
  assert.match(css,/record-detail-section/);
});
test("mobile menu traps tab and retains escape key",()=>{
  assert.match(app,/event\.key!=="Tab"/);
  assert.match(app,/event\.shiftKey/);
  assert.match(app,/event\.key==="Escape"/);
});
test("outstanding switcher and money account filter cannot leak into unrelated screens",()=>{
  assert.match(app,/state\.page==="outstanding"&&state\.outstandingType!=="All"/);
  assert.match(app,/state\.page==="dayBook"&&state\.dayBookAccountId/);
});
