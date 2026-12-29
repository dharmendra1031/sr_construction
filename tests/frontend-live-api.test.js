const assert=require("node:assert/strict");
const test=require("node:test");
const fs=require("node:fs");
const path=require("node:path");
const vm=require("node:vm");

const root=path.resolve(__dirname,"..");
function client(fetchImpl, locationOverrides={}) {
  const window={};
  const location={protocol:"http:",hostname:"localhost",port:"5500",...locationOverrides};
  const context=vm.createContext({window,location,fetch:fetchImpl,URLSearchParams});
  vm.runInContext(fs.readFileSync(path.join(root,"assets/api-contract.js"),"utf8"),context);
  vm.runInContext(fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8"),context);
  return window.SR_API;
}
const reply=(status,body)=>({ok:status>=200&&status<300,status,json:async()=>body});

test("login authorizes list and preserves numeric site filter",async()=>{
  const calls=[];
  const api=client(async(url,options)=>{
    calls.push({url,options});
    return calls.length===1?reply(200,{accessToken:"test-token",user:{role:"Admin"}}):
      reply(200,{items:[],total:0,page:1,pageSize:20});
  });
  await api.login("a@example.com","password");
  await api.list("sites",{projectId:7,page:1,pageSize:20});
  assert.equal(calls[0].options.headers.Authorization,undefined);
  assert.equal(calls[1].options.headers.Authorization,"Bearer test-token");
  assert.match(calls[1].url,/projectId=7/);
  assert.match(calls[1].url,/http:\/\/localhost:5055\/api\/sites/);
});

test("LAN development frontend connects to API on the same host",async()=>{
  const calls=[];
  const api=client(async url=>{
    calls.push(url);
    return reply(200,{accessToken:"test-token",user:{role:"Admin"}});
  },{hostname:"192.168.1.25"});
  await api.login("a@example.com","password");
  assert.equal(calls[0],"http://192.168.1.25:5055/api/auth/login");
});

test("same-origin hosted frontend uses relative API routes",async()=>{
  const calls=[];
  const api=client(async url=>{
    calls.push(url);
    return reply(200,{accessToken:"test-token",user:{role:"Admin"}});
  },{protocol:"https:",hostname:"sr.example.com",port:""});
  await api.login("a@example.com","password");
  await api.list("sites",{projectId:7});
  assert.equal(calls[0],"/api/auth/login");
  assert.equal(calls[1],"/api/sites?projectId=7");
});

test("HTTPS development frontend preserves HTTPS for its API endpoint",async()=>{
  const calls=[];
  const api=client(async url=>{
    calls.push(url);
    return reply(200,{accessToken:"test-token",user:{role:"Admin"}});
  },{protocol:"https:",hostname:"localhost"});
  await api.login("a@example.com","password");
  assert.equal(calls[0],"https://localhost:5055/api/auth/login");
});

test("write methods and conflict errors use API messages",async()=>{
  const calls=[];
  const api=client(async(url,options)=>{
    calls.push({url,options});
    return calls.length===1?reply(200,{accessToken:"token",user:{role:"Admin"}}):
      reply(409,{title:"Supplier code already exists."});
  });
  await api.login("a@example.com","password");
  await assert.rejects(api.save("suppliers",{code:"SUP-1"},12),/Supplier code already exists/);
  assert.equal(calls[1].options.method,"PUT");
  assert.match(calls[1].url,/\/api\/suppliers\/12$/);
});

test("unauthorized request clears bearer token",async()=>{
  const calls=[];
  const api=client(async(url,options)=>{
    calls.push(options.headers.Authorization);
    return calls.length===1?reply(200,{accessToken:"token",user:{role:"Admin"}}):
      reply(401,{message:"Unauthorized"});
  });
  await api.login("a@example.com","password");
  let invalidated=false;
  api.onUnauthorized=()=>{invalidated=true;};
  await assert.rejects(api.list("projects"),/Unauthorized/);
  assert.equal(invalidated,true);
  await assert.rejects(api.list("projects"),/Unauthorized/);
  assert.equal(calls[2],undefined);
});

test("frontend loads API adapters before app and does not persist tokens",()=>{
  const html=fs.readFileSync(path.join(root,"index.html"),"utf8");
  const clientCode=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  const scripts=[...html.matchAll(/<script\b[^>]*\bsrc="([^"]+)"/gi)].map(match=>match[1].split("?")[0]);
  const contractIndex=scripts.indexOf("assets/api-contract.js");
  const clientIndex=scripts.indexOf("assets/api-client.js");
  const appIndex=scripts.indexOf("assets/app.js");
  assert.ok(contractIndex>=0 && clientIndex>contractIndex && appIndex>clientIndex,
    "API contract and client must both load before the app");
  assert.doesNotMatch(clientCode,/localStorage|sessionStorage|document\.cookie/);
  assert.match(html,/id="loginForm"/);
  assert.match(html,/id="appShell" hidden/);
});

test("frontend JavaScript parses and hides preview transactions",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const clientCode=fs.readFileSync(path.join(root,"assets/api-client.js"),"utf8");
  assert.doesNotThrow(()=>new vm.Script(app));
  assert.doesNotThrow(()=>new vm.Script(clientCode));
  assert.match(app,/Object\.values\(screens\)\.forEach\(screen=>\{screen\.rows=\[\]\}\)/);
  assert.match(app,/Module not available yet/);
});

test("validation API preserves per-field error information", async () => {
  const api=client(async(url)=>{
    if(url.includes("/api/auth/login"))
      return reply(200,{accessToken:"token",user:{role:"Admin"}});
    return reply(400,{title:"Validation failed",errors:{
      Code:["Code is required."],StandardRate:["Rate must be positive."]
    }});
  });
  await api.login("user@example.com","password");
  await assert.rejects(api.save("items",{}),error=>{
    assert.equal(error.status,400);
    assert.equal(error.validationErrors.Code[0],"Code is required.");
    assert.equal(error.validationErrors.StandardRate[0],"Rate must be positive.");
    return true;
  });
});

test("master lookups share bounded pagination with report reads",async()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const pagination=app.slice(app.indexOf("async function fetchEveryFilteredRow("),app.indexOf("function reportSnapshot("));
  const options=app.slice(app.indexOf("async function loadActiveOptions("),app.indexOf("function newTransferRequestId()"));
  const api={list:async()=>({items:[],total:1,page:1,pageSize:100})};
  const state={user:{role:"Admin"},page:"purchase"};
  const load=new Function("api","state",pagination+options+"return loadActiveOptions;")(api,state);
  await assert.rejects(load("items"),/response is invalid/);
  const calls=[];
  api.list=async(screen,params)=>{
    calls.push(params);
    return {items:params.page===1?Array.from({length:100},(_,id)=>({id})): [{id:100}],
      total:101,page:params.page,pageSize:100};
  };
  const rows=await load("items");
  assert.equal(rows.length,101);
  assert.equal(calls.length,2);
  assert.equal(calls[0].active,true);
  assert.equal(calls[1].page,2);
  api.list=async(screen,params)=>({items:params.page===1?Array.from({length:100},(_,id)=>({id})):[{id:99}],
    total:101,page:params.page,pageSize:100});
  await assert.rejects(load("items"),/Records changed/);
  api.list=async()=>({items:[{id:1}],total:101,page:1,pageSize:100});
  await assert.rejects(load("items"),/response is invalid/);
  api.list=async()=>({items:[{id:1}],total:1,page:2,pageSize:100});
  await assert.rejects(load("items"),/response is invalid/);
  api.list=async()=>{state.page="sales";return {items:[],total:0,page:1,pageSize:100};};
  await assert.rejects(load("items"),/Loading cancelled/);
});

test("existing financial dashboard cards use one summary request per balance",async()=>{
  const calls=[];
  const api=client(async url=>{calls.push(url);return reply(200,{amount:123.45});});
  assert.equal((await api.financialSummary("outstanding","Customer")).amount,123.45);
  assert.equal((await api.financialSummary("bank","Bank")).amount,123.45);
  assert.match(calls[0],/\/api\/outstanding-report\/summary\?type=Customer$/);
  assert.match(calls[1],/\/api\/money-accounts\/summary\?type=Bank$/);
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.match(app,/api\.financialSummary\(page,type\)/);
  assert.match(app,/amount\("outstanding","Customer"\)/);
  assert.match(app,/amount\("outstanding","Supplier"\)/);
  assert.match(app,/amount\("cash","Cash"\)/);
  assert.match(app,/amount\("bank","Bank"\)/);
  await api.dashboardActivity();
  assert.match(calls[2],/\/api\/dashboard\/activity$/);
});

test("RA issue fetches only its linked customer using the real API contract",async()=>{
  const calls=[];
  const api=client(async url=>{calls.push(url);return reply(200,{id:17,isActive:true});});
  assert.equal((await api.getCustomer(17)).id,17);
  assert.match(calls[0],/\/api\/customers\/17$/);
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  const issue=app.slice(app.indexOf("async function showRaIssueForm("),app.indexOf("async function showReturnSourcePicker("));
  assert.match(issue,/api\.getCustomer\(bill\.projectCustomerId\)/);
  assert.doesNotMatch(issue,/loadActiveOptions\("customers"\)/);
});

test("register debounce invalidates old results and cancels on navigation",()=>{
  const app=fs.readFileSync(path.join(root,"assets/app.js"),"utf8");
  assert.match(app,/clearTimeout\(searchTimer\);requestVersion\+\+;state\.loading=true;table\(\)/);
  assert.match(app,/if\(state\.page!==next\)\{\s*clearTimeout\(searchTimer\)/);
  assert.match(app,/async function loadMaster\(\) \{\s*clearTimeout\(searchTimer\)/);
  assert.match(app,/fetchEveryFilteredRow\("projects",\{\},\(\)=>state\.user===user,false\)/);
});
