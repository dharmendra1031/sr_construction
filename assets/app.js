(function buildApp() {
"use strict";
const data=window.SR_DATA, screens=data.screens, content=document.getElementById("content"), navigation=document.getElementById("primaryNav");
const projectControl=document.getElementById("activeProject");
const projectScopedScreens=new Set(["materialTransfers","sites","opening","valuation","adjustment","siteIssues","purchase","purchaseHistory","purchaseReturns","sales","salesHistory"]);
const recordDrawer=document.getElementById("recordDrawer");
const drawer=bootstrap.Offcanvas.getOrCreateInstance(recordDrawer);
const modal=bootstrap.Modal.getOrCreateInstance(document.getElementById("detailModal"));
const money=new Intl.NumberFormat("en-IN",{style:"currency",currency:"INR",minimumFractionDigits:2,maximumFractionDigits:2});
const number=new Intl.NumberFormat("en-IN",{maximumFractionDigits:3});
const api=window.SR_API, contract=window.SR_API_CONTRACT;
const liveScreens=new Set(Object.keys(contract.routes));
const state={page:"overview",project:"",query:"",status:"",current:1,total:0,loading:false,error:"",user:null,projects:[],editId:null,paymentInvoiceId:null,returnInvoiceId:null,issueRaId:null,creditRaId:null,ledgerCustomerId:null,ledgerCustomerName:"",historyFrom:"",historyTo:"",transferFromAccountId:null,collectRaId:null,allocatePaymentId:null,ledgerSupplierId:null,ledgerSupplierName:"",dayBookAccountId:"",outstandingType:"All",reverseReceiptId:null,reverseSupplierPaymentId:null,site:"",transferTo:"",material:"",historySupplier:"",historyMode:"invoice"};
let requestVersion=0, searchTimer, formRequestVersion=0, formDirty=false, formSaving=false, allowDrawerClose=false;
let relatedSearch=null, pendingStockSite=null, pendingDayBookAccount=null, pendingDashboardFilter=null, pendingDashboardAction=null, pendingDashboardCash=null;
Object.values(screens).forEach(screen=>{screen.rows=[]});
const labels=new Map(data.groups.flatMap(g=>g.items.map(item=>[item[0],{group:g.label,label:item[1]}])));
const tabParent=new Map(Object.entries(data.tabs).flatMap(([parent,tabs])=>tabs.map(([id])=>[id,parent])));
for(const [id,parent] of tabParent){
  if(id!==parent)labels.set(id,{group:labels.get(parent).group,label:screens[id].title});
}
const e=v=>String(v??"").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));
const statusLabels={Unallocated:"Account pending",Funded:"Account updated",InTransit:"In transit",PartiallyReceived:"Partially received"};
function format(value,c){if(value===null||value===undefined||value==="")return "—";if(c.type==="money")return money.format(value);if(c.type==="number")return number.format(value);if(c.type==="percent")return `${number.format(value)}%`;if(c.type==="status"){const klass=String(value).toLowerCase().replace(/[^a-z]/g,"");return `<span class="status ${e(klass)}">${e(statusLabels[value]||value)}</span>`;}return e(value)}
function navigationLink([id,title,icon]){
  return `<a href="#${e(id)}" class="side-link"><i class="bi ${e(icon)}" aria-hidden="true"></i><span>${e(title)}</span></a>`;
}
function renderNavigation(){
  if(navigationRole!==state.user?.role)buildNavigation();
  const previous=navigation.querySelector('[aria-current="page"]');
  const current=navigation.querySelector(`a[href="#${CSS.escape(tabParent.get(state.page)||state.page)}"]`);
  if(previous===current){
    if(current?.closest("details"))current.closest("details").open=true;
    return;
  }
  previous?.removeAttribute("aria-current");
  previous?.classList.remove("active");
  previous?.closest("details")?.classList.remove("has-current");
  if(!current)return; // A bookmark may refer to an authorized, non-daily screen.
  current.setAttribute("aria-current","page");
  current.classList.add("active");
  const group=current.closest("details");
  if(group){
    group.classList.add("has-current");
    group.open=true;
  }
}
const navigationIcons={Customers:"bi-people",Projects:"bi-buildings",Inventory:"bi-box-seam",Purchase:"bi-truck","Sales & Billing":"bi-receipt",Accounts:"bi-bank",Setup:"bi-gear"};
let navigationRole;
function buildNavigation(){
  navigationRole=state.user?.role;
  const groups=data.navigationGroups(navigationRole);
  const overview=groups.flatMap(group=>group.items).find(([id])=>id==="overview");
  navigation.innerHTML=navigationLink(overview)+groups.filter(group=>group.items.some(([id])=>id!=="overview")).map(group=>`
    <details class="nav-group" name="module-navigation">
      <summary class="nav-group-toggle">
        <i class="bi ${navigationIcons[group.label]}" aria-hidden="true"></i>
        <span>${e(group.label)}</span>
        <i class="bi bi-chevron-down nav-chevron" aria-hidden="true"></i>
      </summary>
      <div class="nav-group-links">${group.items.filter(([id])=>id!=="overview").map(navigationLink).join("")}</div>
    </details>`).join("");
}
function renderSectionTabs(){
  const tabs=data.tabs[tabParent.get(state.page)];
  if(!tabs)return;
  const header=content.querySelector(".page-head");
  if(!header)return;
  header.insertAdjacentHTML("afterend",'<nav class="nav nav-tabs mb-3" aria-label="Section views">'+
    tabs.map(([id,label])=>'<a class="nav-link'+(state.page===id?' active':'')+'" href="#'+e(id)+'"'+
      (state.page===id?' aria-current="page"':'')+'>'+e(label)+'</a>').join("")+'</nav>');
}
function head(s,section) {
  const write = canEdit(state.page) && liveScreens.has(state.page) && !!s.action &&
    (state.page!=="materialTransfers" || !state.status);
  const supplierLedger=state.page==="supplierLedger";
  const cashActions=["customerLedger","supplierLedger"].includes(state.page)&&["Admin","Accountant"].includes(state.user?.role) ?
    ["In","Out"].map(direction=>'<button type="button" class="btn '+(direction==="In"?"btn-primary":"btn-outline-primary")+'" data-'+(supplierLedger?"supplier":"customer")+'-cash="'+direction+'" '+((supplierLedger?state.ledgerSupplierId:state.ledgerCustomerId)?"":"disabled")+'>Cash '+direction+'</button>').join("") : "";
  const legacyActions=state.page==="sales"&&!data.billingEnabled ? '<a class="btn btn-outline-secondary" href="#customerReceipts">Previous receipts</a><a class="btn btn-outline-secondary" href="#salesReturns">Previous credits</a>' : "";
  return `<div class="page-head"><div><div class="section-eyebrow">${e(section)}</div><h1 class="page-title">${e(s.title)}</h1><p class="page-subtitle">${e(s.subtitle)}</p></div><div class="page-actions"><!-- <button type="button" class="btn btn-outline-secondary" id="exportButton"><i class="bi bi-download me-2"></i>Export filtered CSV</button> -->${write?`<button type="button" class="btn btn-primary" id="createButton"><i class="bi bi-plus-lg me-2"></i>${e(s.action)}</button>`:""}${cashActions}${legacyActions}</div></div>`;
}
function filtered() {
  return screens[state.page].rows;
}
function table() {
  const s=screens[state.page], rows=filtered(), count=Math.max(1,Math.ceil(state.total/20));
  const result=document.getElementById("results");
  if(!result)return;
  if(state.loading){result.innerHTML='<div class="empty-state">Loading database records…</div>';document.getElementById("pageStatus").textContent="Loading "+s.title+" records.";return;}
  if(state.error){
    document.getElementById("pageStatus").textContent="Unable to load "+s.title+" records.";
    result.innerHTML=`<div class="alert alert-danger m-3" role="alert">${e(state.error)} <button type="button" class="btn btn-outline-danger btn-sm ms-2" id="retryButton">Retry</button></div>`;
    result.querySelector("#retryButton").addEventListener("click",loadMaster);
    return;
  }
  const columns=s.columns.filter(c=>!s.detailOnly?.includes(c.key));
  const start=(state.current-1)*20;
  const scopedProject=projectScopedScreens.has(state.page);
  const filtersActive=Boolean(state.query.trim()||(state.page!=="materialTransfers"&&state.status)||state.historyFrom||state.historyTo||
    (state.page==="outstanding"&&state.outstandingType!=="All")||
    (state.page==="dayBook"&&state.dayBookAccountId)||(scopedProject&&state.project)||
    (state.page==="materialTransfers"&&(state.site||state.transferTo||state.material))||
    (["valuation","purchaseHistory"].includes(state.page)&&(state.site||state.material||state.historySupplier)));
  const chooseLedger=["customerLedger","supplierLedger"].includes(state.page) &&
    !(state.page==="customerLedger"?state.ledgerCustomerId:state.ledgerSupplierId);
  const emptyMessage=chooseLedger?"Select a party above to view its ledger.":
    filtersActive?"No records match the selected filters.":state.page==="materialTransfers"&&state.status==="Pending"?"No materials are pending receipt.":"No records have been posted yet.";
  const clearAction=filtersActive&&!chooseLedger?
    '<button type="button" class="btn btn-sm btn-outline-secondary mt-2" id="clearListFilters">Clear filters</button>':"";
  document.getElementById("pageStatus").textContent=state.total+" "+s.title+" records loaded.";
  const stockPageSummary=state.page==="valuation"
    ? '<div class="border-bottom p-3 small"><strong>Visible stock value (this page): '+
      money.format(rows.reduce((sum,row)=>sum+Number(row.value||0),0))+'</strong> · '+
      rows.filter(row=>row.stockState==="Low").length+' at or below the stock alert limit · '+
      'This subtotal excludes in-transit stock. '+
      '<button type="button" class="btn btn-sm btn-outline-secondary ms-2" id="calculateStockTotal">'+(state.project||state.site?"Total across filtered pages":"Company value including transit")+'</button>'+
      '<span class="d-block mt-2" id="stockFullTotal" role="status" aria-live="polite"></span></div>' : "";
  const issueSummary=state.page==="siteIssues"?'<div class="border-bottom p-3 small">Posted material cost is recorded at issue time. Historical issues without a recorded cost are not estimated. <button type="button" class="btn btn-sm btn-outline-secondary ms-2" id="calculateIssueCost">Total posted issue cost</button><span class="d-block mt-2" id="issueCostTotal" role="status" aria-live="polite"></span></div>':"";
  const pendingReceipts=state.page==="materialTransfers" && state.status==="Pending" && canEdit("materialTransfers");
  result.innerHTML=`${stockPageSummary}${issueSummary}<div class="table-responsive" role="region" tabindex="0" aria-label="${e(s.title)} table; scroll horizontally for more columns"><table class="data-table${state.page==="items"?" material-table":""}" aria-label="${e(s.title)}"><thead><tr>${columns.map(c=>`<th scope="col" class="${["money","number","percent"].includes(c.type)?"text-end":""}">${e(c.label)}</th>`).join("")}<th scope="col" class="details-cell">Details</th></tr></thead><tbody>${rows.length?rows.map((row,index)=>`<tr>${columns.map((c,i)=>`<td class="${i===0?"primary-cell ":""}${["money","number","percent"].includes(c.type)?"numeric-cell":""}">${format(row[c.key],c)}</td>`).join("")}<td class="details-cell"><button type="button" class="row-action" data-record="${index}">View <i class="bi bi-arrow-up-right"></i></button>${pendingReceipts&&row.pendingLineCount>0?` <button type="button" class="btn btn-sm btn-primary" data-receive-record="${index}">Receive</button>`:""}</td></tr>`).join(""):`<tr><td colspan="${columns.length+1}"><div class="empty-state">${e(emptyMessage)}${clearAction}</div></td></tr>`}</tbody></table></div><div class="table-bottom"><span>${state.total?`${start+1}–${start+rows.length}`:"0"} of ${state.total} records</span><div class="table-pages"><button type="button" class="page-number" id="previousPage" ${state.current===1?"disabled":""} aria-label="Previous page">‹</button><span class="mx-2">Page ${state.current} / ${count}</span><button type="button" class="page-number" id="nextPage" ${state.current===count?"disabled":""} aria-label="Next page">›</button></div></div>`;
  result.querySelector("#calculateStockTotal")?.addEventListener("click",calculateFilteredStockTotal);
  result.querySelector("#calculateIssueCost")?.addEventListener("click",calculateIssueCostTotal);
  result.querySelector("#clearListFilters")?.addEventListener("click",clearListFilters);
  result.querySelector("#previousPage").addEventListener("click",()=>{state.current--;loadMaster();});
  result.querySelector("#nextPage").addEventListener("click",()=>{state.current++;loadMaster();});
  result.querySelectorAll("[data-record]").forEach(button=>button.addEventListener("click",()=>{
    const row=rows[Number(button.dataset.record)];
    if(row)details(row,s);
  }));
  result.querySelectorAll("[data-receive-record]").forEach(button=>button.addEventListener("click",()=>{
    const row=rows[Number(button.dataset.receiveRecord)];
    if(!row || state.page!=="materialTransfers" || state.status!=="Pending" || !canEdit("materialTransfers"))return;
    if(row.voucherId)showVoucherReceipt(row.voucherId);
    else if(row.remaining>0)showMaterialTransferForm(row,"receive");
  }));
}
function clearListFilters(){
  clearTimeout(searchTimer);
  state.query="";if(state.page!=="materialTransfers")state.status="";state.historyFrom="";state.historyTo="";
  state.outstandingType="All";state.dayBookAccountId="";state.project="";
  state.site="";state.transferTo="";state.material="";state.historySupplier="";
  projectControl.value="";state.current=1;
  list();
  if(!["customerLedger","supplierLedger"].includes(state.page)||(state.page==="customerLedger"?state.ledgerCustomerId:state.ledgerSupplierId))loadMaster();
}
function list() {
  if(state.page==="purchaseHistory"){
    const history=screens.purchaseHistory;
    history.columns=state.historyMode==="invoice"?history.invoiceColumns:history.materialColumns;
  }
  const s=screens[state.page], report=["materialTransfers","opening","valuation","adjustment","siteIssues","purchaseReturns","purchasePayments","supplierOutstanding","customerLedger","customerReceipts","moneyTransfers","supplierLedger","dayBook"].includes(state.page);
  const filters=["materialTransfers","purchase","supplierOutstanding","sales","salesHistory","purchaseHistory","purchaseReturns","salesReturns","outstanding","purchasePayments","customerReceipts"].includes(state.page)
    ? `<label class="search-box"><i class="bi bi-search"></i><input type="search" id="tableSearch" aria-label="Search records" placeholder="${state.page==="materialTransfers"?"MV- or MT- number, or material":state.page==="purchase"?"Invoice no. or supplier":["sales","salesHistory"].includes(state.page)?"RA bill no. or project or customer":state.page==="purchaseHistory"?"Invoice, supplier or material":state.page==="purchaseReturns"?"Return no., invoice, supplier or material":state.page==="salesReturns"?"Credit or RA bill":state.page==="outstanding"?"Party name or code":state.page==="purchasePayments"?"Supplier, invoice or payment reference":state.page==="customerReceipts"?"Customer, bill or receipt reference":"Supplier name or code"}" value="${e(state.query)}" autocomplete="off"></label><span class="text-secondary small">${state.page==="materialTransfers"?"Project matches either endpoint; transit is not available stock":state.page==="purchase"?"Draft, received and cancelled invoices":state.page==="sales"?"Draft and issued RA bills":state.page==="salesHistory"?"Issued RA bills; credits and receipts adjust outstanding":state.page==="purchaseHistory"?(state.historyMode==="invoice"?"Matching invoices · full invoice values":"Received material lines · returns netted"):state.page==="purchaseReturns"?"Posted vouchers · original location stock and supplier payable reduced":state.page==="salesReturns"?"Credits reduce the bill amount due":state.page==="outstanding"?"Amounts to receive and pay":state.page==="purchasePayments"?"Account pending = Cash/Bank balance not yet updated":state.page==="customerReceipts"?"Recorded customer receipts":"Received invoices less recorded payments"}</span>`
    : report
    ? `<span class="text-secondary small">${({materialTransfers:"Dispatch and receipt register · transit is not available stock",opening:"Posted opening vouchers · one opening per location and material",valuation:"Current stock after movements; weighted-average cost includes opening stock, purchases and returns",adjustment:"Posted physical stock corrections",siteIssues:"Posted material issues to construction work fronts",purchaseReturns:"Posted supplier returns — stock and payable reduced",customerLedger:"Customer: "+e(state.ledgerCustomerName)+" · bills, credits and direct money movements",supplierLedger:"Supplier: "+e(state.ledgerSupplierName)+" · purchases, payments and direct Cash In / Out",dayBook:"Recorded Cash/Bank movements only",purchasePayments:"Account pending = Cash/Bank balance not yet updated",moneyTransfers:"Transfers between your own accounts",customerReceipts:"Receipts and audited reversals · no bank refund is initiated",supplierOutstanding:"Received invoices less payments"})[state.page]}</span>`
    : `<label class="search-box"><i class="bi bi-search"></i><input type="search" id="tableSearch" aria-label="Search records" placeholder="Search records" value="${e(state.query)}" autocomplete="off"></label><select class="toolbar-select" id="statusFilter" aria-label="Filter by status"><option value="">All status</option><option value="Active" ${state.status==="Active"?"selected":""}>Active</option><option value="${state.page==="projects"?"Completed":"Inactive"}" ${["Inactive","Completed"].includes(state.status)?"selected":""}>${state.page==="projects"?"Completed":"Inactive"}</option>${state.page==="projects"?'<option value="Closed"'+(state.status==="Closed"?' selected':'')+'>Closed</option>':""}</select>`;
  const transactionStatuses={purchase:[["Draft","Awaiting materials"],["Received","Received"],["Cancelled","Cancelled"]],sales:[["Draft","Draft"],["Issued","Issued"]],purchasePayments:[["Unallocated","Account pending"],["Funded","Account updated"],["Reversed","Reversed"]]};
  const transactionStatus=transactionStatuses[state.page]
    ? '<label class="small text-secondary">Status <select class="form-select form-select-sm" id="statusFilter"><option value="">All statuses</option>'+transactionStatuses[state.page].map(([id,label])=>'<option value="'+id+'"'+(state.status===id?' selected':'')+'>'+label+'</option>').join("")+'</select></label>' : "";
  const outstandingFilter=state.page==="outstanding"
    ? `<label class="small text-secondary">Party type <select class="form-select form-select-sm" id="outstandingType"><option value="All" ${state.outstandingType==="All"?"selected":""}>All</option><option value="Customer" ${state.outstandingType==="Customer"?"selected":""}>Customers</option><option value="Supplier" ${state.outstandingType==="Supplier"?"selected":""}>Suppliers</option></select></label>`
    : "";
  const stockFilters=["valuation","purchaseHistory"].includes(state.page)
    ? '<label class="small text-secondary">Location <select id="stockSite" class="form-select form-select-sm" aria-label="Filter by stock location"><option value="">Loading locations…</option></select></label>' +
      '<label class="small text-secondary">Material <select id="stockMaterial" class="form-select form-select-sm" aria-label="Filter by material"><option value="">Loading materials…</option></select></label>' +
      (state.project?'<span class="small text-secondary">Project scope: warehouses are excluded. Select All projects to view warehouse stock.</span>':"") +
      (state.page==="purchaseHistory"?'<label class="small text-secondary">Supplier <select id="historySupplier" class="form-select form-select-sm" aria-label="Filter by supplier"><option value="">Loading suppliers…</option></select></label>':"") : "";
  const transferFilters=state.page==="materialTransfers"?
    '<label class="small text-secondary">From <select id="transferFromFilter" class="form-select form-select-sm"><option value="">Loading locations…</option></select></label>'+
    '<label class="small text-secondary">To <select id="transferToFilter" class="form-select form-select-sm"><option value="">Loading locations…</option></select></label>'+
    '<label class="small text-secondary">Material <select id="transferMaterialFilter" class="form-select form-select-sm"><option value="">Loading materials…</option></select></label>':"";
  const historyView=state.page==="purchaseHistory"?'<label class="small text-secondary">View <select class="form-select form-select-sm" id="purchaseHistoryView"><option value="invoice"'+(state.historyMode==="invoice"?' selected':'')+'>Invoice wise</option><option value="material"'+(state.historyMode==="material"?' selected':'')+'>Material wise</option></select></label>':"";
  const ledgerFilter=["customerLedger","supplierLedger"].includes(state.page)
    ? '<label class="small text-secondary">Party <select id="ledgerParty" class="form-select form-select-sm" aria-label="Select party for ledger"><option value="">Loading parties…</option></select></label>' : "";
  const accountFilter=state.page==="dayBook"
    ? '<label class="small text-secondary">Money account <select id="dayBookAccount" class="form-select form-select-sm" aria-label="Filter Day Book by account"><option value="">All accounts</option></select></label>' : "";
  const dateFilters=["purchaseHistory","salesHistory","dayBook"].includes(state.page)
    ? `<label class="small text-secondary">From <input type="date" class="form-control form-control-sm" id="historyFrom" value="${e(state.historyFrom)}"></label><label class="small text-secondary">To <input type="date" class="form-control form-control-sm" id="historyTo" value="${e(state.historyTo)}"></label>`
    : "";
  content.innerHTML=`${head(s,labels.get(state.page)?.group||"Workspace")}<section class="panel"><div class="table-toolbar">${filters}${transactionStatus}${outstandingFilter}${stockFilters}${transferFilters}${historyView}${ledgerFilter}${accountFilter}${dateFilters}<div class="toolbar-spacer"></div><button type="button" class="btn btn-sm btn-outline-secondary" id="resetFilters">Clear filters</button></div><div id="results"></div></section>`;
  renderSectionTabs();
  if(state.page==="materialTransfers"){
    const views=[["","Dispatch Register"],["Pending","Pending Receipt"],["Closed","Completed / Resolved"]];
    content.querySelector(".page-head").insertAdjacentHTML("afterend",
      '<nav class="nav nav-tabs mb-3" aria-label="Transfer register views">'+views.map(([status,label])=>
        '<button type="button" class="nav-link'+(state.status===status?' active':'')+'" data-transfer-view="'+e(status)+'" aria-pressed="'+(state.status===status)+'">'+e(label)+'</button>').join("")+'</nav>');
    content.querySelectorAll("[data-transfer-view]").forEach(button=>button.addEventListener("click",()=>{
      if(state.status===button.dataset.transferView)return;
      clearTimeout(searchTimer);state.status=button.dataset.transferView;state.current=1;
      list();
      content.querySelectorAll("[data-transfer-view]").forEach(tab=>{if(tab.dataset.transferView===state.status)tab.focus();});
      loadMaster();
    }));
  }
  if(state.page==="projects" && state.user?.role==="Admin"){
    const panel=document.createElement("section");
    panel.className="panel p-3 mb-3";
    panel.hidden=true;
    content.querySelector("#results").closest("section").before(panel);
    showLegacyProjectClients(panel);
  }
  document.getElementById("resetFilters").addEventListener("click",clearListFilters);
  document.getElementById("purchaseHistoryView")?.addEventListener("change",event=>{
    state.historyMode=event.target.value;state.current=1;
    list();loadMaster();
  });
  document.getElementById("tableSearch")?.addEventListener("input",event=>{
    state.query=event.target.value;state.current=1;
    // Invalidate the previous results immediately, not after the debounce.
    clearTimeout(searchTimer);requestVersion++;state.loading=true;table();
    const page=state.page,user=state.user;
    searchTimer=setTimeout(()=>{if(state.page===page&&state.user===user)loadMaster();},300);
  });
  for(const [id,key] of [["historyFrom","historyFrom"],["historyTo","historyTo"]]){
    document.getElementById(id)?.addEventListener("change",event=>{
      state[key]=event.target.value;
      state.current=1;
      loadMaster();
    });
  }
  document.getElementById("outstandingType")?.addEventListener("change",event=>{
    state.outstandingType=event.target.value;
    state.current=1;
    loadMaster();
  });
  document.getElementById("statusFilter")?.addEventListener("change",event=>{
    state.status=event.target.value;state.current=1;loadMaster();
  });
  if(["customerLedger","supplierLedger"].includes(state.page))
    populateLedgerParties(state.page);
  if(state.page==="dayBook")populateDayBookAccounts();
  if(["valuation","purchaseHistory"].includes(state.page))populateStockFilters(state.page);
  if(state.page==="materialTransfers")populateTransferFilters();
  document.getElementById("exportButton")?.addEventListener("click",exportCsv);
  content.querySelectorAll("[data-customer-cash]").forEach(button=>
    button.addEventListener("click",()=>showCustomerCashForm(button.dataset.customerCash)));
  content.querySelectorAll("[data-supplier-cash]").forEach(button=>
    button.addEventListener("click",()=>showPartyCashForm(button.dataset.supplierCash,true)));
  document.getElementById("createButton")?.addEventListener("click",()=>{
    if(state.page==="opening")showOpeningForm();
    else if(state.page==="materialTransfers")showMaterialTransferForm();
    else if(state.page==="siteIssues")showSiteIssueVoucherForm();
    else if(state.page==="adjustment")showStockForm();
    else if(state.page==="purchase")showPurchaseDraftForm();
    else if(state.page==="sales")showRaDraftForm();
    else if(["purchaseReturns","purchasePayments","salesReturns","customerReceipts"].includes(state.page))showReturnSourcePicker(state.page);
    else if(state.page==="moneyTransfers")showMoneyTransferForm();
    else if(["cash","bank"].includes(state.page))showMoneyAccountForm();
    else showForm(s);
  });
  table();
}
async function populateTransferFilters(){
  const from=document.getElementById("transferFromFilter"),to=document.getElementById("transferToFilter"),
    material=document.getElementById("transferMaterialFilter");
  const controls=[from,to,material];
  controls.forEach(x=>x.disabled=true);
  const current=()=>state.page==="materialTransfers"&&from.isConnected;
  try{
    const [locations,materials]=await Promise.all([
      loadActiveOptions("stockLocations",{},true),loadActiveOptions("items",{},true)
    ]);
    if(!current())return;
    const options='<option value="">All locations</option>'+locations.map(x=>
      '<option value="'+(x.locationType==="Warehouse"?"warehouse:":"")+x.id+'">'+
        e((x.locationType==="Warehouse"?"Warehouse":x.projectName)+" / "+x.name)+'</option>').join("");
    from.innerHTML=to.innerHTML=options;
    material.innerHTML='<option value="">All materials</option>'+materials.map(x=>
      '<option value="'+x.id+'">'+e(x.code+" · "+x.name)+'</option>').join("");
    for(const [control,key] of [[from,"site"],[to,"transferTo"],[material,"material"]]){
      control.value=state[key];
      control.disabled=false;
      control.addEventListener("change",()=>{state[key]=control.value;state.current=1;loadMaster();});
    }
  }catch(error){
    if(!current())return;
    controls.forEach(x=>x.innerHTML='<option value="">Unable to load filters</option>');
    const notice=document.createElement("span");notice.className="text-danger small";
    notice.setAttribute("role","alert");notice.textContent=error.message;from.after(notice);
  }
}

async function populateStockFilters(page){
  const siteSelect=document.getElementById("stockSite");
  const materialSelect=document.getElementById("stockMaterial");
  const supplierSelect=document.getElementById("historySupplier");
  if(!siteSelect||!materialSelect)return;
  for(const input of [siteSelect,materialSelect,supplierSelect].filter(Boolean))input.disabled=true;
  try{
    const [sites,materials,suppliers]=await Promise.all([
      loadActiveOptions("stockLocations",{},true),
      loadActiveOptions("items",{},true),
      page==="purchaseHistory"?loadActiveOptions("suppliers",{},true):Promise.resolve([])
    ]);
    if(state.page!==page||document.getElementById("stockSite")!==siteSelect)return;
    const visibleSites=sites.filter(x=>!state.project||x.projectId===Number(state.project));
    const locationValue=x=>(x.locationType==="Warehouse"?"warehouse:":"")+x.id;
    siteSelect.innerHTML='<option value="">'+"All locations"+'</option>'+
      visibleSites.map(x=>'<option value="'+locationValue(x)+'">'+e((x.locationType==="Warehouse"?"Warehouse":x.projectName)+" / "+x.name)+'</option>').join("");
    materialSelect.innerHTML='<option value="">All materials</option>'+
      materials.map(x=>'<option value="'+x.id+'">'+e(x.code+" · "+x.name)+'</option>').join("");
    if(supplierSelect){
      supplierSelect.innerHTML='<option value="">All suppliers</option>'+
        suppliers.map(x=>'<option value="'+x.id+'">'+e(x.code+" · "+x.name)+'</option>').join("");
      supplierSelect.value=state.historySupplier;
      supplierSelect.disabled=false;
      supplierSelect.addEventListener("change",()=>{
        state.historySupplier=supplierSelect.value;state.current=1;loadMaster();
      });
    }
    if(state.site&&!visibleSites.some(x=>locationValue(x)===state.site))state.site="";
    siteSelect.value=state.site;materialSelect.value=state.material;
    siteSelect.disabled=false;materialSelect.disabled=false;
    siteSelect.addEventListener("change",()=>{
      state.site=siteSelect.value;state.current=1;loadMaster();
    });
    materialSelect.addEventListener("change",()=>{
      state.material=materialSelect.value;state.current=1;loadMaster();
    });
  }catch(error){
    if(state.page!==page||document.getElementById("stockSite")!==siteSelect)return;
    for(const input of [siteSelect,materialSelect,supplierSelect].filter(Boolean))
      input.innerHTML='<option value="">Unable to load filters</option>';
    const notice=document.createElement("span");notice.className="text-danger small";
    notice.setAttribute("role","alert");notice.textContent=error.message;
    siteSelect.after(notice);
  }
}

async function populateLedgerParties(page){
  const customer=page==="customerLedger",key=customer?"ledgerCustomerId":"ledgerSupplierId";
  const nameKey=customer?"ledgerCustomerName":"ledgerSupplierName";
  const select=document.getElementById("ledgerParty");
  if(!select)return;
  select.disabled=true;
  try{
    const parties=await loadActiveOptions(customer?"customers":"suppliers",{},true);
    if(state.page!==page||document.getElementById("ledgerParty")!==select)return;
    select.innerHTML='<option value="">Select '+(customer?"customer":"supplier")+'</option>'+
      parties.map(p=>'<option value="'+p.id+'">'+e(p.code+" · "+p.name)+'</option>').join("");
    select.value=String(state[key]||"");
    if(state[key]&&!select.value){
      select.insertAdjacentHTML("beforeend",'<option value="'+state[key]+'">'+e(state[nameKey])+'</option>');
      select.value=String(state[key]);
    }
    select.disabled=false;
    if(customer&&pendingDashboardCash){select.focus();select.insertAdjacentHTML("afterend",'<span class="small text-secondary">Select customer to continue.</span>');}
    select.addEventListener("change",()=>{
      state[key]=Number(select.value)||null;
      content.querySelectorAll(customer?"[data-customer-cash]":"[data-supplier-cash]").forEach(button=>button.disabled=!state[key]);
      state[nameKey]=select.selectedIndex>0?
        parties.find(p=>p.id===state[key])?.name||select.selectedOptions[0].text:"";
      state.current=1;state.total=0;screens[page].rows=[];state.error="";
      if(state[key]){loadMaster();if(customer&&pendingDashboardCash){const direction=pendingDashboardCash;pendingDashboardCash=null;showCustomerCashForm(direction);}}
      else {
        // Invalidate pending ledger API requests so clearing a party never
        // leaves the previous party's rows visible after a late response.
        requestVersion++;state.loading=false;table();
      }
    });
  }catch(error){
    if(state.page!==page)return;
    select.innerHTML='<option value="">Unable to load parties</option>';
    const info=document.createElement("span");
    info.className="text-danger small";
    info.textContent=error.message;
    select.after(info);
  }
}
async function populateDayBookAccounts(){
  const select=document.getElementById("dayBookAccount");
  if(!select)return;
  try{
    const [cash,bank]=await Promise.all([
      loadActiveOptions("cash",{type:"Cash"},true),
      loadActiveOptions("bank",{type:"Bank"},true)
    ]);
    if(state.page!=="dayBook"||document.getElementById("dayBookAccount")!==select)return;
    select.innerHTML='<option value="">All accounts</option>'+
      [...cash,...bank].map(item=>'<option value="'+item.id+'">'+
        e(item.code+" · "+item.name)+'</option>').join("");
    select.value=state.dayBookAccountId;
    select.addEventListener("change",()=>{
      state.dayBookAccountId=select.value;state.current=1;loadMaster();
    });
  }catch(error){
    if(state.page!=="dayBook")return;
    select.insertAdjacentHTML("afterend",'<span class="small text-danger">'+e(error.message)+'</span>');
  }
}
function overview() {
  const user=state.user;
  const finance=["Admin","Accountant"].includes(user.role);
  const inventory=["Admin","StoreKeeper","ProjectManager"].includes(user.role);
  const cards=[
    ["projects","Active projects","projects","bi-buildings",{active:true}],
    ...(finance?[
      ["customer","Customer receivables","outstanding","bi-arrow-down-left-circle",{type:"Customer"}],
      ["supplier","Supplier payables","outstanding","bi-arrow-up-right-circle",{type:"Supplier"}],
      ["cash","Cash & Bank balance","cash","bi-wallet2",{}],
      ["month-in","This month · Cash/Bank in","dayBook","bi-download",{}],
      ["month-out","This month · Cash/Bank out","dayBook","bi-upload",{}]
    ]:[["sites","Active sites","sites","bi-geo-alt",{active:true}]])
  ];
  const pending=[
    ...(finance||inventory?[["purchase","Purchase receipts pending","purchase",{status:"Draft"}]]:[]),
    ...(inventory?[["transfers","Pending stock transfers","materialTransfers",{status:"Pending"}]]:[]),
    ...(data.billingEnabled&&["Admin","ProjectManager"].includes(user.role)?[["sales","RA bills awaiting issue","sales",{status:"Draft"}]]:[]),
    ...(finance?[["purchasePayments","Payments awaiting account","purchasePayments",{status:"Unallocated"}]]:[])
  ];
  const linkAttrs=(id,page,params)=>'href="#'+e(page)+'" data-dashboard-id="'+e(id)+'" data-filter-status="'+e(params.status||(params.active?"Active":""))+'" data-filter-type="'+e(params.type||"")+'"';
  const card=([id,label,page,icon,params])=>
    '<a class="dashboard-card dashboard-kpi" '+linkAttrs(id,page,params)+'><span class="dashboard-kpi-label"><i class="bi '+e(icon)+'" aria-hidden="true"></i>'+e(label)+'</span><strong data-dashboard-value="'+e(id)+'" role="status">Loading…</strong><small>View details <i class="bi bi-arrow-right" aria-hidden="true"></i></small></a>';
  const actions=[
    ["projects","New Project","bi-building-add"],
    ["purchase","Purchase","bi-truck"],
    ["siteIssues","Material Issue","bi-box-arrow-up-right"],
    ...(data.billingEnabled?[["sales","RA Bill","bi-receipt"]]:[])
  ].filter(([page])=>canEdit(page)).map(([page,label,icon])=>({page,label,icon,action:"create"}));
  if(finance)actions.push({page:"customerLedger",label:"Cash In",icon:"bi-arrow-down-circle",action:"In"},{page:"customerLedger",label:"Cash Out",icon:"bi-arrow-up-circle",action:"Out"});
  if(!actions.length)actions.push({page:"valuation",label:"View stock",icon:"bi-box-seam",action:"view"});
  content.innerHTML='<div class="page-head dashboard-heading"><div><div class="section-eyebrow">Business overview</div><h1 class="page-title">Dashboard</h1>'+
    '<p class="page-subtitle">All projects · Live recorded activity</p></div><button class="btn btn-outline-secondary" id="refreshDashboard" type="button"><i class="bi bi-arrow-clockwise me-1" aria-hidden="true"></i>Refresh</button></div>'+
    '<section id="dashboardSummary" aria-label="Current business summary"><div class="dashboard-grid dashboard-kpis">'+cards.map(card).join("")+'</div>'+
    '<section class="dashboard-panel dashboard-quick"><div class="dashboard-panel-head"><h2>Quick actions</h2></div><div class="dashboard-actions">'+actions.map(({page,label,icon,action})=>'<a class="dashboard-action" href="#'+e(page)+'" data-dashboard-action="'+e(action)+'"><i class="bi '+e(icon)+'" aria-hidden="true"></i><span>'+e(label)+'</span><i class="bi bi-chevron-right ms-auto" aria-hidden="true"></i></a>').join("")+'</div></section>'+
    (finance?'<div class="dashboard-columns"><section class="dashboard-panel"><div class="dashboard-panel-head"><h2>Cash flow</h2><span id="dashboardPeriod" class="text-secondary small">This month</span></div><div id="dashboardChart" class="dashboard-loading">Loading cash flow…</div><p class="dashboard-note">Cash/Bank movements only. Internal transfers excluded; outflows are not necessarily accounting expenses.</p></section>'+
      '<section class="dashboard-panel"><div class="dashboard-panel-head"><h2>Pending work</h2></div><div id="dashboardPending">'+pending.map(([id,label,page,params])=>'<a class="dashboard-pending-row" '+linkAttrs(id,page,params)+'><span>'+e(label)+'</span><strong data-dashboard-value="'+e(id)+'" role="status">…</strong></a>').join("")+'<p id="dashboardNoPending" class="dashboard-note" hidden>No pending items.</p></div></section></div>'+
      '<section class="dashboard-panel"><div class="dashboard-panel-head"><h2>Project activity</h2><span class="text-secondary small">This month · top 6 with recorded activity</span></div><div id="dashboardProjects" class="dashboard-loading">Loading projects…</div><p class="dashboard-note">Receipts and funded supplier payments are net of reversals. Customer cash with no selected project and warehouse purchases are not allocated. Material issues use recorded cost only.</p></section>'+
      '<section class="dashboard-panel"><div class="dashboard-panel-head"><h2>Recent transactions</h2><a class="small" href="#dayBook">Day Book <i class="bi bi-arrow-right" aria-hidden="true"></i></a></div><div id="dashboardRecent" class="dashboard-loading">Loading transactions…</div></section>':
      '<section class="dashboard-panel"><div class="dashboard-panel-head"><h2>Pending work</h2></div><div id="dashboardPending">'+pending.map(([id,label,page,params])=>'<a class="dashboard-pending-row" '+linkAttrs(id,page,params)+'><span>'+e(label)+'</span><strong data-dashboard-value="'+e(id)+'" role="status">…</strong></a>').join("")+'<p id="dashboardNoPending" class="dashboard-note" hidden>No pending items.</p></div></section>')+'</section>';
  const dashboard=content.querySelector("#dashboardSummary");
  const stillCurrent=()=>dashboard.isConnected&&state.user===user&&state.page==="overview";
  const value=(id,text)=>{
    const target=dashboard.querySelector('[data-dashboard-value="'+id+'"]');
    if(stillCurrent()&&target)target.textContent=text;
    return target;
  };
  const count=async (page,params)=>{
    const response=await api.list(page,{...params,page:1,pageSize:1});
    if(!Number.isInteger(response.total)||response.total<0)throw new Error("Invalid count");
    return response.total;
  };
  const show=async (id,load,format)=>{try{value(id,format(await load()));}catch{value(id,"Unavailable");}};
  const amount=async (page,type)=>{
    const summary=await api.financialSummary(page,type);
    if(typeof summary?.amount!=="number"||!Number.isSafeInteger(Math.round(summary.amount*100)))throw new Error("Invalid balance");
    return summary.amount;
  };
  show("projects",()=>count("projects",{active:true}),number.format.bind(number));
  if(!finance)show("sites",()=>count("sites",{active:true}),number.format.bind(number));
  if(finance){
    show("customer",()=>amount("outstanding","Customer"),money.format.bind(money));
    show("supplier",()=>amount("outstanding","Supplier"),money.format.bind(money));
    show("cash",async()=>{const balances=await Promise.all([amount("cash","Cash"),amount("bank","Bank")]);return balances[0]+balances[1];},money.format.bind(money));
    api.dashboardActivity().then(activity=>{
      if(!stillCurrent())return;
      value("month-in",money.format(activity.moneyIn));value("month-out",money.format(activity.moneyOut));
      dashboard.querySelector("#dashboardPeriod").textContent=activity.from+" – "+activity.to;
      for(const id of ["month-in","month-out"]){
        const link=dashboard.querySelector('[data-dashboard-id="'+id+'"]');link.dataset.from=activity.from;link.dataset.to=activity.to;
      }
      // A simple week-by-week chart from server daily totals; no chart library.
      const weeks=[];
      for(let i=0;i<activity.days.length;i+=7){
        const part=activity.days.slice(i,i+7);
        weeks.push({label:part[0].date.slice(8)+"–"+part.at(-1).date.slice(8),in:part.reduce((s,d)=>s+d.moneyIn,0),out:part.reduce((s,d)=>s+d.moneyOut,0)});
      }
      const max=Math.max(1,...weeks.flatMap(w=>[w.in,w.out]));
      const chart=dashboard.querySelector("#dashboardChart");
      chart.classList.remove("dashboard-loading");
      chart.innerHTML='<div class="dashboard-chart-legend"><span><i class="chart-in"></i>Cash in</span><span><i class="chart-out"></i>Cash out</span></div>'+
        weeks.map(w=>'<div class="dashboard-chart-row"><span>'+e(w.label)+'</span><div><div class="dashboard-plot"><i class="chart-in" style="width:'+Math.max(0,w.in/max*100)+'%"></i></div><div class="dashboard-plot"><i class="chart-out" style="width:'+Math.max(0,w.out/max*100)+'%"></i></div></div><div class="dashboard-chart-amounts"><span>'+e(money.format(w.in))+'</span><span>'+e(money.format(w.out))+'</span></div></div>').join("");
      const project=dashboard.querySelector("#dashboardProjects");project.classList.remove("dashboard-loading");
      project.innerHTML=activity.projects.length?'<div class="table-responsive"><table class="data-table dashboard-table"><thead><tr><th>Project</th><th class="text-end">Net receipts</th><th class="text-end">Net supplier payments</th><th class="text-end">Material issue cost</th></tr></thead><tbody>'+
        activity.projects.map(p=>'<tr><td>'+e(p.name)+'</td><td class="numeric-cell">'+e(money.format(p.netReceipts))+'</td><td class="numeric-cell">'+e(money.format(p.netSupplierPayments))+'</td><td class="numeric-cell">'+e(money.format(p.knownMaterialIssueCost))+(p.unvaluedIssueLines?'<small class="d-block text-danger">Known only · '+e(p.unvaluedIssueLines)+' missing</small>':"")+'</td></tr>').join("")+'</tbody></table></div>':'<p class="dashboard-note">No project-linked entries for this month.</p>';
      const recent=dashboard.querySelector("#dashboardRecent");recent.classList.remove("dashboard-loading");
      recent.innerHTML=activity.recent.length?'<div class="table-responsive"><table class="data-table dashboard-table"><thead><tr><th>Date</th><th>Transaction</th><th>Reference</th><th class="text-end">Cash/Bank in</th><th class="text-end">Cash/Bank out</th></tr></thead><tbody>'+activity.recent.map(r=>'<tr><td>'+e(r.date)+'</td><td>'+e(r.kind)+'</td><td>'+e(r.reference||"—")+'</td><td class="numeric-cell">'+e(money.format(r.moneyIn))+'</td><td class="numeric-cell">'+e(money.format(r.moneyOut))+'</td></tr>').join("")+'</tbody></table></div>':'<p class="dashboard-note">No recorded cash movements for this month.</p>';
    }).catch(()=>{
      if(!stillCurrent())return;value("month-in","Unavailable");value("month-out","Unavailable");
      for(const id of ["dashboardChart","dashboardProjects","dashboardRecent"])dashboard.querySelector("#"+id).textContent="Unable to load activity. Refresh to retry.";
    });
  }
  Promise.all(pending.map(async([id,,page,params])=>{
    try{
      const n=await count(page,params),target=value(id,number.format(n));
      if(stillCurrent()&&target)target.closest("a").hidden=n===0;
    }catch{value(id,"Unavailable");}
  })).then(()=>{
    if(stillCurrent())dashboard.querySelector("#dashboardNoPending").hidden=pending.some(([id])=>!dashboard.querySelector('[data-dashboard-id="'+id+'"]').hidden);
  });
  dashboard.addEventListener("click",event=>{
    const action=event.target.closest("[data-dashboard-action]");
    if(action&&!event.ctrlKey&&!event.metaKey&&!event.shiftKey&&!event.altKey){
      const page=action.hash.slice(1);pendingDashboardAction={page,action:action.dataset.dashboardAction};
      pendingDashboardFilter={page,status:"",type:""};
      return;
    }
    const link=event.target.closest("[data-dashboard-id]");
    if(!link||event.ctrlKey||event.metaKey||event.shiftKey||event.altKey)return;
    pendingDashboardFilter={page:link.hash.slice(1),status:link.dataset.filterStatus,type:link.dataset.filterType,from:link.dataset.from,to:link.dataset.to};
  });
  content.querySelector("#refreshDashboard").addEventListener("click",overview);
}
function afterDetailsClose(action) {
  const page=state.page;
  const route=location.hash;
  document.getElementById("detailModal").addEventListener("hidden.bs.modal",()=>{
    if(state.user && state.page===page && location.hash===route)action();
  },{once:true});
  modal.hide();
}
function details(r,s) {
  document.getElementById("detailModalTitle").textContent=s.title;
  const section=(label,fields)=>fields.length?
    '<section class="record-detail-section" aria-label="'+e(label)+'"><h3 class="h6 mb-3">'+e(label)+
    '</h3><div class="detail-grid">'+fields.map(c=>
      '<div class="detail-cell"><label>'+e(c.label)+'</label><strong>'+format(r[c.key],c)+
      '</strong></div>').join("")+'</div></section>':"";
  const financial=s.columns.filter(c=>c.type==="money");
  const status=s.columns.filter(c=>c.type==="status");
  const identity=s.columns.filter(c=>c.type!=="money"&&c.type!=="status");
  const context=state.page==="valuation"?"Current calculated stock balance":
    state.page==="supplierOutstanding"?"Derived supplier outstanding":
    state.page==="sites"?"Project: "+(r.project||"—"):
    (r.number||r.reference||r.code||"");
  document.getElementById("detailModalBody").innerHTML=
    '<div class="detail-banner"><strong>'+e(r.name||r.site||r.number||r.code||r.reference||s.title)+
    '</strong><span>'+e(context)+'</span></div>'+
    section("Record details",identity)+section("Financial amounts",financial)+section("Status",status);
  if(state.page==="adjustment" && r.lines?.length){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<h3 class="h6 mt-3">Adjusted materials</h3><div class="table-responsive"><table class="table table-sm"><thead><tr><th>Material</th><th>Unit</th><th>Book</th><th>Physical</th><th>Difference</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.materialName)+'</td><td>'+e(x.unit)+'</td><td>'+number.format(x.bookQuantity)+'</td><td>'+number.format(x.physicalQuantity)+'</td><td>'+number.format(x.difference)+'</td></tr>').join("")+'</tbody></table></div>');
  }
  if(state.page==="opening" && r.lines?.length){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<h3 class="h6 mt-3">Opening materials</h3><div class="table-responsive"><table class="table table-sm"><thead><tr><th>Material</th><th>Quantity</th><th>Unit</th><th>Unit cost</th><th>Value</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.materialName)+'</td><td>'+number.format(x.quantity)+'</td><td>'+e(x.unit)+'</td><td>'+money.format(x.unitCost)+'</td><td>'+money.format(x.value)+'</td></tr>').join("")+'</tbody></table></div>');
  }
  if(state.page==="siteIssues" && r.lines?.length){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<h3 class="h6 mt-4">Issued materials</h3><div class="table-responsive"><table class="table table-sm small"><thead><tr><th>Material</th><th>Issue qty</th><th>Unit</th><th>Balance after</th><th>Posted cost</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.materialName)+'</td><td>'+number.format(x.quantity)+'</td><td>'+e(x.unit)+'</td><td>'+number.format(x.balanceAfter)+'</td><td>'+(x.issueCost==null?"—":money.format(x.issueCost))+'</td></tr>').join("")+'</tbody></table></div>');
  }
  if(state.page==="purchaseReturns" && r.lines?.length){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<p class="small mt-3">Reason: '+e(r.reason||"—")+'</p><h3 class="h6">Returned materials</h3><div class="table-responsive"><table class="table table-sm small"><thead><tr><th>Material</th><th>Quantity</th><th>Unit</th><th>Credit</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.materialName)+'</td><td>'+number.format(x.quantity)+'</td><td>'+e(x.unit)+'</td><td>'+money.format(x.amount)+'</td></tr>').join("")+'</tbody></table></div>');
  }
  if(state.page==="purchase" && Array.isArray(r.lines)){
    const returned=r.returnedAmount||0;
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<div class="row g-2 mt-3" aria-label="Purchase invoice amounts">' +
      [['Invoice value',r.amount],['Returned',returned],
       ['After returns',r.amount-returned],['Supplier outstanding',r.balance]]
        .map(([label,value])=>'<div class="col-6 col-md-3"><div class="border rounded p-2 h-100">' +
          '<div class="small text-secondary">'+e(label)+'</div>' +
          '<strong>'+money.format(value??0)+'</strong></div></div>').join("") +
      '</div>');
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      `<h3 class="h6 mt-4">Invoice lines</h3><div class="table-responsive"><table class="table table-sm small"><thead><tr><th>Material</th><th>Quantity</th><th>Returned</th><th>Returnable</th><th>Rate</th><th>Amount</th></tr></thead><tbody>${r.lines.map(line=>`<tr><td>${e(line.materialName)} (${e(line.unit)})</td><td>${number.format(line.quantity)}</td><td>${number.format(line.returnedQuantity||0)}</td><td>${number.format(line.returnableQuantity??line.quantity)}</td><td>${money.format(line.unitPrice)}</td><td>${money.format(line.amount)}</td></tr>`).join("")}</tbody></table></div><p class="text-secondary small">${r.status==="Cancelled"?"Cancelled — no stock or supplier payable posted.":r.status==="Draft"?"Draft — no material receipt or supplier payable posted.":"Received — stock and supplier payable updated. Returns: "+money.format(r.returnedAmount)} </p>`);
  }
  if(state.page==="purchasePayments"){
    const stage=r.status==="Unallocated"
      ?"Recorded payment: supplier payable has been reduced, but no Cash/Bank account has been debited. Fund this payment from an account to record the book movement."
      :r.status==="Funded"
        ?"Funded payment: supplier dues reduced and Cash/Bank debited. No external bank payment is executed."
        :"Reversed payment: supplier payable was restored. Any linked Cash/Bank funding correction is recorded in the reversal.";
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<section class="border rounded p-3 mt-3" aria-label="Supplier payment lifecycle">' +
      '<h3 class="h6 mb-2">Payment and funding status</h3>' +
      '<p class="small mb-0">'+e(stage)+'</p></section>');
  }
  if(state.page==="purchaseHistory"){
    if(r.lines?.length)document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<h3 class="h6 mt-3">Invoice materials</h3><div class="table-responsive"><table class="table table-sm"><thead><tr><th>Material</th><th>Purchased</th><th>Returned</th><th>Net qty</th><th>Net value</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.materialName+" ("+x.unit+")")+'</td><td>'+number.format(x.quantity)+'</td><td>'+number.format(x.returnedQuantity)+'</td><td>'+number.format(x.netQuantity)+'</td><td>'+money.format(x.netAmount)+'</td></tr>').join("")+'</tbody></table></div>');
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      `<p class="small text-secondary mt-3">Gross material value: ${money.format(r.gross)}. Returned: ${money.format(r.returnedAmount)}. Net: ${money.format(r.amount)}. Amount is based on the supplier invoice rate, not a cash ledger.</p>`);
  }
  if(["sales","salesHistory"].includes(state.page) && Array.isArray(r.lines)){
    if(r.status==="Issued"){
      const credits=r.creditedAmount||0;
      const received=Math.max(0,Math.round((r.amount-credits-(r.balance??0))*100)/100);
      document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
        '<div class="row g-2 mt-3" aria-label="Sales invoice amounts">' +
        [['Invoice value',r.amount],['Credits',credits],
         ['Receipts',received],['Still due',r.balance]]
          .map(([label,value])=>'<div class="col-6 col-md-3"><div class="border rounded p-2 h-100">' +
            '<div class="small text-secondary">'+e(label)+'</div>' +
            '<strong>'+money.format(value??0)+'</strong></div></div>').join("") +
        '</div>');
    }
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      `<p class="small text-secondary mt-3">Period: ${e(r.periodStart)} to ${e(r.periodEnd)}</p><h3 class="h6">Measured work</h3><div class="table-responsive"><table class="table table-sm small"><thead><tr><th>Description</th><th>Qty</th><th>Unit</th><th>Rate</th><th>Amount</th></tr></thead><tbody>${r.lines.map(line=>`<tr><td>${e(line.description)}</td><td>${number.format(line.quantity)}</td><td>${e(line.unit)}</td><td>${money.format(line.rate)}</td><td>${money.format(line.amount)}</td></tr>`).join("")}</tbody></table></div><p class="text-secondary small">${r.status==="Draft"?"Draft only. The customer does not owe this amount yet.":"Issued to "+e(r.customer)+". Credits: "+money.format(r.creditedAmount)+". Open after allocated receipts: "+money.format(r.balance)+"."}</p>`);
  }
  const footer=document.querySelector("#detailModal .modal-footer");
  footer.querySelectorAll(".master-action").forEach(x=>x.remove());
  if(state.page==="materialTransfers"){
    const lines=r.lines?.length?r.lines:[r],pending=lines.filter(x=>x.remaining>0);
    const canReceive=canEdit("materialTransfers"),canResolve=canReceive&&state.user?.role==="Admin";
    const body=document.getElementById("detailModalBody");
    body.insertAdjacentHTML("beforeend",
      '<p class="small text-secondary mt-3">Dispatch remarks: '+e(r.remarks||"—")+'</p>'+
      '<div class="small mb-2">Received value: '+money.format(r.receivedValue??0)+' · Resolved loss: '+money.format(r.lossValue??0)+'</div>'+
      '<h3 class="h6 mt-3">Voucher materials</h3><div class="table-responsive"><table class="table table-sm small align-middle"><thead><tr><th>Material</th><th>Sent</th><th>Received</th><th>Loss</th><th>Pending</th><th>Transit value</th><th>Value</th><th>Status</th>'+(canResolve?'<th>Action</th>':'')+'</tr></thead><tbody>'+
      lines.map((x,i)=>'<tr><td>'+e(x.material)+'</td><td>'+number.format(x.qty)+'</td><td>'+number.format(x.received)+'</td><td>'+number.format(x.lost)+'</td><td>'+number.format(x.remaining)+'</td><td>'+money.format(x.remainingValue)+'</td><td>'+money.format(x.value)+'</td><td>'+format(x.status,{type:"status"})+'</td>'+
        (canResolve?'<td>'+(x.remaining>0?'<button type="button" class="btn btn-sm btn-outline-danger" data-transfer-loss="'+i+'">Resolve loss</button>':'—')+'</td>':'')+'</tr>').join("")+'</tbody></table></div>'+
      '<h3 class="h6 mt-3">Receipt and discrepancy history</h3>'+
      (lines.some(x=>x.events.length)?'<div class="table-responsive"><table class="table table-sm small"><thead><tr><th>Posted</th><th>Material</th><th>Action</th><th>Quantity</th><th>Value</th><th>Remarks</th></tr></thead><tbody>'+
        lines.flatMap(x=>x.events.map(event=>({...event,material:x.material}))).sort((a,b)=>a.postedUtc.localeCompare(b.postedUtc)||a.id-b.id).map(x=>'<tr><td>'+e(new Date(x.postedUtc).toLocaleString("en-IN"))+'</td><td>'+e(x.material)+'</td><td>'+e(x.kind)+'</td><td>'+number.format(x.quantity)+'</td><td>'+money.format(x.value)+'</td><td>'+e(x.remarks)+'</td></tr>').join("")+
        '</tbody></table></div>':'<p class="small text-secondary">No receipts or discrepancy resolutions posted.</p>'));
    body.querySelectorAll("[data-transfer-loss]").forEach(button=>button.addEventListener("click",()=>afterDetailsClose(()=>showMaterialTransferForm(lines[Number(button.dataset.transferLoss)],"loss"))));
    if(pending.length&&canReceive){
      if(r.voucherId){
        footer.insertAdjacentHTML("beforeend",'<button type="button" class="btn btn-primary master-action" id="receiveVoucher">Receive pending materials</button>');
        footer.querySelector("#receiveVoucher").addEventListener("click",()=>afterDetailsClose(()=>showVoucherReceipt(r.voucherId)));
      }else{
        footer.insertAdjacentHTML("beforeend",'<button type="button" class="btn btn-primary master-action" id="receiveTransfer">Receive material</button>');
        footer.querySelector("#receiveTransfer").addEventListener("click",()=>afterDetailsClose(()=>showMaterialTransferForm(pending[0],"receive")));
      }
    }
  }
  const supplierId=state.page==="supplierOutstanding"?r.id:
    state.page==="purchase"?r.supplierId:null;
  const customerId=["sales","salesHistory"].includes(state.page) &&
    r.status==="Issued"?r.customerId:null;
  const sourceScreen=["purchaseHistory","purchaseReturns","purchasePayments","supplierLedger"].includes(state.page)?"purchase":
    ["salesHistory","salesReturns","customerReceipts"].includes(state.page)||state.page==="customerLedger"&&r.raBillNumber?"sales":null;
  const sourceNumber=["purchaseHistory","salesHistory"].includes(state.page)?
    r.number:state.page==="supplierLedger"?r.invoice:
    state.page==="customerReceipts"?r.number:state.page==="customerLedger"?r.raBillNumber:r.reference;
  if(sourceScreen&&sourceNumber){
    const button=document.createElement("button");
    button.type="button";button.className="btn btn-outline-primary master-action";
    button.id="findSourceInvoice";
    button.textContent=state.page==="customerLedger"?"View previous bill":"Find source invoice";
    footer.appendChild(button);
    button.addEventListener("click",()=>{
      relatedSearch={page:sourceScreen,query:sourceNumber};
      // Document references are global; an old project filter must not hide the source.
      state.project="";projectControl.value="";
      modal.hide();
      if(location.hash==="#"+sourceScreen)render();
      else location.hash="#"+sourceScreen;
    });
  }
  if(supplierId||customerId){
    const customer=!!customerId;
    const button=document.createElement("button");
    button.type="button";
    button.className="btn btn-outline-primary master-action";
    button.id="partyLedgerLink";
    button.textContent=customer?"Customer ledger":"Supplier ledger";
    footer.appendChild(button);
    button.addEventListener("click",()=>{
      if(customer){
        state.ledgerCustomerId=customerId;
        state.ledgerCustomerName=r.customer;
      }else{
        state.ledgerSupplierId=supplierId;
        state.ledgerSupplierName=r.supplier||r.name;
      }
      const target=customer?"customerLedger":"supplierLedger";
      modal.hide();
      location.hash="#"+target;
      if(state.page===target)render();
    });
  }

  if(data.taxEnabled && ["purchase","sales"].includes(state.page) &&
     ["Admin","Accountant"].includes(state.user?.role) &&
     r.status===(state.page==="purchase"?"Received":"Issued")){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="reviewInvoiceTax">Review GST/TDS</button>');
    footer.querySelector("#reviewInvoiceTax").addEventListener("click",()=>{
      const type=state.page==="purchase"?"Purchase":"RaBill";
      modal.hide();
      window.SR_INVOICE_TAX.openDocument(type,r.id,r.number);
    });
  }
  if(["projects","sites","warehouses","items","suppliers","customers"].includes(state.page) && canEdit(state.page)){
    const projectMaster=state.page==="projects", completed=projectMaster&&r.status==="Completed", closed=projectMaster&&r.status==="Closed";
    if(!completed&&!closed)footer.insertAdjacentHTML("beforeend",'<button type="button" class="btn btn-outline-primary master-action" id="editRecord">Edit</button>');
    if(!closed&&(!completed||state.user?.role==="Admin"))footer.insertAdjacentHTML("beforeend",`<button type="button" class="btn btn-outline-secondary master-action" id="statusRecord">${projectMaster?(completed?"Reopen project":"Complete project"):(r.status==="Active"?"Deactivate":"Activate")}</button>`);
    footer.querySelector("#editRecord")?.addEventListener("click",()=>{afterDetailsClose(()=>showForm(s,r));});
    footer.querySelector("#statusRecord")?.addEventListener("click",async()=>{
      const button=footer.querySelector("#statusRecord");button.disabled=true;
      try {
        await api.setStatus(state.page,r.id,r.status!=="Active");
        modal.hide();toast("Status updated.");await refreshAfterSave(state.page);
      } catch(error) {
        if(["sites","warehouses","suppliers"].includes(state.page)){
          const body=document.getElementById("detailModalBody");
          let note=body.querySelector("#siteStatusError");
          if(!note){note=document.createElement("p");note.id="siteStatusError";note.className="alert alert-danger mt-3 mb-0";note.setAttribute("role","alert");body.append(note);}
          note.textContent=error.message;
        }else toast(error.message);
        button.disabled=false;
      }
    });
  }
  if(state.page==="projects"){
    footer.insertAdjacentHTML("beforeend",'<button type="button" class="btn btn-outline-primary master-action" id="projectSitesLink">View project sites</button>');
    footer.querySelector("#projectSitesLink").addEventListener("click",()=>{
      state.project=String(r.id);projectControl.value=state.project;
      modal.hide();
      location.hash="#sites";
    });
  }
  if(state.page==="projects"&&state.user?.role==="Admin"){
    const button=document.createElement("button");
    button.type="button";button.id="reviewProjectClosing";button.className="btn btn-outline-primary master-action";
    button.textContent="Closing review";
    footer.appendChild(button);
    button.addEventListener("click",()=>showProjectClosingReview(r,button));
  }
  if(["cash","bank"].includes(state.page) &&
     ["Admin","Accountant"].includes(state.user?.role)){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-secondary master-action" id="statusAccount">'+(r.status==="Active"?"Deactivate":"Activate")+'</button>');
    footer.querySelector("#statusAccount").addEventListener("click",async()=>{
      const button=footer.querySelector("#statusAccount");button.disabled=true;
      try{
        await api.setStatus(state.page,r.id,r.status!=="Active");
        modal.hide();toast("Account status updated.");await refreshAfterSave(state.page);
      }catch(error){toast(error.message);button.disabled=false;}
    });
    if(r.status==="Active" && r.balance>0){
      footer.insertAdjacentHTML("beforeend",
        '<button type="button" class="btn btn-primary master-action" id="transferAccount">Transfer funds</button>');
      footer.querySelector("#transferAccount").addEventListener("click",()=>{
        afterDetailsClose(()=>showMoneyTransferForm(r));
      });
    }
  }
  if(state.page==="customerReceipts" && r.lines?.length){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<h3 class="h6 mt-3">Bill allocations</h3><div class="table-responsive"><table class="table table-sm"><thead><tr><th>RA bill</th><th>Amount received</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.raBillNumber)+'</td><td>'+money.format(x.amount)+'</td></tr>').join("")+'</tbody></table></div>');
  }
  if(state.page==="customerReceipts" && r.status==="Recorded" &&
     state.user?.role==="Admin"){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-danger master-action" id="reverseReceipt">Reverse receipt</button>');
    footer.querySelector("#reverseReceipt").addEventListener("click",()=>{
      afterDetailsClose(()=>showReceiptReversalForm(r));
    });
  }
  if(state.page==="customerReceipts" && r.status==="Reversed"){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      `<p class="small text-secondary mt-3">Reversed on ${e(r.reversalDate)}. Reason: ${e(r.reversalReason)}</p>`);
  }
  if(state.page==="suppliers"){
    if(r.balance==null)document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",'<p class="small text-secondary mt-2 mb-0">Outstanding is calculated from received invoices, returns and payments. Open Supplier ledger for the current balance.</p>');
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="supplierStatement">Supplier ledger</button>');
    footer.querySelector("#supplierStatement").addEventListener("click",()=>{
      state.ledgerSupplierId=r.id;state.ledgerSupplierName=r.name;
      modal.hide();location.hash="#supplierLedger";
      if(state.page==="supplierLedger")render();
    });
  }
  if(["cash","bank"].includes(state.page)&&r.id){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="accountDayBook">View account Day Book</button>');
    footer.querySelector("#accountDayBook").addEventListener("click",()=>{
      pendingDayBookAccount=String(r.id);
      modal.hide();location.hash="#dayBook";
    });
  }
  if(state.page==="sites"&&r.id&&r.projectId){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="siteStockLink">View site stock</button>');
    footer.querySelector("#siteStockLink").addEventListener("click",()=>{
      state.project=String(r.projectId);projectControl.value=state.project;
      pendingStockSite=r.id;
      modal.hide();location.hash="#valuation";
    });
  }
  if(state.page==="warehouses"&&r.id){
    footer.insertAdjacentHTML("beforeend",'<button type="button" class="btn btn-outline-primary master-action" id="warehouseStockLink">View warehouse stock</button>');
    footer.querySelector("#warehouseStockLink").addEventListener("click",()=>{
      state.project="";projectControl.value="";
      pendingStockSite="warehouse:"+r.id;
      modal.hide();location.hash="#valuation";
    });
  }
  if(state.page==="bank"&&data.bankReconciliationEnabled){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="reconcileBank">Open reconciliation</button>');
    footer.querySelector("#reconcileBank").addEventListener("click",()=>{
      modal.hide();location.hash="#bankReconciliation";
    });
  }
  if(state.page==="outstanding"){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="partyStatement">View party statement</button>');
    footer.querySelector("#partyStatement").addEventListener("click",()=>{
      if(r.type==="Customer"){
        state.ledgerCustomerId=r.partyId;state.ledgerCustomerName=r.party;
      }else{
        state.ledgerSupplierId=r.partyId;state.ledgerSupplierName=r.party;
      }
      const target=r.type==="Customer"?"customerLedger":"supplierLedger";
      modal.hide();location.hash="#"+target;
      if(state.page===target)render();
    });
  }
  if(state.page==="customers"){
    if(r.balance==null)document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",'<p class="small text-secondary mt-2 mb-0">Receivables are calculated from posted bills, credits and receipts. Open Billing statement for the current balance.</p>');
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="customerStatement">Billing statement</button>');
    footer.querySelector("#customerStatement").addEventListener("click",()=>{
      state.ledgerCustomerId=r.id;
      state.ledgerCustomerName=r.name;
      modal.hide();
      location.hash="#customerLedger";
      if(state.page==="customerLedger")render();
    });
  }
  if(state.page==="sales" && r.status==="Issued" &&
     ["Admin","Accountant"].includes(state.user?.role) && r.balance>0){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-primary master-action" id="collectCustomerPayment">Record receipt</button>');
    footer.querySelector("#collectCustomerPayment").addEventListener("click",()=>{
      afterDetailsClose(()=>showCustomerReceiptForm(r));
    });
  }
  if(state.page==="purchasePayments" && r.lines?.length){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      '<h3 class="h6 mt-3">Invoice allocations</h3><div class="table-responsive"><table class="table table-sm"><thead><tr><th>Purchase invoice</th><th>Payment allocated</th></tr></thead><tbody>'+
      r.lines.map(x=>'<tr><td>'+e(x.invoiceNumber)+'</td><td>'+money.format(x.amount)+'</td></tr>').join("")+'</tbody></table></div>');
  }
  if(state.page==="purchasePayments" && r.status!=="Reversed" &&
     state.user?.role==="Admin"){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-danger master-action" id="reverseSupplierPayment">Reverse payment</button>');
    footer.querySelector("#reverseSupplierPayment").addEventListener("click",()=>{
      afterDetailsClose(()=>showSupplierPaymentReversalForm(r));
    });
  }
  if(state.page==="purchasePayments" && r.status==="Reversed"){
    document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
      `<p class="small text-secondary mt-3">Reversed on ${e(r.reversalDate)}. Reason: ${e(r.reversalReason)}</p>`);
  }
  if(state.page==="purchasePayments" && r.status==="Unallocated" &&
     ["Admin","Accountant"].includes(state.user?.role)){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-primary master-action" id="allocateSupplierPayment">Select paying account</button>');
    footer.querySelector("#allocateSupplierPayment").addEventListener("click",()=>{
      afterDetailsClose(()=>showSupplierAllocationForm(r));
    });
  }
  if(state.page==="sales" && r.status==="Issued" &&
     state.user?.role==="Admin" && r.balance>0){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-outline-primary master-action" id="createCreditNote">Credit adjustment</button>');
    footer.querySelector("#createCreditNote").addEventListener("click",()=>{
      afterDetailsClose(()=>showSalesCreditForm(r));
    });
  }
  if(data.billingEnabled && state.page==="sales" && r.status==="Draft" &&
     state.user?.role==="Admin" && r.amount>0){
    footer.insertAdjacentHTML("beforeend",
      '<button type="button" class="btn btn-primary master-action" id="issueRaBill">Issue RA bill</button>');
    footer.querySelector("#issueRaBill").addEventListener("click",()=>{
      afterDetailsClose(()=>showRaIssueForm(r));
    });
  }
  if(state.page==="purchase"){
    if(r.status==="Cancelled"){
      document.getElementById("detailModalBody").insertAdjacentHTML("beforeend",
        '<p class="small mt-3" id="purchaseCancellationHistory">Cancellation reason: '+e(r.cancellationReason)+' · '+e(r.cancelledUtc)+' · User #'+e(r.cancelledByUserId)+'</p>');
    }
    if(r.status==="Draft" && canEdit("purchase")){
      footer.insertAdjacentHTML("beforeend",
        '<button type="button" class="btn btn-outline-primary master-action" id="editPurchaseDraft">Edit draft</button>');
      footer.querySelector("#editPurchaseDraft").addEventListener("click",()=>{
        afterDetailsClose(()=>showPurchaseDraftForm(r));
      });
      footer.insertAdjacentHTML("beforeend",
        '<button type="button" class="btn btn-outline-danger master-action" id="cancelPurchaseDraft">Cancel draft</button>');
      footer.querySelector("#cancelPurchaseDraft").addEventListener("click",()=>{
        const body=document.getElementById("detailModalBody");
        if(body.querySelector("#purchaseCancelPanel"))return;
        const panel=document.createElement("section");
        panel.id="purchaseCancelPanel";panel.className="border rounded p-3 mt-3";
        panel.innerHTML='<label class="form-label" for="purchaseCancelReason">Cancellation reason</label><textarea id="purchaseCancelReason" class="form-control" maxlength="200" rows="2" required></textarea><p class="form-text">The draft is retained in history; no stock or payable is posted.</p><button type="button" class="btn btn-danger" id="confirmPurchaseCancel">Confirm cancellation</button><p class="small text-danger mt-2 mb-0" role="alert" id="purchaseCancelError"></p>';
        body.append(panel);
        const reason=panel.querySelector("#purchaseCancelReason"), button=panel.querySelector("#confirmPurchaseCancel");
        reason.focus();
        button.addEventListener("click",async()=>{
          if(!reason.value.trim()){panel.querySelector("#purchaseCancelError").textContent="Enter a cancellation reason.";reason.focus();return;}
          const actions=[...footer.querySelectorAll(".master-action")].filter(x=>!x.disabled);
          actions.forEach(x=>x.disabled=true);button.disabled=true;reason.disabled=true;
          try{
            await api.cancelPurchase(r.id,reason.value.trim(),r.draftVersion);
            if(panel.isConnected){modal.hide();toast("Purchase draft cancelled.");}
            await refreshAfterSave("purchase");
          }catch(error){
            if(panel.isConnected)panel.querySelector("#purchaseCancelError").textContent=error.message;
            else toast(error.message);
          }finally{
            actions.forEach(x=>x.disabled=false);button.disabled=false;reason.disabled=false;
          }
        });
      });
    }
    if(r.status==="Draft" && ["Admin","StoreKeeper"].includes(state.user?.role)){
      footer.insertAdjacentHTML("beforeend",
        '<button type="button" class="btn btn-primary master-action" id="receiveInvoice">Receive all materials</button>');
      footer.querySelector("#receiveInvoice").addEventListener("click",async()=>{
        if(!window.confirm(
          "Receive "+r.number+" from "+r.supplier+" for "+money.format(r.amount)+
          " into "+r.project+"? This posts location stock and supplier payable; it cannot be undone."))return;
        const button=footer.querySelector("#receiveInvoice");
        button.disabled=true;
        try{
          await api.receivePurchase(r.id,r.draftVersion);
          modal.hide();toast("Materials received into location stock.");
          await refreshAfterSave("purchase");
        }catch(error){
          const body=document.getElementById("detailModalBody");
          if(button.isConnected){
            let note=body.querySelector("#purchaseReceiptError");
            if(!note){note=document.createElement("p");note.id="purchaseReceiptError";note.className="alert alert-danger mt-3 mb-0";note.setAttribute("role","alert");body.append(note);}
            note.textContent=error.message;
            button.disabled=false;
          }else toast(error.message);
        }
      });
    }
    if(r.status==="Received" && r.lines.some(line =>
         (line.returnableQuantity??line.quantity)>0) && state.user?.role==="Admin"){
      footer.insertAdjacentHTML("beforeend",
        '<button type="button" class="btn btn-outline-primary master-action" id="returnMaterial">Return material</button>');
      footer.querySelector("#returnMaterial").addEventListener("click",()=>{
        afterDetailsClose(()=>showPurchaseReturnForm(r));
      });
    }
    if(r.status==="Received" && r.balance>0 &&
       ["Admin","Accountant"].includes(state.user?.role)){
      footer.insertAdjacentHTML("beforeend",
        '<button type="button" class="btn btn-primary master-action" id="recordInvoicePayment">Record payment</button>');
      footer.querySelector("#recordInvoicePayment").addEventListener("click",()=>{
        afterDetailsClose(()=>showPurchasePaymentForm(r));
      });
    }
  }
  modal.show();
}
async function showProjectClosingReview(project,button){
  const body=document.getElementById("detailModalBody");
  const previous=body.querySelector("#projectClosingReview");if(previous)previous.remove();
  const panel=document.createElement("section");panel.id="projectClosingReview";
  panel.className="record-detail-section mt-3";
  panel.setAttribute("aria-label","Financial closing review");
  body.appendChild(panel);panel.textContent="Checking project settlement…";
  const user=state.user;
  const current=()=>panel.isConnected&&state.user===user&&state.page==="projects";
  button.disabled=true;
  try{
    const [check,history]=await Promise.all([api.projectClosingCheck(project.id),api.projectFinancialHistory(project.id)]);
    if(!current())return;
    const closed=project.status==="Closed";
    const rows=[
      ["Operational completion",check.isOperationallyCompleted?"Completed":"Pending"],
      ["Active sites",check.activeSiteCount],
      ["Sites with stock / transit",check.siteStockOrTransitCount],
      ["Pending purchase invoices",check.pendingPurchaseCount],
      ...(data.billingEnabled?[["Pending RA bills",check.pendingRaBillCount]]:[]),
      ["Client outstanding",money.format(check.clientOutstanding)],
      ["Supplier outstanding",money.format(check.supplierOutstanding)],
      ["Pending payment funding",money.format(check.unfundedPaymentAmount)]
    ];
    panel.innerHTML='<h3 class="h6 mb-2">Financial closing review</h3>'+
      '<p class="small fw-semibold">'+e(closed?"Financially closed":check.canClose?"Ready to close":"Closing blocked")+'</p>'+
      (closed&&project.financiallyClosedUtc?'<p class="small">Closed: '+e(new Date(project.financiallyClosedUtc).toLocaleString("en-IN"))+'</p>':"")+
      '<div class="table-responsive"><table class="table table-sm"><tbody>'+rows.map(([label,value])=>'<tr><th scope="row">'+e(label)+'</th><td class="text-end">'+e(value)+'</td></tr>').join("")+'</tbody></table></div>'+
      (!closed&&check.blockers.length?'<ul class="small text-danger">'+check.blockers.map(x=>'<li>'+e(x)+'</li>').join("")+'</ul>':"")+
      ((closed||check.canClose)?'<div class="mb-3"><label class="form-label" for="projectClosingReason">Reason</label><textarea id="projectClosingReason" class="form-control" rows="2" maxlength="200" required></textarea><button type="button" id="confirmProjectFinancialStatus" class="btn btn-primary mt-2">'+(closed?"Reopen financial settlement":"Financially close project")+'</button></div>':"")+
      '<h3 class="h6">Financial audit history</h3>'+
      (history.length?'<div class="table-responsive"><table class="table table-sm small"><thead><tr><th>Action</th><th>Date / time</th><th>User ID</th><th>Reason</th></tr></thead><tbody>'+history.map(x=>'<tr><td>'+e(x.action)+'</td><td>'+e(new Date(x.performedUtc).toLocaleString("en-IN"))+'</td><td>'+e(x.performedByUserId)+'</td><td>'+e(x.reason)+'</td></tr>').join("")+'</tbody></table></div>':'<p class="small text-secondary">No financial closing events.</p>');
    panel.querySelector("#confirmProjectFinancialStatus")?.addEventListener("click",async()=>{
      const reason=panel.querySelector("#projectClosingReason"),action=panel.querySelector("#confirmProjectFinancialStatus");
      if(!reason.value.trim()){reason.setCustomValidity("Enter a reason.");reason.reportValidity();return;}
      reason.setCustomValidity("");action.disabled=true;button.disabled=true;
      try{
        await api.changeProjectFinancialStatus(project.id,!closed,reason.value.trim());
        if(current()){modal.hide();toast(closed?"Financial settlement reopened.":"Project financially closed.");await refreshAfterSave("projects");}
      }catch(error){if(current()){toast(error.message);action.disabled=false;button.disabled=false;}}
    });
    panel.querySelector("#projectClosingReason")?.addEventListener("input",event=>event.target.setCustomValidity(""));
  }catch(error){if(current())panel.textContent=error.message;}
  finally{if(current())button.disabled=false;}
}
async function showLegacyProjectClients(panel){
  try {
    const {upgradePending,projects}=await api.listLegacyProjectClients();
    if(!panel.isConnected || !upgradePending)return;
    panel.hidden=false;
    const projectTable=content.querySelector("#results").closest("section");
    projectTable.hidden=true;
    const createButton=content.querySelector("#createButton");
    if(createButton)createButton.hidden=true;
    panel.innerHTML='<h2 class="h5">Resolve unlinked projects</h2><p role="status" class="mb-2"></p>';
    panel.querySelector('[role="status"]').textContent=projects.length
      ? projects.length+" pending"
      : "0 pending. The remaining database migrations can now run.";
    if(!projects.length)return;
    const customers=await loadActiveOptions("customers");
    for(const project of projects){
      const form=document.createElement("form");
      form.className="border-top py-3";
      form.innerHTML='<h3 class="h6"></h3><p class="mb-2"></p><div class="d-flex flex-wrap gap-2 align-items-end"></div><div role="alert" class="text-danger small mt-1"></div>';
      form.querySelector("h3").textContent=project.code+" · "+project.name;
      form.querySelector("p").textContent="Previous client: "+(project.legacyClientName||"Not recorded");
      panel.append(form);
      const fields=form.querySelector(".d-flex");
      const errorBox=form.querySelector('[role="alert"]');
      if(project.billingCustomerCount>1){
        errorBox.textContent="Issued RA bills have different billing customers. Review those records before linking this project.";
        continue;
      }
      if(project.billingCustomerId){
        fields.innerHTML='<p class="mb-0 me-2"></p>';
        fields.firstElementChild.textContent="Issued RA bill customer: "+project.billingCustomerName;
      }else{
        fields.innerHTML='<label>Customer<select class="form-select" name="customerId" required><option value="">Select a customer</option></select></label><button type="button" class="btn btn-outline-secondary">New customer</button>';
        const select=form.elements.customerId;
        customers.forEach(customer=>select.add(new Option(customer.code+" · "+customer.name,customer.id)));
        fields.querySelector("button").addEventListener("click",event=>{
          const creating=select.required;
          select.required=!creating;
          select.disabled=creating;
          select.closest("label").hidden=creating;
          form.querySelectorAll("[data-new-customer]").forEach(field=>{
            field.hidden=!creating;
            field.firstElementChild.disabled=!creating;
          });
          event.currentTarget.textContent=creating?"Use existing customer":"New customer";
        });
        fields.insertAdjacentHTML("beforeend",'<label data-new-customer hidden>Customer name<input name="name" class="form-control" maxlength="150" required disabled></label><label data-new-customer hidden>Mobile number (optional)<input name="phone" class="form-control" type="tel" inputmode="tel" pattern="[6-9][0-9]{9}" maxlength="10" disabled></label>');
        form.elements.name.value=project.legacyClientName;
      }
      fields.insertAdjacentHTML("beforeend",'<button type="submit" class="btn btn-primary">Confirm client link</button>');
      form.addEventListener("submit",async event=>{
        event.preventDefault();
        const button=event.submitter;
        button.disabled=true;
        errorBox.textContent="";
        try{
          let customerId=project.billingCustomerId||Number(form.elements.customerId.value);
          if(!customerId){
            const select=form.elements.customerId;
            const customer=await api.save("customers",{
              name:form.elements.name.value.trim(),
              phone:form.elements.phone.value.trim()
            });
            customerId=customer.id;
            select.add(new Option(customer.code+" · "+customer.name,customerId));
            select.value=customerId;
            fields.querySelector('button[type="button"]').click();
          }
          await api.linkLegacyProjectClient(project.id,customerId);
          await showLegacyProjectClients(panel);
        }catch(error){errorBox.textContent=error.message;}
        finally{button.disabled=false;}
      });
    }
  }catch(error){
    if(!panel.isConnected)return;
    panel.hidden=false;
    panel.textContent="Unable to load the project client review. "+error.message;
  }
}

// Optional fields remain in the original form and keep their names/values.
// Only explicitly listed, non-required controls are moved below the primary inputs.
function foldOptionalFields(form, names, label="Additional details (optional)", fields=form.querySelector("#recordFormFields")){
  const controls=names.map(name=>form.elements.namedItem(name)).filter(field=>
    field?.matches("input:not([type=hidden]), textarea, select")&&!field.required&&
    field.parentElement?.parentElement===fields);
  if(!controls.length)return;
  const details=document.createElement("details");
  details.className="col-12 optional-fields";
  details.open=controls.some(field=>field.value.trim()!==""&&!(["progress","rate","min"].includes(field.name)&&Number(field.value)===0));
  const summary=document.createElement("summary");
  summary.textContent=label;
  const group=document.createElement("div");
  group.className="row g-2 optional-field-grid";
  details.append(summary,group);
  for(const field of controls)group.append(field.parentElement);
  fields.append(details);
}
function clearPurchaseReceiveButton(){
  const receive=document.getElementById("purchaseReceiveButton");
  if(!receive)return;
  receive.remove();
  const draft=document.querySelector('#recordForm button[type="submit"]');
  draft.classList.remove("btn-outline-secondary");
  draft.classList.add("btn-primary");
}
function setSaveLabel(label){
  clearPurchaseReceiveButton();
  document.querySelector('#recordForm button[type="submit"]').textContent=label;
}
function showForm(s,row=null) {
  if(!s || !["projects","sites","warehouses","items","suppliers","customers"].includes(state.page) || !canEdit(state.page))return;
  state.editId=row?.id||null;
  setSaveLabel(row?"Save changes":s.action.replace(/^Add /,"Save ").replace(/^New /,"Save "));
  document.querySelector(".form-preview-message").textContent="";
  const key=state.page;
  const fields={
    projects:["customerId","name","location","manager","budget","progress"],
    sites:["projectId","site","location","supervisor","stage"],
    warehouses:["name","location","supervisor"],
    items:["name","categoryId","unitId","rate","min"],
    suppliers:["name","contact","phone","city"],
    customers:["name","contact","phone","city"]
  }[key];
  const labelsMap={projectId:"Project",min:"Minimum stock (optional)",budget:"Contract value (₹, optional)",progress:"Progress (%, optional)",manager:"Project manager (optional)"};
  const partyMaster=["customers","suppliers"].includes(key);
  if(partyMaster)Object.assign(labelsMap,{contact:"Contact person (optional)",city:"City (optional)"});
  if(key==="items")Object.assign(labelsMap,{name:"Material name",rate:"Standard rate (₹ / unit, optional)",min:"Minimum stock (optional)"});
  if(key==="projects")Object.assign(labelsMap,{location:"Location (optional)"});
  if(key==="sites")Object.assign(labelsMap,{site:"Site / block name",location:"Site address (optional)",supervisor:"Site in-charge (optional)",stage:"Current work stage (optional)"});
  if(key==="warehouses")Object.assign(labelsMap,{location:"Warehouse address (optional)",supervisor:"Store in-charge (optional)"});
  document.getElementById("recordDrawerGroup").textContent=s.title;
  document.getElementById("recordDrawerTitle").textContent=row?"Edit "+s.title:s.action;
  document.getElementById("recordFormFields").innerHTML=fields.map(name=>{
    if(name==="customerId")return `<div class="col-12"><label class="form-label" for="projectClient">Client *</label><select class="form-select" id="projectClient" name="customerId" required disabled><option value="">Loading clients…</option></select></div>`;
    if(name==="phone")return `<div class="col-sm-6"><label class="form-label" for="field_phone">Mobile number (optional)</label><input class="form-control" id="field_phone" name="phone" type="tel" inputmode="tel" autocomplete="tel-national" minlength="10" maxlength="10" pattern="[6-9][0-9]{9}" title="Enter a 10-digit Indian mobile number starting with 6, 7, 8 or 9." aria-describedby="mobileFormat"><div id="mobileFormat" class="form-text">10 digits, starting with 6–9.</div></div>`;
    if(name==="projectId")return `<div class="col-12"><label class="form-label" for="field_projectId">Project *</label><select class="form-select" id="field_projectId" name="projectId" required><option value="">Select an active project</option>${state.projects.filter(p=>p.isActive).map(p=>`<option value="${p.id}">${e(p.name)}</option>`).join("")}</select></div>`;
    if(key==="items"&&["categoryId","unitId"].includes(name)){
      const label={categoryId:"Category",unitId:"Base unit"}[name];
      return `<div class="col-sm-6"><label class="form-label" for="field_${name}">${label} *</label><select class="form-select" id="field_${name}" name="${name}" required disabled><option value="">Loading masters…</option></select></div>`;
    }
    const column=s.columns.find(c=>c.key===name);
    const numeric=["budget","progress","rate","min"].includes(name);
    const required=!["contact","city","budget"].includes(name) && !(key==="projects"&&["location","manager","progress"].includes(name)) && !(key==="warehouses" && ["location","supervisor"].includes(name)) && !(key==="sites"&&["location","supervisor","stage"].includes(name)) && !(key==="items"&&["rate","min"].includes(name));
    const max=name==="location"?200:["contact","manager","supervisor","stage"].includes(name)?120:name==="city"?100:150;
    return `<div class="${numeric||(key==="projects"&&name!=="name"&&name!=="location")||(key==="sites"&&!["site","location"].includes(name))||partyMaster||key==="items"||(key==="warehouses"&&!["name","location"].includes(name))?"col-sm-6":"col-12"}"><label class="form-label" for="field_${e(name)}">${e(labelsMap[name]||column?.label||name)}${(["projects","sites","items","warehouses"].includes(key)||partyMaster)&&required?" *":""}</label><input class="form-control" id="field_${e(name)}" name="${e(name)}" type="${numeric?"number":"text"}" ${numeric?`min="0" step="0.01" max="${name==="progress"?"100":"9999999999999999"}"`:`maxlength="${max}"`} ${required?"required":""} autocomplete="off"${key==="sites"&&name==="stage"?' placeholder="e.g. Foundation, Structure, Finishing"':""}></div>`;
  }).join("");
  const form=document.getElementById("recordForm");form.reset();
  if(row)fields.forEach(name=>{
    const element=form.elements.namedItem(name);
    if(element)element.value=name==="budget" && row[name]===0 ? "" : (row[name]??"");
  });
  else if(key==="items")form.elements.namedItem("min").value="0";
  else if(key==="projects")form.elements.namedItem("progress").value="0";
  else if(key==="sites"&&state.project)form.elements.namedItem("projectId").value=state.project;
  if(partyMaster)foldOptionalFields(form,["contact","city"],"Additional contact details (optional)");
  if(key==="warehouses")foldOptionalFields(form,["location","supervisor"],"Additional details (optional)");
  if(key==="sites")foldOptionalFields(form,["location","supervisor","stage"],"Additional details (optional)");
  if(key==="items")foldOptionalFields(form,["rate","min"],"Rate and stock alert (optional)");
  if(key==="projects")foldOptionalFields(form,["location","manager","budget","progress"],"Additional details (optional)");
  const saveButton=form.querySelector('[type="submit"]');
  const siteProject=form.querySelector("#field_projectId");
  const missingProject=key==="sites" && siteProject.options.length===1;
  saveButton.disabled=key==="items"||key==="projects"||missingProject;
  if(missingProject)
    siteProject.insertAdjacentHTML("afterend",'<div class="form-text" id="siteProjectPrerequisite">No active project is available. <a href="#projects">Open Projects</a> and create or activate a project first.</div>');
  if(key==="sites"&&row&&!state.projects.some(p=>p.id===row.projectId&&p.isActive)){
    siteProject.value="";
    const note=document.createElement("p");
    note.className="form-text";
    note.textContent="Current project: "+row.project+". It is not active. Saving requires an active project; existing stock and purchase restrictions still apply.";
    siteProject.insertAdjacentElement("afterend",note);
  }
  drawer.show();
  if(key==="projects"){
    const client=form.elements.namedItem("customerId");
    const version=formRequestVersion;
    loadActiveOptions("customers",{},true).then(customers=>{
      if(formRequestVersion!==version||!client.isConnected||state.page!==key)return;
      const options=customers.filter(x=>x.isActive||x.id===row?.customerId);
      client.innerHTML='<option value="">Select client</option>'+options.map(x=>`<option value="${x.id}">${e(x.name+" · "+x.code+(x.isActive?"":" (inactive)"))}</option>`).join("");
      client.value=options.some(x=>x.id===row?.customerId)?String(row.customerId):"";
      client.disabled=false;
      saveButton.disabled=!options.length;
      if(!options.length)client.insertAdjacentHTML("afterend",'<div class="form-text" id="projectClientPrerequisite">No active client. '+(canEdit("customers")?'<a href="#customers">Add or activate a client</a>.':'Ask an Admin or Accountant to add a client.')+'</div>');
    }).catch(error=>{if(client.isConnected&&formRequestVersion===version)document.getElementById("recordFormError").textContent=error.message;});
  }
  if(key==="items"){
    const categorySelect=form.querySelector("#field_categoryId");
    window.SR_MATERIAL_MASTERS.prepareForm(form,row,["Admin","ProjectManager"].includes(state.user.role)).catch(error=>{
      if(form.querySelector("#field_categoryId")!==categorySelect)return;
      document.getElementById("recordFormError").textContent=error.message;
      saveButton.disabled=true;
    });
  }
}
async function fetchEveryFilteredRow(page, params, stillCurrent, mapRows=true) {
  const rows=[], seen=new Set();
  let total=null, pageNo=1;
  do {
    if(!stillCurrent())throw new Error("Screen or filters changed. Loading cancelled.");
    const raw=await api.list(page,{...params,page:pageNo,pageSize:100});
    if(!stillCurrent())throw new Error("Screen or filters changed. Loading cancelled.");
    const response=mapRows?contract.mapList(page,raw):raw;
    if(!Array.isArray(response?.items) || !Number.isSafeInteger(response.total) || response.total<0 ||
       response.page!==pageNo || response.pageSize!==100 ||
       response.items.length!==Math.min(100,Math.max(0,response.total-rows.length)) ||
       (total!==null && response.total!==total))
      throw new Error("Records changed while loading or response is invalid. Please retry.");
    if(total===null)total=response.total;
    for(const row of raw.items){
      // Numeric IDs can overlap between location types, party types and ledger events.
      const identity=JSON.stringify(page==="valuation"?[row.siteId??null,row.warehouseId??null,row.materialId]:
        page==="outstanding"?[row.type,row.partyId]:
        page==="stockLocations"?[row.locationType,row.id]:
        page==="customerLedger"?[row.type,row.id]:[row.id??row.supplierId]);
      if(seen.has(identity))throw new Error("Records changed while loading. Please retry.");
      seen.add(identity);
    }
    rows.push(...response.items);
    if(rows.length>total)
      throw new Error("Records changed while loading. Please retry.");
    pageNo++;
  } while(rows.length<total);
  return rows;
}
function reportSnapshot(page){
  const params=listParams(page,1,100),signature=JSON.stringify(params);
  const user=state.user;
  return {params,stillCurrent:()=>state.page===page&&state.user===user&&
    JSON.stringify(listParams(page,1,100))===signature};
}
async function exportCsv(){
  const page=state.page, s=screens[page], button=document.getElementById("exportButton");
  if(!s||!liveScreens.has(page)||!state.user||button?.disabled)return;
  if(["customerLedger","supplierLedger"].includes(page)&&
     !(page==="customerLedger"?state.ledgerCustomerId:state.ledgerSupplierId)){
    toast("Select a party before exporting its ledger.");return;
  }
  const {params,stillCurrent}=reportSnapshot(page);
  const label=button.innerHTML;
  button.disabled=true;button.textContent="Preparing CSV…";
  const quote=value=>{
    const raw=String(value??"");
    // Excel interprets leading =, +, -, @ as a formula, even in quoted CSV cells.
    const safe=typeof value==="number"||! /^[\s\u0000-\u001f]*[=+\-@]/.test(raw) ? raw : "'"+raw;
    return '"'+safe.replaceAll('"','""')+'"';
  };
  try{
    const rows=await fetchEveryFilteredRow(page,params,stillCurrent);
    if(!stillCurrent())return;
    const lines=[
      s.columns.map(c=>quote(c.label)).join(","),
      ...rows.map(row=>s.columns.map(c=>quote(row[c.key])).join(","))
    ];
    const url=URL.createObjectURL(new Blob(["\uFEFF"+lines.join("\r\n")],
      {type:"text/csv;charset=utf-8"}));
    const link=document.createElement("a");
    link.href=url;link.download=`sr-construction-${page}-filtered.csv`;
    document.body.appendChild(link);link.click();link.remove();
    URL.revokeObjectURL(url);
    toast("Exported "+rows.length+" filtered records across all pages.");
  }catch(error){
    if(stillCurrent())toast(error.message);
  }finally{
    if(button.isConnected){button.innerHTML=label;button.disabled=false;}
  }
}
async function calculateFilteredStockTotal(){
  const button=document.getElementById("calculateStockTotal");
  const target=document.getElementById("stockFullTotal");
  if(!button||!target||button.disabled||state.page!=="valuation")return;
  const {params,stillCurrent}=reportSnapshot("valuation");
  button.disabled=true;target.textContent="Calculating stock value…";
  try{
    if(!params.projectId&&!params.siteId&&!params.warehouseId){
      const summary=await api.companyInventoryValue(params.materialId);
      if(!stillCurrent()||!target.isConnected)return;
      target.textContent="Site stock: "+money.format(summary.siteStockValue)+
        " · Warehouse stock: "+money.format(summary.warehouseStockValue)+
        " · In transit: "+money.format(summary.inTransitValue)+
        " · Total inventory: "+money.format(summary.totalInventoryValue)+
        " · Resolved transit loss (all time; excluded from inventory): "+money.format(summary.resolvedTransferLossValue);
      return;
    }
    const rows=await fetchEveryFilteredRow("valuation",params,stillCurrent);
    if(!stillCurrent()||!target.isConnected)return;
    const cents=rows.reduce((sum,row)=>{
      if(typeof row.value!=="number"||!Number.isSafeInteger(Math.round(row.value*100)))
        throw new Error("Invalid stock value or value exceeds display precision");
      const next=sum+Math.round(row.value*100);
      if(!Number.isSafeInteger(next))throw new Error("Stock total exceeds display precision");
      return next;
    },0);
    const low=rows.filter(row=>row.stockState==="Low").length;
    target.textContent="All "+rows.length+" matching location-material balances · On-hand value (excludes transit): "+
      money.format(cents/100)+" · "+low+" at or below the stock alert limit.";
  }catch(error){
    if(stillCurrent()&&target.isConnected)target.textContent=error.message;
  }finally{if(button.isConnected)button.disabled=false;}
}
async function calculateIssueCostTotal(){
  const button=document.getElementById("calculateIssueCost"),target=document.getElementById("issueCostTotal");
  if(!button||!target||button.disabled||state.page!=="siteIssues")return;
  const {params,stillCurrent}=reportSnapshot("siteIssues");
  button.disabled=true;target.textContent="Calculating posted issue cost…";
  try{
    const summary=await api.siteIssueCostSummary(params.projectId);
    if(!stillCurrent()||!target.isConnected)return;
    target.textContent="Posted issue cost: "+money.format(summary.postedIssueCost)+
      " · "+summary.voucherCount+" vouchers ("+summary.fullyValuedVoucherCount+" fully valued, "+summary.incompleteVoucherCount+" incomplete) · "+
      summary.valuedIssueCount+" valued material lines · "+summary.unvaluedIssueCount+
      " historical material lines without recorded cost. "+(summary.unvaluedIssueCount?"Total is incomplete.":"");
  }catch(error){
    if(stillCurrent()&&target.isConnected)target.textContent=error.message;
  }finally{if(button.isConnected)button.disabled=false;}
}
function toast(message,action=null){const parent=document.getElementById("toastContainer"),node=document.createElement("div");node.className="toast align-items-center border-0 shadow-sm";node.setAttribute("role","status");node.innerHTML=`<div class="d-flex"><div class="toast-body">${e(message)}</div><button type="button" class="btn-close me-2 m-auto" data-bs-dismiss="toast" aria-label="Close"></button></div>`;parent.appendChild(node);node.addEventListener("hidden.bs.toast",()=>node.remove(),{once:true});const notice=bootstrap.Toast.getOrCreateInstance(node,{delay:action?20000:4200,autohide:true});if(action){node.dataset.nextAction="true";const link=document.createElement("button");link.type="button";link.className="btn btn-sm btn-primary ms-3 mb-2";link.textContent=action.label;link.addEventListener("click",()=>{if(action.run()!==false)notice.hide();});node.appendChild(link);}notice.show()}
function render(reopenCurrentScreen = false) {
  if(!state.user)return;
  const page=location.hash.slice(1);
  const hiddenModule=(page==="taxRegister"&&!data.taxEnabled)||
    (page==="bankReconciliation"&&!data.bankReconciliationEnabled);
  const next=hiddenModule?(page==="bankReconciliation"?"bank":"cash"):page==="overview"||Object.hasOwn(screens,page)?page:"overview";
  // A disabled module bookmark must not refresh the same account page over an open draft.
  if(hiddenModule && state.page===next && (formSaving || recordDrawer.matches(".show:not(.hiding), .showing"))){
    history.replaceState(history.state,"","#"+next);
    return;
  }
  if(state.page!==next || reopenCurrentScreen===true){
    const drawerOpen=recordDrawer.matches(".show:not(.hiding), .showing");
    if(formSaving || (drawerOpen && formDirty && !window.confirm("Discard unsaved changes?"))){
      history.replaceState(history.state,"","#"+state.page);
      if(formSaving)toast("Wait for the current save to finish.");
      return;
    }
    if(drawerOpen)closeRecordDrawer();
    modal.hide();
  }
  if(page!==next)history.replaceState(history.state,"","#"+next);
  if(state.page!==next){
    clearTimeout(searchTimer);
    requestVersion++;
    state.page=next;state.query="";state.status="";state.current=1;state.historyFrom="";state.historyTo="";
    state.dayBookAccountId=next==="dayBook" ? (pendingDayBookAccount||"") : "";
    pendingDayBookAccount=null;
    state.total=0;state.loading=false;state.error="";
    state.site=next==="valuation"&&pendingStockSite?String(pendingStockSite):"";
    state.transferTo="";state.material="";state.historySupplier="";
    pendingStockSite=null;
  }
  if(pendingDashboardFilter){
    if(next===pendingDashboardFilter.page){
      state.project="";projectControl.value="";state.site="";
      state.status=pendingDashboardFilter.status||"";
      if(next==="outstanding")state.outstandingType=pendingDashboardFilter.type||"All";
      if(next==="dayBook"&&pendingDashboardFilter.from){state.historyFrom=pendingDashboardFilter.from;state.historyTo=pendingDashboardFilter.to||"";}
      state.current=1;
    }
    pendingDashboardFilter=null;
  }
  if(relatedSearch&&next===relatedSearch.page){
    state.query=relatedSearch.query;state.current=1;
    relatedSearch=null;
  }
  const dashboardAction=pendingDashboardAction?.page===next?pendingDashboardAction.action:null;
  pendingDashboardAction=null;
  if(next!=="customerLedger")pendingDashboardCash=null;
  if(dashboardAction==="In"||dashboardAction==="Out"){state.ledgerCustomerId=null;state.ledgerCustomerName="";pendingDashboardCash=dashboardAction;}
  renderNavigation();
  document.getElementById("topbarLocation").textContent=labels.get(next)?next==="overview"?"Dashboard":`${labels.get(next).group} / ${labels.get(next).label}`:"Dashboard";
  document.title=(labels.get(next)?.label||"Overview")+" | SR Construction";
  document.getElementById("pageStatus").textContent=screens[next]?.title||"Dashboard";
  document.querySelector(".topbar-project").hidden=!projectScopedScreens.has(next);
  if(next==="overview")overview();
  else if(next==="bankReconciliation"&&data.bankReconciliationEnabled)window.SR_BANK_RECONCILIATION.mount(content,state.user);
  else if(next==="taxRegister"&&data.taxEnabled)window.SR_INVOICE_TAX.mount(content,state.user);
  else if(screens[next].catalogType)window.SR_MATERIAL_MASTERS.mount(content,state.user,screens[next]);
  else if(liveScreens.has(next)){
    list();
    if(!["customerLedger","supplierLedger"].includes(next)||
      (next==="customerLedger"?state.ledgerCustomerId:state.ledgerSupplierId))
      loadMaster();
    if(dashboardAction==="create"&&canEdit(next))document.getElementById("createButton")?.click();
  }
  else content.innerHTML=`<div class="page-head"><div><div class="section-eyebrow">${e(labels.get(next)?.group||"Workspace")}</div><h1 class="page-title">${e(screens[next].title)}</h1></div></div><section class="panel p-4"><h2 class="h6">Module not available yet</h2><p class="text-secondary mb-0">This module has no live posting API. Demo transactions and financial balances are intentionally hidden.</p></section>`;
  if(screens[next]?.catalogType)renderSectionTabs();
  closeMenu();
}
navigation.addEventListener("click",event=>{
  const link=event.target.closest('a[aria-current="page"]');
  if(!link || link.hash!==location.hash || event.button!==0 ||
      event.ctrlKey || event.metaKey || event.shiftKey || event.altKey)return;
  event.preventDefault();
  render(true);
});
function syncMenuAccess(){
  const sidebar=document.getElementById("sidebar");
  sidebar.inert=window.matchMedia("(max-width: 991px)").matches &&
    !sidebar.classList.contains("open");
}
function closeMenu(){
  const sidebar=document.getElementById("sidebar");
  const wasOpen=sidebar.classList.contains("open");
  sidebar.classList.remove("open");
  document.getElementById("menuScrim").classList.remove("show");
  document.getElementById("openMenu").setAttribute("aria-expanded","false");
  if(wasOpen){
    document.getElementById("openMenu").focus();
  }
  syncMenuAccess();
}
function canEdit(page) {
  if(page==="sales"&&!data.billingEnabled)return false;
  const roles={
    projects:["Admin","ProjectManager"],
    sites:["Admin","ProjectManager"],
    warehouses:["Admin"],
    items:["Admin","ProjectManager","StoreKeeper"],
    suppliers:["Admin","Accountant"],
    customers:["Admin","Accountant"],
    opening:["Admin","StoreKeeper"],
    adjustment:["Admin","StoreKeeper"],
    siteIssues:["Admin","StoreKeeper"],
    materialTransfers:["Admin","StoreKeeper"],
    purchase:["Admin","Accountant"],
    purchaseReturns:["Admin"],
    purchasePayments:["Admin","Accountant"],
    sales:["Admin","ProjectManager"],
    salesReturns:["Admin"],
    cash:["Admin","Accountant"],
    bank:["Admin","Accountant"],
    moneyTransfers:["Admin","Accountant"],
    customerReceipts:["Admin","Accountant"]
  };
  return roles[page]?.includes(state.user?.role)||false;
}

function showFieldErrors(form,errors) {
  if(!errors)return;
  const aliases={ContractValue:"budget",ProgressPercentage:"progress",
    ClientName:"client",ManagerName:"manager",ReorderLevel:"min",
    StandardRate:"rate",ClassificationId:"categoryId",UnitId:"unitId",
    Category:"categoryId",Unit:"unitId",SupervisorName:"supervisor",ContactName:"contact"};
  for(const [key,messages] of Object.entries(errors)){
    const raw=key.split(".").pop();
    if(!raw)continue;
    const name=(state.page==="sites"?{Name:"site",WorkStage:"stage"}[raw]:null)||aliases[raw]||raw[0].toLowerCase()+raw.slice(1);
    const field=form.elements.namedItem(name);
    if(!field?.classList)continue;
    const optional=field.closest("details.optional-fields");
    if(optional)optional.open=true;
    field.setAttribute("aria-invalid","true");
    const note=document.createElement("div");
    note.className="invalid-feedback d-block";
    note.dataset.serverError="true";
    note.textContent=Array.isArray(messages)?messages.join(" "):String(messages);
    field.insertAdjacentElement("afterend",note);
  }
}

function closeRecordDrawer(){
  allowDrawerClose=true;
  drawer.hide();
}
function resetFormContext() {
  for(const key of ["editId","paymentInvoiceId","returnInvoiceId","issueRaId","creditRaId","transferFromAccountId","collectRaId","allocatePaymentId","reverseReceiptId","reverseSupplierPaymentId"])
    state[key]=null;
}
function showLogin(message="") {
  clearTimeout(searchTimer);
  requestVersion++;
  closeRecordDrawer();
  modal.hide();
  resetFormContext();
  state.user=null;state.projects=[];state.project="";state.total=0;pendingDashboardFilter=null;pendingDashboardAction=null;pendingDashboardCash=null;
  document.getElementById("toastContainer").replaceChildren();
  state.ledgerCustomerId=null;state.ledgerCustomerName="";
  state.ledgerSupplierId=null;state.ledgerSupplierName="";
  state.query="";state.status="";state.historyFrom="";state.historyTo="";
  state.outstandingType="All";state.dayBookAccountId="";state.current=1;
  state.error="";state.loading=false;
  Object.values(screens).forEach(screen=>{screen.rows=[]});
  document.getElementById("appShell").hidden=true;
  document.getElementById("loginView").hidden=false;
  document.getElementById("loginPassword").value="";
  document.getElementById("loginError").textContent=message;
  document.getElementById("loginEmail").focus();
}

async function refreshProjects() {
  const user=state.user;
  const projects=await fetchEveryFilteredRow("projects",{},()=>state.user===user,false);
  if(state.user!==user)return;
  state.projects=projects;
  if(state.project&&!projects.some(p=>p.id===Number(state.project)))state.project="";
  projectControl.innerHTML='<option value="">All projects</option>'+
    projects.map(p=>`<option value="${p.id}">${e(p.name)}</option>`).join("");
  projectControl.value=state.project;
}

function listParams(page, pageNumber=state.current, pageSize=20) {
  const params={page:pageNumber,pageSize};
  if(state.query.trim())params.search=state.query.trim();
  if(state.status){
    if(page==="materialTransfers")params.pending=state.status==="Pending";
    else if(["projects","purchase","sales","purchasePayments"].includes(page))params.status=state.status;
    else params.active=state.status==="Active";
  }
  if(["purchaseHistory","salesHistory","dayBook"].includes(page)&&state.historyFrom)params.fromDate=state.historyFrom;
  if(["purchaseHistory","salesHistory","dayBook"].includes(page)&&state.historyTo)params.toDate=state.historyTo;
  if(page==="outstanding")params.type=state.outstandingType;
  if(["valuation","purchaseHistory"].includes(page)&&state.site){
    if(state.site.startsWith("warehouse:"))params.warehouseId=Number(state.site.split(":")[1]);
    else params.siteId=Number(state.site);
  }
  if(["valuation","purchaseHistory","materialTransfers"].includes(page)&&state.material)params.materialId=Number(state.material);
  if(page==="materialTransfers"){
    for(const [value,prefix] of [[state.site,"from"],[state.transferTo,"to"]]){
      if(value.startsWith("warehouse:"))params[prefix+"WarehouseId"]=Number(value.split(":")[1]);
      else if(value)params[prefix+"SiteId"]=Number(value);
    }
  }
  if(page==="purchaseHistory"){
    params.view=state.historyMode;
    if(state.historySupplier)params.supplierId=Number(state.historySupplier);
  }
  if(page==="customerLedger")params.customerId=state.ledgerCustomerId;
  if(page==="supplierLedger")params.supplierId=state.ledgerSupplierId;
  if(page==="dayBook"&&state.dayBookAccountId)params.moneyAccountId=Number(state.dayBookAccountId);
  if(page==="cash"||page==="bank")params.type=page==="cash"?"Cash":"Bank";
  if(projectScopedScreens.has(page)&&state.project)params.projectId=Number(state.project);
  return params;
}

async function loadMaster() {
  clearTimeout(searchTimer);
  const page=state.page;
  if(!liveScreens.has(page)||!state.user)return;
  const version=++requestVersion;
  state.error="";state.loading=true;table();
  const params=listParams(page);
  try {
    const result=contract.mapList(page,await api.list(page,params));
    if(version!==requestVersion||state.page!==page)return;
    screens[page].rows=result.items;
    state.total=result.total;
  } catch(error) {
    if(version!==requestVersion||state.page!==page)return;
    screens[page].rows=[];state.total=0;state.error=error.message;
  } finally {
    if(version===requestVersion&&state.page===page){
      state.loading=false;table();
    }
  }
}

async function refreshAfterSave(page) {
  if(page==="projects"){
    try{await refreshProjects();}catch(error){toast(error.message);}
  }
  await loadMaster();
}

document.getElementById("loginForm").addEventListener("submit",async event=>{
  event.preventDefault();
  const button=document.getElementById("loginButton");
  const errorBox=document.getElementById("loginError");
  errorBox.textContent="";button.disabled=true;
  try {
    const user=await api.login(document.getElementById("loginEmail").value,
      document.getElementById("loginPassword").value);
    state.user=user;
    document.getElementById("staffName").textContent=user.fullName;
    document.getElementById("staffRole").textContent=user.role;
    document.getElementById("loginView").hidden=true;
    document.getElementById("appShell").hidden=false;
    try{await refreshProjects();}catch(error){toast(error.message);}
    render();
  } catch(error){errorBox.textContent=error.message;}
  finally{button.disabled=false;}
});
api.onUnauthorized=()=>showLogin("Session expired. Sign in again; unsaved changes were not saved.");
document.getElementById("logoutButton").addEventListener("click",async()=>{
  try{await api.logout();}catch(error){toast(error.message);}
  finally{showLogin();}
});
async function loadActiveOptions(screen, params={}, includeInactive=false) {
  const user=state.user, page=state.page;
  return fetchEveryFilteredRow(screen,{...params,...(includeInactive?{}:{active:true})},
    ()=>state.user===user&&state.page===page,false);
}

function newTransferRequestId(){
  if(crypto.randomUUID)return crypto.randomUUID();
  const bytes=crypto.getRandomValues(new Uint8Array(16));
  bytes[6]=(bytes[6]&15)|64;bytes[8]=(bytes[8]&63)|128;
  const hex=Array.from(bytes,x=>x.toString(16).padStart(2,"0")).join("");
  return [hex.slice(0,8),hex.slice(8,12),hex.slice(12,16),hex.slice(16,20),hex.slice(20)].join("-");
}

async function showVoucherReceipt(voucherId){
  if(state.page!=="materialTransfers"||!canEdit("materialTransfers"))return;
  state.editId=null;
  setSaveLabel("Save receipt");
  document.getElementById("recordDrawerGroup").textContent="Inventory";
  document.getElementById("recordDrawerTitle").textContent="Material voucher receipt";
  document.querySelector(".form-preview-message").textContent="Enter quantities actually received. Unreceived quantities remain in transit.";
  const form=document.getElementById("recordForm"),fields=document.getElementById("recordFormFields");
  const submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading voucher…</p>';
  submit.disabled=true;
  drawer.show();
  const version=formRequestVersion,user=state.user;
  const stillCurrent=()=>state.page==="materialTransfers"&&state.user===user&&formRequestVersion===version;
  try{
    const voucher=await api.getMaterialVoucher(voucherId);
    if(!stillCurrent())return;
    const rows=voucher.lines||[];
    if(!rows.length)throw new Error("Voucher has no material lines.");
    fields.innerHTML='<input type="hidden" name="transferMode" value="receiveVoucher"><input type="hidden" name="voucherId" value="'+e(voucher.id)+'">'+
      '<div class="col-12"><strong>MV-'+e(String(voucher.id).padStart(6,"0"))+'</strong><p class="small text-secondary">'+e(rows[0].fromLocation)+' → '+e(rows[0].toLocation)+'</p></div>'+
      '<div class="col-12 table-responsive"><table class="table table-sm align-middle"><thead><tr><th>Material</th><th>Sent</th><th>Received</th><th>Loss</th><th>In transit</th><th>Receive now</th></tr></thead><tbody>'+
      rows.map(x=>'<tr><td>'+e(x.materialName)+' ('+e(x.unit)+')</td><td>'+number.format(x.quantity)+'</td><td>'+number.format(x.receivedQuantity)+'</td><td>'+number.format(x.lostQuantity)+'</td><td>'+number.format(x.remainingQuantity)+'</td><td>'+
        (x.remainingQuantity>0?'<input class="form-control form-control-sm voucher-receipt-qty" type="number" min="0" max="'+e(x.remainingQuantity)+'" step="0.001" value="0" aria-label="Receive '+e(x.materialName)+'" data-transfer-id="'+e(x.id)+'" data-request-id="'+e(newTransferRequestId())+'" required>':'—')+'</td></tr>').join("")+
      '</tbody></table></div><div class="col-12"><label class="form-label" for="voucherReceiptRemarks">Remarks (optional)</label><input class="form-control" id="voucherReceiptRemarks" name="remarks" maxlength="200"></div>';
    form.reset();
    foldOptionalFields(form,["remarks"],"Remarks (optional)");
    const quantities=[...fields.querySelectorAll(".voucher-receipt-qty")];
    const validate=()=>{submit.disabled=!(quantities.some(x=>Number(x.value)>0)&&quantities.every(x=>x.checkValidity()));};
    quantities.forEach(x=>x.addEventListener("input",validate));
    validate();
  }catch(error){
    if(stillCurrent())fields.innerHTML='<p class="small text-danger" role="alert">'+e(error.message)+'</p>';
  }
}

async function showMaterialTransferForm(row=null,mode="dispatch"){
  if(state.page!=="materialTransfers"||!canEdit("materialTransfers")||
     (mode==="loss"&&state.user?.role!=="Admin"))return;
  state.editId=null;
  const action=mode==="dispatch"?"Dispatch material":mode==="receive"?"Receive material":"Resolve transfer loss";
  setSaveLabel(mode==="dispatch"?"Save dispatch":mode==="receive"?"Save receipt":"Record loss");
  document.getElementById("recordDrawerGroup").textContent="Inventory";
  document.getElementById("recordDrawerTitle").textContent=action;
  document.querySelector(".form-preview-message").textContent=mode==="dispatch"
    ?"Posting removes source stock and places it in transit until received."
    :mode==="receive"?"Only received quantity becomes available at the destination."
    :"Confirmed shortage or damage removes the specified stock from transit. Record the reason.";
  const form=document.getElementById("recordForm"),fields=document.getElementById("recordFormFields");
  const submit=form.querySelector('[type="submit"]');
  const id=newTransferRequestId();
  const hidden='<input type="hidden" name="requestId" value="'+e(id)+'"><input type="hidden" name="transferMode" value="'+e(mode)+'">';
  const qty='<div class="col-sm-6"><label class="form-label" for="transferQty">Quantity</label><input type="number" class="form-control" id="transferQty" name="quantity" min="0.001" max="'+e(row?row.remaining:1000000)+'" step="0.001" required></div>';
  const remarks='<div class="col-12"><label class="form-label" for="transferRemarks">'+(mode==="loss"?"Reason":"Remarks (optional)")+'</label><input class="form-control" id="transferRemarks" name="remarks" maxlength="200" '+(mode==="loss"?"required":"")+'></div>';
  submit.disabled=true;
  if(row){
    fields.innerHTML=hidden+'<input type="hidden" name="transferId" value="'+e(row.id)+'"><div class="col-12"><strong>'+e(row.number)+' · '+e(row.material)+'</strong><p class="small text-secondary mb-1">'+e(row.from)+' → '+e(row.to)+'</p><p class="small mb-0">In transit: '+number.format(row.remaining)+' '+e(row.unit)+' · '+money.format(row.remainingValue)+'</p></div>'+
      (mode==="loss"?'<div class="col-sm-6"><label for="transferLossKind" class="form-label">Discrepancy type</label><select class="form-select" id="transferLossKind" name="kind" required><option value="">Select type</option><option>Shortage</option><option>Damage</option></select></div>':'')+qty+remarks;
    form.reset();
    if(mode!=="loss")foldOptionalFields(form,["remarks"],"Remarks (optional)");
    submit.disabled=false;drawer.show();return;
  }
  fields.innerHTML='<p class="small text-secondary">Loading stock locations and materials…</p>';
  drawer.show();
  const version=formRequestVersion,user=state.user;
  const stillCurrent=()=>state.page==="materialTransfers"&&state.user===user&&formRequestVersion===version;
  try{
    const [locations,materials]=await Promise.all([loadActiveOptions("stockLocations"),loadActiveOptions("items")]);
    if(!stillCurrent())return;
    const locationOptions='<option value="">Select location</option>'+locations.map(x=>'<option value="'+(x.locationType==="Warehouse"?"warehouse:":"")+x.id+'">'+e((x.locationType==="Warehouse"?"Warehouse":x.projectName)+" / "+x.name)+'</option>').join("");
    const materialOptions='<option value="">Select material</option>'+materials.map(x=>'<option value="'+x.id+'">'+e(x.code+" · "+x.name+" ("+x.unit+")")+'</option>').join("");
    fields.innerHTML=hidden+
      '<div class="col-12"><label for="transferFrom" class="form-label">From location</label><select class="form-select" id="transferFrom" name="fromLocation" required>'+locationOptions+'</select></div>'+
      '<div class="col-12"><label for="transferTo" class="form-label">To location</label><select class="form-select" id="transferTo" name="toLocation" required>'+locationOptions+'</select></div>'+
      '<div class="col-12" id="transferLines"></div><div class="col-12"><button type="button" class="btn btn-sm btn-outline-primary" id="addTransferLine" data-add-row>Add material</button></div>'+remarks;
    form.reset();
    foldOptionalFields(form,["remarks"],"Remarks (optional)");
    const from=form.elements.namedItem("fromLocation"),to=form.elements.namedItem("toLocation"),lines=document.getElementById("transferLines");
    const add=document.getElementById("addTransferLine");
    const states=new Map();
    function validate(){
      to.setCustomValidity(from.value&&from.value===to.value?"Choose a different destination.":"");
      const selected=[...states.values()].map(x=>x.material.value);
      const duplicate=selected.some((id,i)=>id&&selected.indexOf(id)!==i);
      for(const x of states.values())x.material.setCustomValidity(x.material.value&&selected.filter(id=>id===x.material.value).length>1?"Material already selected.":"");
      submit.disabled=!(from.value&&to.value&&from.value!==to.value&&!duplicate&&states.size>0&&
        [...states.values()].every(x=>x.available!==null&&x.available>0&&x.material.value&&x.quantity.value&&x.quantity.checkValidity()));
      add.disabled=states.size>=100;
    }
    async function lookup(x){
      const current=++x.version;x.available=null;x.quantity.max="1000000";validate();
      if(!from.value||!x.material.value){x.preview.textContent="Select source and material to check stock.";return;}
      x.preview.textContent="Checking available stock…";
      try{
        const filter=from.value.startsWith("warehouse:")?{warehouseId:Number(from.value.split(":")[1])}:{siteId:Number(from.value)};
        const response=await api.list("valuation",{...filter,materialId:Number(x.material.value),page:1,pageSize:1});
        if(!stillCurrent()||current!==x.version||!x.material.isConnected)return;
        const stock=response.items?.[0];x.available=Number(stock?.quantity||0);
        x.quantity.max=String(Math.min(1000000,Math.max(0,x.available)));
        x.preview.textContent="Available stock: "+number.format(x.available)+" "+(stock?.unit||"");
        validate();
      }catch(error){
        if(!stillCurrent()||current!==x.version||!x.material.isConnected)return;
        x.preview.textContent="Unable to verify available stock: "+error.message;
        validate();
      }
    }
    function addLine(){
      if(states.size>=100)return;
      const line=document.createElement("div");
      line.className="transfer-line border rounded p-2 mb-2";
      line.innerHTML='<div class="row g-2 align-items-end"><div class="col-sm-7"><label class="form-label">Material<select class="form-select transfer-material" required>'+materialOptions+'</select></label></div>'+
        '<div class="col-sm-3"><label class="form-label">Quantity<input class="form-control transfer-quantity" type="number" min="0.001" max="1000000" step="0.001" required></label></div>'+
        '<div class="col-sm-2"><button type="button" class="btn btn-sm btn-outline-danger transfer-remove" aria-label="Remove material">Remove</button></div>'+
        '<div class="col-12 small text-secondary transfer-available" role="status" aria-live="polite">Select source and material to check stock.</div></div>';
      lines.appendChild(line);
      const x={material:line.querySelector(".transfer-material"),quantity:line.querySelector(".transfer-quantity"),preview:line.querySelector(".transfer-available"),available:null,version:0};
      states.set(line,x);
      x.material.addEventListener("change",()=>lookup(x));
      x.quantity.addEventListener("input",validate);
      line.querySelector(".transfer-remove").addEventListener("click",()=>{states.delete(line);line.remove();if(!states.size)addLine();validate();});
      validate();
    }
    from.addEventListener("change",()=>{for(const x of states.values())lookup(x);});
    to.addEventListener("change",validate);add.addEventListener("click",()=>{addLine();formDirty=true;lines.lastElementChild?.querySelector(".transfer-material")?.focus();});
    addLine();
    validate();
  }catch(error){
    if(!stillCurrent())return;
    fields.innerHTML='<p class="text-danger small" role="alert">'+e(error.message)+'</p>';
  }
}

async function showOpeningForm() {
  if(state.page!=="opening"||!canEdit("opening"))return;
  state.editId=null;setSaveLabel("Save opening stock");
  document.getElementById("recordDrawerGroup").textContent="Inventory";
  document.getElementById("recordDrawerTitle").textContent="New opening stock voucher";
  document.querySelector(".form-preview-message").textContent="Opening stock can be posted once per location and material.";
  const fields=document.getElementById("recordFormFields"),form=document.getElementById("recordForm"),submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading stock locations and materials…</p>';
  submit.disabled=true;drawer.show();
  const version=formRequestVersion,user=state.user;
  const current=()=>state.page==="opening"&&state.user===user&&formRequestVersion===version;
  try{
    const [locations,materials]=await Promise.all([loadActiveOptions("stockLocations").then(items=>items.filter(x=>!state.project||x.projectId===Number(state.project))),loadActiveOptions("items")]);
    if(!current())return;
    const locOptions=locations.map(x=>'<option value="'+(x.locationType==="Warehouse"?"warehouse:":"")+e(x.id)+'">'+e((x.locationType==="Warehouse"?"Warehouse":x.projectName)+" / "+x.name)+'</option>').join("");
    const materialOptions=materials.map(x=>'<option value="'+e(x.id)+'">'+e(x.code+" · "+x.name+" ("+x.unit+")")+'</option>').join("");
    fields.innerHTML='<input type="hidden" name="requestId" value="'+e(newTransferRequestId())+'"><div class="col-12"><label for="field_siteId" class="form-label">Stock location</label><select class="form-select" id="field_siteId" name="siteId" required><option value="">Select site or warehouse</option>'+locOptions+'</select></div>'+
      '<div class="col-12" id="openingLines"></div><div class="col-12"><button type="button" class="btn btn-outline-primary btn-sm" id="addOpeningLine" data-add-row>Add material</button></div><p class="col-12 small fw-semibold mb-0" id="openingStockPreview" role="status" aria-live="polite">Enter material quantities and costs.</p>';
    if(state.project)fields.querySelector("#field_siteId").insertAdjacentHTML("afterend",'<p class="form-text mb-0">Only sites in the selected project are shown. To post warehouse opening stock, close this form and select All projects.</p>');
    const container=fields.querySelector("#openingLines"),add=fields.querySelector("#addOpeningLine"),preview=fields.querySelector("#openingStockPreview");
    const rows=()=>[...container.querySelectorAll(".opening-line")];
    function previewOpening(){
      if(!current()||formSaving)return;
      const lines=rows(),ids=lines.map(row=>row.querySelector(".opening-material").value).filter(Boolean);
      const duplicate=new Set(ids).size!==ids.length;
      let cents=0;
      const valid=Boolean(fields.querySelector("#field_siteId").value)&&lines.length>0&&
        lines.every(row=>[...row.querySelectorAll("select,input")].every(input=>input.value!==""&&input.checkValidity()));
      for(const row of lines){
        const qty=Number(row.querySelector(".opening-qty").value),cost=Number(row.querySelector(".opening-cost").value);
        const amount=contract.lineAmount(qty,cost);
        row.querySelector("output").textContent=money.format(amount);
        cents+=Math.round(amount*100);
        row.querySelector(".invoice-line-remove").disabled=lines.length===1;
      }
      preview.textContent=duplicate?"Each material may appear only once.":lines.length+" material line(s) · Opening value: "+money.format(cents/100);
      submit.disabled=!valid||duplicate;add.disabled=lines.length>=100||!materials.length||!locations.length;
    }
    let seq=0;
    function addLine(){
      if(rows().length>=100)return;
      const row=document.createElement("div"),id=++seq;
      row.className="opening-line invoice-line-grid purchase-grid border-bottom pb-2 mb-2";
      row.innerHTML='<label><span class="form-label">Material</span><select class="form-select opening-material" name="materialId" '+(id===1?'id="field_materialId" ':'')+'required><option value="">Select material</option>'+materialOptions+'</select></label>'+
        '<label><span class="form-label">Quantity</span><input class="form-control opening-qty" name="quantity" type="number" min="0.001" max="1000000" step="0.001" required></label>'+
        '<label><span class="form-label">Unit cost (₹)</span><input class="form-control opening-cost" name="unitCost" type="number" min="0" max="1000000" step="0.01" required></label>'+
        '<div class="invoice-line-amount"><span class="form-label">Value</span><output>—</output></div>'+
        '<button type="button" class="btn btn-outline-danger invoice-line-remove" aria-label="Remove material">×</button>';
      container.appendChild(row);
      row.querySelector(".invoice-line-remove").addEventListener("click",()=>{if(rows().length>1){row.remove();formDirty=true;previewOpening();}});
      row.addEventListener("input",previewOpening);row.addEventListener("change",previewOpening);
      previewOpening();
      if(id>1)row.querySelector(".opening-material").focus();
    }
    fields.querySelector("#field_siteId").addEventListener("change",previewOpening);
    add.addEventListener("click",()=>{addLine();formDirty=true;});
    fields.onopeningvoucherrevalidate=previewOpening;
    form.reset();addLine();
    if(!locations.length||!materials.length){preview.textContent="Create active locations and materials before posting.";submit.disabled=true;}
  }catch(error){if(current()){fields.textContent=error.message;submit.disabled=true;}}
}

async function showSiteIssueVoucherForm(){
  if(state.page!=="siteIssues"||!canEdit("siteIssues"))return;
  state.editId=null;
  setSaveLabel("Save issue");
  document.getElementById("recordDrawerGroup").textContent="Inventory";
  document.getElementById("recordDrawerTitle").textContent="New material issue voucher";
  document.querySelector(".form-preview-message").textContent="Posts the materials to the selected site.";
  const form=document.getElementById("recordForm"),fields=document.getElementById("recordFormFields");
  const submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading sites and materials…</p>';
  submit.disabled=true;drawer.show();
  const version=formRequestVersion,user=state.user;
  const current=()=>state.page==="siteIssues"&&state.user===user&&formRequestVersion===version;
  try{
    const [sites,materials]=await Promise.all([loadActiveOptions("sites",state.project?{projectId:Number(state.project)}:{}),loadActiveOptions("items")]);
    if(!current())return;
    const siteOptions=sites.map(x=>'<option value="'+x.id+'">'+e(x.projectName+" / "+x.name)+'</option>').join("");
    const materialOptions=materials.map(x=>'<option value="'+x.id+'">'+e(x.code+" · "+x.name+" ("+x.unit+")")+'</option>').join("");
    fields.innerHTML='<input type="hidden" name="requestId" value="'+e(newTransferRequestId())+'">'+
      '<div class="col-12"><label class="form-label" for="field_siteId">Construction site</label><select class="form-select" id="field_siteId" name="siteId" required><option value="">Select site</option>'+siteOptions+'</select></div>'+
      '<div class="col-sm-6"><label class="form-label" for="field_workFront">Work / location (optional)</label><input class="form-control" id="field_workFront" name="workFront" maxlength="150"></div>'+
      '<div class="col-sm-6"><label class="form-label" for="field_issuedTo">Issued to</label><input class="form-control" id="field_issuedTo" name="issuedTo" maxlength="120" required></div>'+
      '<div class="col-12"><div class="d-flex justify-content-between align-items-center mb-2"><strong>Materials</strong></div><div id="issueLines" class="d-grid gap-2"></div><button type="button" class="btn btn-sm btn-outline-primary" id="addIssueLine" data-add-row>Add material</button><p class="small text-secondary mt-2 mb-0" id="issueLineMessage" role="status"></p></div>';
    form.reset();
    foldOptionalFields(form,["workFront"],"Additional details (optional)");
    const site=form.elements.namedItem("siteId"),container=fields.querySelector("#issueLines"),add=fields.querySelector("#addIssueLine");
    const message=fields.querySelector("#issueLineMessage"),positions=new Map();
    let next=0;
    const rows=()=>[...container.querySelectorAll(".issue-line")];
    function validate(){
      if(!current()||formSaving)return;
      const all=rows(),ids=all.map(row=>Number(row.querySelector(".issue-material").value));
      const duplicate=ids.some((id,i)=>id&&ids.indexOf(id)!==i);
      add.disabled=all.length>=50||!materials.length;
      let valid=!!site.value&&!duplicate&&all.length>0;
      for(const row of all){
        const quantity=row.querySelector(".issue-quantity"),label=row.querySelector(".issue-stock"),position=positions.get(row);
        const qty=Number(quantity.value);
        row.querySelector(".issue-remove").disabled=all.length===1;
        if(position?.stock){
          const stock=position.stock;
          label.textContent=quantity.value?
            "Available: "+number.format(stock.qty)+" "+stock.unit+" · Remaining: "+number.format(stock.qty-qty)+" "+stock.unit+
              (qty>stock.qty?" · Insufficient site stock.":""):
            "Available stock: "+number.format(stock.qty)+" "+stock.unit;
          if(!quantity.value||!quantity.checkValidity()||qty>stock.qty)valid=false;
        }else valid=false;
      }
      message.textContent=duplicate?"Each material may appear only once.":all.length+" material line(s) · stock rechecked on posting.";
      submit.disabled=!valid;
    }
    async function check(row){
      const materialId=Number(row.querySelector(".issue-material").value),siteId=Number(site.value);
      const label=row.querySelector(".issue-stock"),position={stock:null};
      positions.set(row,position);
      label.textContent=siteId&&materialId?"Checking available stock…":"Select site and material.";
      validate();
      if(!siteId||!materialId)return;
      try{
        const result=await api.list("valuation",{siteId,materialId,page:1,pageSize:1});
        if(!current()||!row.isConnected||positions.get(row)!==position)return;
        if(result.total!==1){label.textContent="No stock available at this site.";return;}
        const stock=result.items[0];
        position.stock={qty:Number(stock.quantity),unit:stock.unit};
        validate();
      }catch(error){
        if(current()&&row.isConnected&&positions.get(row)===position){label.textContent=error.message;validate();}
      }
    }
    function addLine(){
      if(rows().length>=50)return;
      const row=document.createElement("div");row.className="issue-line border rounded p-2";
      const n=next++;
      row.innerHTML='<label><span class="form-label">Material</span><select class="form-select issue-material" name="materialId" id="'+(n===0?"field_materialId":"issueMaterial"+n)+'" required><option value="">Select material</option>'+materialOptions+'</select></label>'+
        '<label><span class="form-label">Issue quantity</span><input class="form-control issue-quantity" name="quantity" type="number" min="0.001" max="1000000" step="0.001" required></label>'+
        '<div class="issue-stock text-secondary" id="'+(n===0?"stockAvailable":"issueStock"+n)+'" role="status">Select site and material.</div>'+
        '<button type="button" class="btn btn-sm btn-outline-danger issue-remove" aria-label="Remove material">×</button>';
      container.appendChild(row);
      row.querySelector(".issue-material").addEventListener("change",()=>check(row));
      row.querySelector(".issue-quantity").addEventListener("input",validate);
      row.querySelector(".issue-remove").addEventListener("click",()=>{if(rows().length>1){positions.delete(row);row.remove();formDirty=true;validate();}});
      validate();
    }
    site.addEventListener("change",()=>rows().forEach(check));
    add.addEventListener("click",()=>{addLine();formDirty=true;container.lastElementChild?.querySelector(".issue-material")?.focus();});
    fields.onissuevoucherrevalidate=validate;
    addLine();
    if(!sites.length||!materials.length)message.textContent="Create active sites and materials first.";
  }catch(error){if(current()){fields.textContent=error.message;submit.disabled=true;}}
}

async function showStockForm() {
  if(state.page!=="adjustment"||!canEdit("adjustment"))return;
  state.editId=null;setSaveLabel("Save adjustment");
  document.getElementById("recordDrawerGroup").textContent="Inventory";
  document.getElementById("recordDrawerTitle").textContent="New stock adjustment voucher";
  document.querySelector(".form-preview-message").textContent="Enter counted stock. Only changed quantities can be posted.";
  const fields=document.getElementById("recordFormFields"),form=document.getElementById("recordForm"),submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading stock locations and materials…</p>';
  submit.disabled=true;drawer.show();
  const version=formRequestVersion,user=state.user;
  const current=()=>state.page==="adjustment"&&state.user===user&&formRequestVersion===version;
  try{
    const [locations,materials]=await Promise.all([loadActiveOptions("stockLocations").then(items=>items.filter(x=>!state.project||x.projectId===Number(state.project))),loadActiveOptions("items")]);
    if(!current())return;
    const options=locations.map(x=>'<option value="'+(x.locationType==="Warehouse"?"warehouse:":"")+e(x.id)+'">'+e((x.locationType==="Warehouse"?"Warehouse":x.projectName)+" / "+x.name)+'</option>').join("");
    const materialOptions=materials.map(x=>'<option value="'+e(x.id)+'">'+e(x.code+" · "+x.name+" ("+x.unit+")")+'</option>').join("");
    fields.innerHTML='<input type="hidden" name="requestId" value="'+e(newTransferRequestId())+'"><div class="col-12"><label for="field_siteId" class="form-label">Stock location</label><select class="form-select" id="field_siteId" name="siteId" required><option value="">Select site or warehouse</option>'+options+'</select></div>'+
      '<div class="col-12" id="adjustmentLines"></div><div class="col-12 d-flex gap-2"><button type="button" class="btn btn-outline-primary btn-sm" id="addAdjustmentLine" data-add-row>Add material</button><button type="button" class="btn btn-outline-secondary btn-sm" id="refreshAdjustmentStock">Refresh book stock</button></div>'+
      '<div class="col-12"><label for="field_reason" class="form-label">Adjustment reason</label><input class="form-control" id="field_reason" name="reason" maxlength="200" required></div><p id="adjustmentMessage" class="col-12 small fw-semibold mb-0" role="status" aria-live="polite"></p>';
    const location=fields.querySelector("#field_siteId"),container=fields.querySelector("#adjustmentLines"),add=fields.querySelector("#addAdjustmentLine"),message=fields.querySelector("#adjustmentMessage");
    const rows=()=>[...container.querySelectorAll(".adjustment-line")];
    const positions=new Map(),versions=new Map();
    let seq=0;
    function previewStock(){
      if(!current()||formSaving)return;
      const all=rows(),ids=all.map(row=>row.querySelector(".adjustment-material").value).filter(Boolean);
      const duplicate=new Set(ids).size!==ids.length;
      let valid=Boolean(location.value)&&all.length>0&&!duplicate;
      for(const row of all){
        const stock=positions.get(row),quantity=row.querySelector(".adjustment-qty"),label=row.querySelector(".adjustment-stock");
        row.querySelector(".invoice-line-remove").disabled=all.length===1;
        if(!stock){valid=false;continue;}
        const qty=Number(quantity.value);
        if(quantity.value===""||!quantity.checkValidity()){
          label.textContent="Available stock: "+number.format(stock.qty)+" "+stock.unit;valid=false;continue;
        }
        const delta=qty-stock.qty;
        label.textContent="Available: "+number.format(stock.qty)+" "+stock.unit+" · Physical: "+number.format(qty)+" · Difference: "+number.format(delta)+" "+stock.unit;
        if(Math.round(delta*1000)===0)valid=false;
      }
      message.textContent=duplicate?"Each material may appear only once.":all.length+" material line(s) · Book quantities rechecked on posting. Remove unchanged lines.";
      submit.disabled=!valid;add.disabled=all.length>=50||!locations.length||!materials.length;
    }
    async function checkBalance(row,clearCount=true){
      const v=(versions.get(row)||0)+1;versions.set(row,v);positions.delete(row);delete row.dataset.bookQuantity;
      const quantity=row.querySelector(".adjustment-qty"),label=row.querySelector(".adjustment-stock");
      if(clearCount)quantity.value="";
      quantity.disabled=true;submit.disabled=true;
      const materialId=Number(row.querySelector(".adjustment-material").value),locationKey=location.value;
      if(!materialId||!locationKey){label.textContent="Select location and material.";previewStock();return;}
      label.textContent="Checking available stock…";
      try{
        const filter=locationKey.startsWith("warehouse:")?{warehouseId:Number(locationKey.split(":")[1])}:{siteId:Number(locationKey)};
        const response=await api.list("valuation",{...filter,materialId,page:1,pageSize:1});
        if(!current()||!row.isConnected||versions.get(row)!==v)return;
        if(response.total!==1){label.textContent="No posted stock record for this material at this location.";return;}
        const item=response.items[0],stock={qty:Number(item.quantity),unit:item.unit};
        positions.set(row,stock);row.dataset.bookQuantity=String(stock.qty);quantity.disabled=false;
        previewStock();
      }catch(error){if(current()&&row.isConnected&&versions.get(row)===v)label.textContent=error.message;}
    }
    function addLine(){
      if(rows().length>=50)return;
      const row=document.createElement("div"),id=++seq;
      row.className="adjustment-line issue-line border-bottom pb-2 mb-2";
      row.innerHTML='<label><span class="form-label">Material</span><select class="form-select adjustment-material" name="materialId" '+(id===1?'id="field_materialId" ':'')+'required><option value="">Select material</option>'+materialOptions+'</select></label>'+
        '<label><span class="form-label">Actual counted stock</span><input class="form-control adjustment-qty" name="physicalQuantity" type="number" min="0" max="1000000" step="0.001" required disabled></label>'+
        '<p class="small text-secondary adjustment-stock issue-stock mb-0" '+(id===1?'id="stockAvailable" ':'')+'aria-live="polite">Select location and material.</p>'+
        '<button type="button" class="btn btn-outline-danger invoice-line-remove" aria-label="Remove material">×</button>';
      container.appendChild(row);
      row.querySelector(".adjustment-material").addEventListener("change",()=>checkBalance(row));
      row.querySelector(".adjustment-qty").addEventListener("input",previewStock);
      row.querySelector(".invoice-line-remove").addEventListener("click",()=>{if(rows().length>1){positions.delete(row);versions.delete(row);row.remove();previewStock();}});
      previewStock();
      if(id>1)row.querySelector(".adjustment-material").focus();
    }
    location.addEventListener("change",()=>rows().forEach(row=>checkBalance(row)));
    add.addEventListener("click",()=>{addLine();formDirty=true;});
    fields.querySelector("#refreshAdjustmentStock").addEventListener("click",()=>rows().forEach(row=>checkBalance(row,false)));
    fields.onadjustmentvoucherrevalidate=previewStock;
    form.reset();addLine();
  }catch(error){if(current()){fields.textContent=error.message;submit.disabled=true;}}
}

async function showPurchaseDraftForm(invoice=null) {
  if(state.page!=="purchase"||!canEdit("purchase")||(invoice&&invoice.status!=="Draft"))return;
  state.editId=invoice?.id??null;
  state.purchaseDraftVersion=invoice?.draftVersion??null;
  state.paymentInvoiceId=null;
  state.returnInvoiceId=null;
  const mayReceiveNow=state.user?.role==="Admin";
  setSaveLabel("Save Draft");
  document.getElementById("recordDrawerGroup").textContent="Purchase";
  document.getElementById("recordDrawerTitle").textContent=invoice?"Edit purchase invoice":"New purchase invoice";
  document.querySelector(".form-preview-message").textContent=
    mayReceiveNow?"Save & Receive posts stock and supplier payable together. Save Draft keeps the invoice unposted.":"Draft only — stock and payable update on receipt.";
  const fields=document.getElementById("recordFormFields");
  const submit=document.querySelector("#recordForm button[type=submit]");
  const receiveButton=mayReceiveNow?document.createElement("button"):null;
  if(receiveButton){
    // Draft remains the first submit control, including the form's Enter-key default.
    submit.classList.remove("btn-primary");
    submit.classList.add("btn-outline-secondary");
    receiveButton.type="submit";
    receiveButton.id="purchaseReceiveButton";
    receiveButton.className="btn btn-primary";
    receiveButton.textContent="Save & Receive";
    receiveButton.disabled=true;
    submit.after(receiveButton);
  }
  const setActionsDisabled=disabled=>{
    submit.disabled=disabled;
    if(receiveButton)receiveButton.disabled=disabled;
  };
  fields.innerHTML='<div class="text-secondary small">Loading suppliers, sites and materials…</div>';
  setActionsDisabled(true);
  drawer.show();
  const formVersion=formRequestVersion;

  try {
    const [suppliers,sites,materials]=await Promise.all([
      loadActiveOptions("suppliers"),
      loadActiveOptions("stockLocations"),
      loadActiveOptions("items")
    ]);
    if(state.page!=="purchase"||formRequestVersion!==formVersion)return;
    const options=(items, label)=>`<option value="">Select ${e(label)}</option>${items.map(item=>`<option value="${item.id}">${e(item.code)} · ${e(item.name)}</option>`).join("")}`;
    const materialOptions='<option value="">Select material</option>'+materials.map(item=>`<option value="${item.id}">${e(item.code)} · ${e(item.name)} (${e(item.unit)})</option>`).join("");
    fields.innerHTML=`<div class="col-12 col-md-6"><label class="form-label" for="purchaseSupplier">Supplier</label><select class="form-select" name="supplierId" id="purchaseSupplier" required>${options(suppliers,"supplier")}</select></div><div class="col-12 col-md-6"><label class="form-label" for="purchaseSite">Receive material at</label><select class="form-select" name="siteId" id="purchaseSite" required><option value="">Select site or warehouse</option>${sites.map(site=>`<option value="${site.locationType==="Warehouse"?"warehouse:":""}${site.id}">${e(site.locationType==="Warehouse"?"Warehouse":site.projectName)} / ${e(site.name)}</option>`).join("")}</select></div><div class="col-sm-6"><label class="form-label" for="purchaseNumber">Supplier invoice no.</label><input class="form-control" id="purchaseNumber" name="invoiceNumber" maxlength="60" required></div><div class="col-sm-6"><label class="form-label" for="purchaseDate">Invoice date</label><input class="form-control" id="purchaseDate" name="invoiceDate" type="date" required></div><div class="col-12"><label class="form-label" for="purchaseNotes">Notes (optional)</label><textarea class="form-control" id="purchaseNotes" name="notes" maxlength="500" rows="2"></textarea></div><div class="col-12"><div class="d-flex justify-content-between align-items-center mb-2"><strong>Materials</strong></div><div id="purchaseLines"></div><button type="button" class="btn btn-sm btn-outline-primary" id="addPurchaseLine" data-add-row>Add material</button><div id="purchaseDraftTotals" class="text-end fw-semibold mt-2" role="status" aria-live="polite">Invoice total: ₹0.00</div><p class="small text-danger mb-0" id="purchaseDuplicateNote" role="alert" hidden>Each material can appear only once on an invoice.</p></div>`;
    const form=document.getElementById("recordForm");
    form.reset();
    const today=new Date();
    form.elements.namedItem("invoiceDate").value=
      [today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
        String(today.getDate()).padStart(2,"0")].join("-");

    const lines=fields.querySelector("#purchaseLines");
    function updateDraftTotal(){
      const amount=[...lines.querySelectorAll(".purchase-line")].reduce((sum,row)=>{
        const qty=Number(row.querySelector('[name="lineQuantity"]').value)||0;
        const rate=Number(row.querySelector('[name="lineUnitPrice"]').value)||0;
        const lineTotal=contract.lineAmount(qty,rate);
        row.querySelector(".purchase-line-total").textContent=money.format(lineTotal);
        return sum+lineTotal;
      },0);
      const selected=[...lines.querySelectorAll('[name="lineMaterialId"]')]
        .map(input=>input.value).filter(Boolean);
      const duplicate=new Set(selected).size!==selected.length;
      const note=fields.querySelector("#purchaseDuplicateNote");
      note.hidden=!duplicate;setActionsDisabled(duplicate||!sites.length||!suppliers.length||!materials.length);
      fields.querySelector("#purchaseDraftTotals").textContent=
        "Invoice total: "+money.format(amount);
      for(const line of lines.querySelectorAll(".purchase-line")){
        const material=materials.find(item=>item.id===Number(line.querySelector('[name="lineMaterialId"]').value));
        line.querySelector(".purchase-qty-label").textContent=material?"Qty ("+material.unit+")":"Qty";
      }
    }
    lines.addEventListener("input",updateDraftTotal);
    lines.addEventListener("change",updateDraftTotal);
    function addLine(saved=null){
      if(lines.children.length>=50)return;
      const row=document.createElement("div");
      row.className="purchase-line border rounded p-2 mb-2";
      row.innerHTML=`<div class="invoice-line-grid purchase-grid"><label class="invoice-line-material"><span class="form-label">Material</span><select class="form-select" name="lineMaterialId" required>${materialOptions}</select></label><label><span class="form-label purchase-qty-label">Qty</span><input type="number" class="form-control" name="lineQuantity" min="0.001" max="1000000" step="0.001" required></label><label><span class="form-label">Rate (₹)</span><input type="number" class="form-control" name="lineUnitPrice" min="0" max="1000000" step="0.01" required></label><div class="invoice-line-amount"><span class="form-label">Amount</span><output class="purchase-line-total" aria-live="polite">₹0.00</output></div><button type="button" class="btn btn-outline-secondary btn-sm remove-purchase-line invoice-line-remove" aria-label="Remove material line">×</button></div>`;
      const materialInput=row.querySelector('[name="lineMaterialId"]');
      if(saved){
        materialInput.value=String(saved.materialId);
        row.querySelector('[name="lineQuantity"]').value=saved.quantity;
        row.querySelector('[name="lineUnitPrice"]').value=saved.unitPrice;
      }
      lines.appendChild(row);
      fields.querySelector("#addPurchaseLine").disabled=lines.children.length>=50;
      updateDraftTotal();
      lines.querySelectorAll(".remove-purchase-line").forEach(button=>{button.disabled=lines.children.length===1;});
    }
    fields.querySelector("#addPurchaseLine").addEventListener("click",()=>{addLine();formDirty=true;lines.lastElementChild?.querySelector("select")?.focus();});
    lines.addEventListener("click",event=>{
      if(!event.target.closest(".remove-purchase-line")||lines.children.length<=1)return;
      event.target.closest(".purchase-line").remove();formDirty=true;
      fields.querySelector("#addPurchaseLine").disabled=false;
      updateDraftTotal();
      lines.querySelectorAll(".remove-purchase-line").forEach(button=>{button.disabled=lines.children.length===1;});
    });
    if(invoice){
      form.elements.namedItem("supplierId").value=String(invoice.supplierId);
      form.elements.namedItem("siteId").value=invoice.warehouseId?"warehouse:"+invoice.warehouseId:String(invoice.siteId);
      form.elements.namedItem("invoiceNumber").value=invoice.number;
      form.elements.namedItem("invoiceDate").value=invoice.date;
      form.elements.namedItem("notes").value=invoice.notes??"";
      invoice.lines.forEach(line=>addLine(line));
    }else addLine();
    foldOptionalFields(form,["notes"],"Notes (optional)");
    if(!sites.length||!suppliers.length||!materials.length){
      fields.insertAdjacentHTML("beforeend",
        '<p class="text-danger small mb-0">'+[
          !suppliers.length?(canEdit("suppliers")?'No active suppliers. <a href="#suppliers">Open Supplier Master</a>.':'Ask an Admin or Accountant to create or activate a supplier.'):null,
          !sites.length?'No active stock locations. Create or activate a site or warehouse first.':null,
          !materials.length?(canEdit("items")?'No active materials. <a href="#items">Open Material Master</a>.':'Ask an authorized user to create or activate materials.'):null
        ].filter(Boolean).join(" ")+'</p>');
    }
    updateDraftTotal();
  } catch(error){
    if(formRequestVersion!==formVersion)return;
    fields.textContent=error.message;
    setActionsDisabled(true);
  }
}

function showSupplierPaymentReversalForm(payment) {
  if(state.page!=="purchasePayments" || state.user?.role!=="Admin" ||
     payment.status==="Reversed")return;
  state.reverseSupplierPaymentId=payment.id;
  setSaveLabel("Confirm payment reversal");
  document.getElementById("recordDrawerGroup").textContent="Supplier Payments";
  document.getElementById("recordDrawerTitle").textContent="Reverse supplier payment";
  document.querySelector(".form-preview-message").textContent=
    payment.status==="Funded"
      ? "Correction only: this restores the Cash/Bank balance. Confirm funds were returned or the original funding entry was incorrect."
      : "This corrects supplier payable; unallocated payments do not affect Cash/Bank.";
  const fields=document.getElementById("recordFormFields");
  const funded=payment.status==="Funded";
  const fundingConfirmation=funded
    ? '<div class="col-12"><label class="small"><input type="checkbox" class="form-check-input me-2" name="fundsRestoredConfirmed" required>I confirm money was returned or the original funding entry was wrong.</label></div>'
    : "";
  fields.innerHTML=`<div class="col-12"><p class="fw-semibold mb-1">${e(payment.referenceNumber)} · ${e(payment.supplier)}</p><p class="small text-secondary">Payment: ${money.format(payment.amount)} (${e(payment.status)})</p></div><div class="col-12"><label class="form-label" for="supplierReversalDate">Reversal date</label><input class="form-control" name="reversalDate" id="supplierReversalDate" type="date" min="${e(payment.date)}" required></div><div class="col-12"><label class="form-label" for="supplierReversalReason">Reason</label><textarea class="form-control" name="reason" id="supplierReversalReason" maxlength="200" rows="2" required></textarea></div>${fundingConfirmation}<div class="col-12"><label class="small"><input type="checkbox" class="form-check-input me-2" name="confirmed" required>I confirm this supplier payment needs correction.</label></div>`;
  const form=document.getElementById("recordForm");
  form.reset();
  const today=new Date();
  form.elements.namedItem("reversalDate").value=
    [today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
     String(today.getDate()).padStart(2,"0")].join("-");
  form.querySelector('[type="submit"]').disabled=false;
  drawer.show();
}

function showReceiptReversalForm(receipt) {
  if(state.page!=="customerReceipts" || state.user?.role!=="Admin" ||
     receipt.status!=="Recorded")return;
  state.reverseReceiptId=receipt.id;
  setSaveLabel("Confirm receipt reversal");
  document.getElementById("recordDrawerGroup").textContent="Customer Receipts";
  document.getElementById("recordDrawerTitle").textContent="Reverse recorded receipt";
  document.querySelector(".form-preview-message").textContent=
    "Accounting correction only. This restores the customer balance and reduces the Cash/Bank balance. It does not send money or initiate a refund.";
  const fields=document.getElementById("recordFormFields");
  fields.innerHTML=`<div class="col-12"><p class="fw-semibold mb-1">${e(receipt.reference)} · ${e(receipt.customer)}</p><p class="small text-secondary">Receipt: ${money.format(receipt.amount)} from ${e(receipt.account)}</p></div><div class="col-12"><label class="form-label" for="reversalDate">Reversal date</label><input class="form-control" name="reversalDate" id="reversalDate" type="date" min="${e(receipt.date)}" required></div><div class="col-12"><label class="form-label" for="reversalReason">Reason</label><textarea class="form-control" name="reason" id="reversalReason" maxlength="200" rows="2" required></textarea></div><div class="col-12"><label class="small"><input type="checkbox" class="form-check-input me-2" name="confirmed" required>I confirm this receipt was recorded in error.</label></div>`;
  const form=document.getElementById("recordForm");
  form.reset();
  const today=new Date();
  form.elements.namedItem("reversalDate").value=
    [today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
     String(today.getDate()).padStart(2,"0")].join("-");
  form.querySelector('[type="submit"]').disabled=false;
  drawer.show();
}

function showMoneyAccountForm() {
  const page=state.page;
  if(!["cash","bank"].includes(page)||!canEdit(page))return;
  state.editId=null;
  state.transferFromAccountId=null;
  setSaveLabel("Save account");
  document.getElementById("recordDrawerGroup").textContent="Accounts";
  document.getElementById("recordDrawerTitle").textContent=
    page==="cash"?"New cash account":"New bank account";
  document.querySelector(".form-preview-message").textContent=
    "Opening balance is recorded once.";
  const bankFields=page==="bank"
    ? '<div class="col-12"><label class="form-label" for="bankName">Bank name</label><input class="form-control" name="bankName" id="bankName" maxlength="120" required></div><div class="col-12"><label class="form-label" for="accountLast4">Account last 4 digits (optional)</label><input class="form-control" name="accountLast4" id="accountLast4" inputmode="numeric" pattern="[0-9]{4}" maxlength="4" placeholder="1234"></div>'
    : "";
  document.getElementById("recordFormFields").innerHTML=
    '<div class="col-12"><label class="form-label" for="accountName">Account name</label><input class="form-control" name="name" id="accountName" maxlength="150" required></div>'+
    bankFields+
    '<div class="col-sm-6"><label class="form-label" for="accountOpeningDate">Opening date</label><input class="form-control" type="date" name="openingDate" id="accountOpeningDate" required></div>'+
    '<div class="col-sm-6"><label class="form-label" for="accountOpeningBalance">Opening amount (₹)</label><input class="form-control" name="openingBalance" type="number" id="accountOpeningBalance" min="0" max="1000000000000" step="0.01" required></div>';
  const form=document.getElementById("recordForm");form.reset();
  if(page==="bank")foldOptionalFields(form,["accountLast4"],"Account identification (optional)");
  form.elements.namedItem("openingBalance").value="0";
  const now=new Date();
  form.elements.namedItem("openingDate").value=
    [now.getFullYear(),String(now.getMonth()+1).padStart(2,"0"),
      String(now.getDate()).padStart(2,"0")].join("-");
  form.querySelector('[type="submit"]').disabled=false;
  drawer.show();
}

async function showMoneyTransferForm(account=null) {
  const page=state.page,user=state.user;
  if(!["cash","bank","moneyTransfers"].includes(page) ||
     !["Admin","Accountant"].includes(user?.role) ||
     (account && ((account.status ? account.status!=="Active" : !account.isActive) || account.balance<=0)))return;
  state.transferFromAccountId=null;
  setSaveLabel("Save transfer");
  document.getElementById("recordDrawerGroup").textContent="Accounts";
  document.getElementById("recordDrawerTitle").textContent="Internal account transfer";
  document.querySelector(".form-preview-message").textContent=
    "Record money already moved between your accounts. The software does not send money; balances are rechecked on save.";
  const fields=document.getElementById("recordFormFields");
  const form=document.getElementById("recordForm");
  const submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading active accounts…</p>';
  submit.disabled=true;
  drawer.show();
  const formVersion=formRequestVersion;
  const current=()=>state.page===page&&state.user===user&&formRequestVersion===formVersion;
  try{
    const [cash,bank]=await Promise.all([
      loadActiveOptions("cash",{type:"Cash"}),
      loadActiveOptions("bank",{type:"Bank"})
    ]);
    if(!current())return;
    const accounts=[...cash,...bank];
    const sources=accounts.filter(x=>Number(x.balance)>0);
    fields.innerHTML=`<div class="col-12"><label class="form-label" for="transferSource">From account *</label><select class="form-select" name="fromAccountId" id="transferSource" required><option value="">Select source</option>${sources.map(x=>`<option value="${x.id}">${e(x.name)} · ${e(x.code)} · ${money.format(x.balance)}</option>`).join("")}</select></div><div class="col-12"><label class="form-label" for="transferDestination">To account *</label><select class="form-select" name="toAccountId" id="transferDestination" required><option value="">Select destination</option></select></div><div class="col-sm-6"><label class="form-label" for="transferReference">Voucher reference *</label><input class="form-control" name="reference" id="transferReference" maxlength="80" required></div><div class="col-sm-6"><label class="form-label" for="transferDate">Transfer date *</label><input class="form-control" type="date" name="transferDate" id="transferDate" required></div><div class="col-12"><label class="form-label" for="transferAmount">Amount (₹) *</label><input class="form-control" name="amount" type="number" id="transferAmount" min="0.01" step="0.01" required></div><div class="col-12"><label class="form-label" for="transferNotes">Notes (optional)</label><textarea class="form-control" name="notes" id="transferNotes" maxlength="300" rows="2"></textarea></div><p class="col-12 small fw-semibold mb-0" id="transferPreview" role="status" aria-live="polite"></p>`;
    form.reset();
    foldOptionalFields(form,["notes"],"Notes (optional)");
    const today=new Date();
    const dateField=form.elements.namedItem("transferDate");
    dateField.value=[today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),String(today.getDate()).padStart(2,"0")].join("-");
    const sourceSelect=fields.querySelector("#transferSource"),destinationSelect=fields.querySelector("#transferDestination");
    const amountInput=fields.querySelector("#transferAmount"),preview=fields.querySelector("#transferPreview");
    function update(){
      if(!current()||formSaving)return;
      const source=sources.find(x=>x.id===Number(sourceSelect.value));
      const destination=accounts.find(x=>x.id===Number(destinationSelect.value)&&x.id!==source?.id);
      state.transferFromAccountId=source?.id||null;
      amountInput.max=String(source?.balance??0);
      dateField.min=[source?.openingDate||"",destination?.openingDate||""].sort().at(-1);
      const amount=Number(amountInput.value),valid=source&&destination&&dateField.value&&dateField.checkValidity()&&
        amountInput.value&&amountInput.checkValidity()&&/^\d+(?:\.\d{1,2})?$/.test(amountInput.value)&&Number.isFinite(amount)&&amount>0&&amount<=Number(source.balance);
      submit.disabled=!valid;
      if(!sources.length||accounts.length<2){preview.textContent="Create two active accounts, including one with available funds.";return;}
      if(!source){preview.textContent="Select the paying account.";return;}
      if(!destination){preview.textContent="Available: "+money.format(source.balance)+" · Select destination.";return;}
      if(!valid){preview.textContent="Available: "+money.format(source.balance)+" · Enter a valid amount and date.";return;}
      const cents=Math.round(amount*100);
      const sourceAfter=(Math.round(source.balance*100)-cents)/100;
      const destAfter=(Math.round(destination.balance*100)+cents)/100;
      preview.textContent=source.name+": "+money.format(source.balance)+" → "+money.format(sourceAfter)+" · "+destination.name+": "+money.format(destination.balance)+" → "+money.format(destAfter);
    }
    function updateSource(){
      const value=destinationSelect.value,id=Number(sourceSelect.value);
      const destinations=accounts.filter(x=>id&&x.id!==id);
      destinationSelect.innerHTML='<option value="">Select destination</option>'+destinations.map(x=>`<option value="${x.id}">${e(x.name)} · ${e(x.code)}</option>`).join("");
      destinationSelect.value=destinations.some(x=>String(x.id)===value)?value:"";
      destinationSelect.disabled=!destinations.length;
      update();
    }
    sourceSelect.value=sources.some(x=>x.id===account?.id)?String(account.id):"";
    sourceSelect.addEventListener("change",updateSource);
    destinationSelect.addEventListener("change",update);
    amountInput.addEventListener("input",update);
    dateField.addEventListener("input",update);
    fields.onmoneytransferrevalidate=update;
    updateSource();
  }catch(error){
    if(current()){fields.textContent=error.message;submit.disabled=true;}
  }
}

async function showRaIssueForm(bill) {
  if(!data.billingEnabled)return;
  if(state.page!=="sales" || state.user?.role!=="Admin" ||
     bill.status!=="Draft" || bill.amount<=0)return;
  state.editId=null;
  state.issueRaId=bill.id;
  setSaveLabel("Issue RA bill");
  document.getElementById("recordDrawerGroup").textContent="RA Billing";
  document.getElementById("recordDrawerTitle").textContent="Issue verified RA bill";
  document.querySelector(".form-preview-message").textContent=
    "Issuing creates a customer receivable, not a receipt.";
  const fields=document.getElementById("recordFormFields");
  const submit=document.querySelector('#recordForm button[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading customers…</p>';
  submit.disabled=true;
  drawer.show();
  const formVersion=formRequestVersion;
  try {
    const customer=await api.getCustomer(bill.projectCustomerId);
    const customers=customer?.id===bill.projectCustomerId&&customer.isActive?[customer]:[];
    if(state.page!=="sales" || state.issueRaId!==bill.id||formRequestVersion!==formVersion)return;
    fields.innerHTML=`<div class="col-12"><p class="fw-semibold mb-1">${e(bill.number)} · ${e(bill.project)}</p><p class="text-secondary small">Measured work: ${money.format(bill.amount)}</p></div><div class="col-12"><label class="form-label">Bill-to client (from project)</label><p class="fw-semibold">${customers.length?e(customers[0].code+" · "+customers[0].name):"Unavailable"}</p><input type="hidden" name="customerId" id="raIssueCustomer" value="${customers.length?customers[0].id:""}"></div><div class="col-12"><label><input class="form-check-input me-2" name="measurementVerified" type="checkbox" required>I verified the measured work and the customer. Issue this RA bill once.</label></div>`;
    if(!customers.length)
      fields.insertAdjacentHTML("beforeend",
        '<p class="text-danger small">The linked project client must be active before issuing.</p>');
    submit.disabled=!customers.length;
  } catch(error){
    if(formRequestVersion!==formVersion)return;
    fields.textContent=error.message;submit.disabled=true;
  }
}

// Returns, credits, payments and receipts use one drawer: source selectors stay in
// place while the existing, validated posting form loads below them.
async function showReturnSourcePicker(page) {
  const receipt=page==="customerReceipts",payment=page==="purchasePayments",credit=page==="salesReturns";
  if(!["purchaseReturns","purchasePayments","salesReturns","customerReceipts"].includes(page) ||
    state.page!==page || !(state.user?.role==="Admin" ||
    ((receipt||payment) && state.user?.role==="Accountant")))return;
  state.editId=null;state.returnInvoiceId=null;state.collectRaId=null;
  state.paymentInvoiceId=null;state.creditRaId=null;state.issueRaId=null;
  const form=document.getElementById("recordForm");
  const fields=document.getElementById("recordFormFields");
  const submit=form.querySelector('[type="submit"]');
  setSaveLabel(receipt?"Save receipt":payment?"Save payment":credit?"Post credit note":"Save return");
  document.getElementById("recordDrawerGroup").textContent=receipt?"Customer Receipt":payment?"Supplier Payment":credit?"Sales Credit":"Purchase Return";
  document.getElementById("recordDrawerTitle").textContent=receipt?"Record customer payment":payment?"Record supplier payment":credit?"New sales credit note":"New purchase return voucher";
  document.querySelector(".form-preview-message").textContent=receipt
    ?"Updates customer dues and the receiving account together."
    :payment?"Updates supplier dues and the paying account together.":credit?"This reduces the bill amount due. No money is refunded and no stock is returned.":"Updates stock and supplier credit together.";
  fields.innerHTML=(receipt
    ? '<div class="col-12"><label class="form-label" for="receiptSourceCustomer">Customer</label><select id="receiptSourceCustomer" class="form-select" required disabled><option value="">Loading customers…</option></select></div>'
    : '')+
    '<div class="col-sm-6"><label class="form-label" for="returnSourceSearch">Search '+(receipt||credit?"RA bill":"purchase invoice")+'</label><input id="returnSourceSearch" type="search" class="form-control" maxlength="100" autocomplete="off" placeholder="'+(receipt?"Bill number":credit?"Bill number or customer":"Invoice number or supplier")+'"></div>'+
    '<div class="col-sm-6"><label class="form-label" for="returnSourceInvoice">'+(receipt||credit?"Pending RA bill":payment?"Unpaid / part-paid invoice":"Received invoice")+'</label><select id="returnSourceInvoice" class="form-select" required disabled><option value="">'+(receipt?"Select customer first":"Loading invoices…")+'</option></select></div>'+
    '<div class="col-12 small text-secondary"><span id="returnSourceStatus" role="status" aria-live="polite"></span> <button type="button" id="returnSourceMore" class="btn btn-link btn-sm p-0" hidden>Load more</button></div>'+
    '<div id="inlineSourceBody" style="display:contents"></div>';
  submit.disabled=true;drawer.show();
  const formVersion=formRequestVersion,user=state.user;
  const search=fields.querySelector("#returnSourceSearch"),select=fields.querySelector("#returnSourceInvoice");
  const customer=fields.querySelector("#receiptSourceCustomer"),notice=fields.querySelector("#returnSourceStatus"),moreButton=fields.querySelector("#returnSourceMore");
  const current=()=>state.user===user&&state.page===page&&formRequestVersion===formVersion&&select.isConnected;
  let rows=new Map(),version=0,debounce,loadedPage=0,selectedRow=null,selectedCustomer="";
  function replaceBody() {
    // Replacing the node (not just its children) invalidates pending stock/
    // account requests even when the same document is selected again.
    const previous=fields.querySelector("#inlineSourceBody");
    const body=previous.cloneNode(false);
    previous.replaceWith(body);
    fields.onreturnvoucherrevalidate=null;
    fields.onreceiptvoucherrevalidate=null;
    fields.onpaymentvoucherrevalidate=null;
    fields.oncreditrevalidate=null;
    state.returnInvoiceId=null;state.collectRaId=null;state.paymentInvoiceId=null;state.creditRaId=null;
    document.getElementById("recordFormError").textContent="";
    submit.disabled=true;formDirty=false;
    return body;
  }
  function renderOptions() {
    const options=new Map(rows);
    if(selectedRow)options.set(selectedRow.id,selectedRow);
    select.innerHTML='<option value="">Select '+(receipt||credit?"bill":"invoice")+'</option>'+
      [...options.values()].map(row=>'<option value="'+row.id+'">'+e(row.number+" · "+
        (receipt?money.format(row.balance)+" due":credit?row.customer+" · "+money.format(row.balance)+" due":row.supplier+(payment?" · "+money.format(row.balance)+" due":"")))+'</option>').join("");
    select.value=selectedRow?String(selectedRow.id):"";
    select.disabled=false;
    fields.onreturnvoucherrevalidate?.();
    fields.onreceiptvoucherrevalidate?.();
    fields.onpaymentvoucherrevalidate?.();
    fields.oncreditrevalidate?.();
  }
  async function load(append=false) {
    if(!current()||(receipt&&!customer.value))return;
    const request=++version;
    moreButton.hidden=true;select.disabled=true;submit.disabled=true;
    notice.textContent="Searching posted documents…";
    try{
      const next=append?loadedPage+1:1;
      const result=await api.list(receipt?"salesHistory":credit?"sales":"purchase",{
        page:next,pageSize:100,search:search.value.trim(),
        ...(receipt?{customerId:Number(customer.value)}:credit?{status:"Issued"}:{status:"Received",...(!payment&&state.project?{projectId:Number(state.project)}:{})})
      });
      if(!current()||request!==version)return;
      if(!append)rows.clear();
      loadedPage=next;
      for(const row of contract.mapList(receipt||credit?"sales":"purchase",result).items)
        if(receipt?row.customerId===Number(customer.value)&&row.status==="Issued"&&row.balance>0:
          credit?row.status==="Issued"&&row.balance>0:
          row.status==="Received"&&(payment?row.balance>0:row.lines.some(line=>(line.returnableQuantity??line.quantity)>0)))
          rows.set(row.id,row);
      renderOptions();
      moreButton.hidden=loadedPage*100>=result.total;
      notice.textContent=rows.size?"":moreButton.hidden?"No eligible documents found.":"No eligible documents on this page. Load more.";
    }catch(error){
      if(!current()||request!==version)return;
      renderOptions();notice.textContent=error.message;
    }
  }
  search.addEventListener("input",()=>{
    clearTimeout(debounce);version++;select.disabled=true;moreButton.hidden=true;submit.disabled=true;
    notice.textContent="Searching posted documents…";
    debounce=setTimeout(()=>load(),300);
  });
  moreButton.addEventListener("click",()=>load(true));
  select.addEventListener("change",()=>{
    const row=rows.get(Number(select.value))||(selectedRow?.id===Number(select.value)?selectedRow:null);
    if(row===selectedRow)return;
    if(formDirty&&!window.confirm("Discard unsaved changes?")){
      select.value=selectedRow?String(selectedRow.id):"";return;
    }
    selectedRow=row||null;
    const body=replaceBody();
    if(row){
      if(receipt)showCustomerReceiptForm(row,body);
      else if(payment)showPurchasePaymentForm(row,body);
      else if(credit)showSalesCreditForm(row,body);
      else showPurchaseReturnForm(row,body);
    }
  });
  if(receipt){
    search.disabled=true;
    customer.addEventListener("change",()=>{
      if(formDirty&&!window.confirm("Discard unsaved changes?")){
        customer.value=selectedCustomer;return;
      }
      selectedCustomer=customer.value;selectedRow=null;
      clearTimeout(debounce);version++;rows.clear();loadedPage=0;
      replaceBody();search.value="";search.disabled=!customer.value;
      select.innerHTML='<option value="">Select bill</option>';select.disabled=true;moreButton.hidden=true;
      notice.textContent="";
      if(customer.value)load();
    });
    try{
      // Inactive customers may still have outstanding issued bills.
      const customers=await loadActiveOptions("customers",{},true);
      if(!current())return;
      customer.innerHTML='<option value="">Select customer</option>'+
        customers.map(x=>'<option value="'+e(x.id)+'">'+e(x.code+" · "+x.name)+'</option>').join("");
      customer.disabled=false;
    }catch(error){if(current())notice.textContent=error.message;}
  }else await load();
}

function showSalesCreditForm(bill,inlineBody=null) {
  if(!["sales","salesReturns"].includes(state.page) || state.user?.role!=="Admin" ||
     bill.status!=="Issued" || !(bill.balance>0))return;
  state.creditRaId=bill.id;
  state.issueRaId=null;
  state.editId=null;
  setSaveLabel("Post credit note");
  document.getElementById("recordDrawerGroup").textContent="Sales Credit";
  document.getElementById("recordDrawerTitle").textContent="Post credit note";
  document.querySelector(".form-preview-message").textContent=
    "This reduces the bill amount due. No money is refunded and no stock is returned.";
  const root=document.getElementById("recordFormFields"),fields=inlineBody||root;
  fields.innerHTML=`<div class="col-12"><p class="fw-semibold mb-1">${e(bill.number)} · ${e(bill.customer)}</p><p class="small text-secondary">Amount still due: ${money.format(bill.balance)}</p><input type="hidden" name="raBillId" value="${bill.id}"></div><div class="col-sm-6"><label class="form-label" for="creditNumber">Credit reference</label><input class="form-control" id="creditNumber" name="creditNumber" maxlength="50" required></div><div class="col-sm-6"><label class="form-label" for="creditDate">Credit date</label><input class="form-control" id="creditDate" name="creditDate" type="date" min="${e(bill.date)}" required></div><div class="col-sm-6"><label class="form-label" for="creditAmount">Amount</label><input class="form-control" id="creditAmount" name="amount" type="number" min="0.01" max="${bill.balance}" step="0.01" required></div><div class="col-12"><label class="form-label" for="creditReason">Reason</label><textarea class="form-control" id="creditReason" name="reason" maxlength="200" rows="2" required></textarea></div><p class="col-12 fw-semibold small mb-0" id="creditImpact" role="status" aria-live="polite">Enter credit amount to preview the balance after adjustment.</p>`;
  const form=document.getElementById("recordForm");
  if(!inlineBody)form.reset();
  const today=new Date();
  form.elements.namedItem("creditDate").value=
    [today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
      String(today.getDate()).padStart(2,"0")].join("-");
  const amount=form.elements.namedItem("amount");
  const date=form.elements.namedItem("creditDate"),reference=form.elements.namedItem("creditNumber"),reason=form.elements.namedItem("reason");
  const preview=fields.querySelector("#creditImpact"),submit=form.querySelector('[type="submit"]');
  if(!inlineBody)drawer.show();
  const page=state.page,user=state.user,version=formRequestVersion;
  const current=()=>state.user===user&&state.page===page&&state.creditRaId===bill.id&&formRequestVersion===version&&fields.isConnected;
  function validate(){
    if(!current()||formSaving)return;
    const validAmount=amount.value&&amount.checkValidity()&&Number.isFinite(Number(amount.value))&&Number(amount.value)>0;
    submit.disabled=!validAmount||!date.value||!date.checkValidity()||!reference.value.trim()||!reason.value.trim()||!reference.checkValidity()||!reason.checkValidity()||
      Boolean(inlineBody&&root.querySelector("#returnSourceInvoice").disabled);
    const value=Number(amount.value);
    preview.textContent=validAmount
      ? "Credit: "+money.format(value)+" · Outstanding after: "+
        money.format(Math.max(0,Math.round((bill.balance-value)*100)/100))
      : "Enter a valid credit amount to preview the balance after adjustment.";
  }
  for(const field of [amount,date,reference,reason])field.addEventListener("input",validate);
  root.oncreditrevalidate=validate;validate();
}

// Shared allocation editor: both receipt and payment choose documents by numeric party ID.
function wireFinancialAllocations({fields,primary,partyId,partyKey,source,screen,filters,eligible,kind,documentName,addId,amountField,current,onPreview}){
  const extra=fields.querySelector("#"+kind+"ExtraLines"),add=fields.querySelector("#"+addId),notice=fields.querySelector("#"+kind+"ExtraStatus");
  const allRows=()=>[...extra.querySelectorAll("."+kind+"-allocation")];
  const candidates=new Map();
  let loadedPage=0,more=true,loading=false;
  const moreButton=document.createElement("button");moreButton.type="button";moreButton.className="btn btn-link btn-sm";
  moreButton.textContent="Load more "+documentName.toLowerCase()+"s";moreButton.addEventListener("click",loadDocuments);add.after(moreButton);
  function update(){
    if(!current()||formSaving)return;
    const amount=Number(amountField.value);
    let valid=Boolean(amountField.value&&amountField.checkValidity()&&Number.isFinite(amount)&&amount>0);
    let cents=Math.round(amount*100),due=Math.max(0,Math.round(Number(primary.balance)*100)-cents);
    const ids=new Set([primary.id]);
    for(const row of allRows()){
      const id=Number(row.querySelector("select").value),input=row.querySelector("input"),other=candidates.get(id);
      if(!other||ids.has(id)||!input.value||!input.checkValidity()||Number(input.value)<=0)valid=false;
      ids.add(id);
      if(other){const value=Math.round(Number(input.value)*100);cents+=value;due+=Math.round(Number(other.balance)*100)-value;}
    }
    add.disabled=loading||!partyId||allRows().length>=49;
    moreButton.disabled=loading||!partyId||!more;
    onPreview({valid,cents,due});
  }
  function updateOptions(){
    for(const row of allRows()){
      const select=row.querySelector("select"),value=select.value;
      select.innerHTML='<option value="">Select '+e(documentName)+'</option>'+[...candidates.values()].map(x=>'<option value="'+e(x.id)+'">'+e(x.number+" · Due "+money.format(x.balance))+'</option>').join("");
      select.value=value;
    }
  }
  async function loadDocuments(){
    if(loading||!more||!partyId)return;
    loading=true;update();notice.textContent="Loading outstanding documents…";
    try{
      const result=await api.list(source,{...filters,[partyKey]:partyId,page:loadedPage+1,pageSize:100});
      if(!current())return;
      loadedPage++;more=loadedPage*100<result.total;
      for(const x of contract.mapList(screen,result).items)
        if(x.id!==primary.id&&x[partyKey]===partyId&&x.status===eligible&&x.balance>0)candidates.set(x.id,x);
      updateOptions();
      notice.textContent=more?"More documents can be loaded.":"";
    }catch(error){if(current())notice.textContent=error.message;}
    finally{loading=false;if(current())update();}
  }
  add.addEventListener("click",async()=>{
    if(!partyId||allRows().length>=49)return;
    if(!loadedPage)await loadDocuments();
    if(!current())return;
    if(!candidates.size){notice.textContent=more?"No eligible document on this page. Load more.":"No other outstanding documents for this party.";return;}
    const row=document.createElement("div");row.className=kind+"-allocation row g-2 mb-2 align-items-end";
    row.innerHTML='<label class="col-7"><span class="form-label">'+e(documentName)+'</span><select class="form-select" required></select></label><label class="col-4"><span class="form-label">Amount</span><input class="form-control" type="number" min="0.01" max="0" step="0.01" required></label><div class="col-1"><button type="button" class="btn btn-outline-danger btn-sm" aria-label="Remove allocation">×</button></div>';
    extra.appendChild(row);updateOptions();
    const select=row.querySelector("select"),input=row.querySelector("input");
    select.addEventListener("change",()=>{input.value="";input.max=String(candidates.get(Number(select.value))?.balance??0);update();});
    input.addEventListener("input",update);
    row.querySelector("button").addEventListener("click",()=>{row.remove();update();});
    select.focus();update();
  });
  amountField.addEventListener("input",update);update();
  return update;
}

async function showCustomerReceiptForm(bill,inlineBody=null) {
  const page=state.page;
  if(!["sales","customerReceipts"].includes(page) ||
     !["Admin","Accountant"].includes(state.user?.role) ||
     bill.status!=="Issued" || !(bill.balance>0))return;
  state.collectRaId=bill.id;state.issueRaId=null;state.creditRaId=null;
  setSaveLabel("Save receipt");
  document.getElementById("recordDrawerGroup").textContent="Customer Receipt";
  document.getElementById("recordDrawerTitle").textContent="Record customer payment";
  document.querySelector(".form-preview-message").textContent=
    "Updates customer dues and the receiving account together.";
  const root=document.getElementById("recordFormFields"),fields=inlineBody||root;
  const form=document.getElementById("recordForm");
  const submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading active accounts…</p>';
  submit.disabled=true;if(!inlineBody)drawer.show();
  const formVersion=formRequestVersion,user=state.user;
  const current=()=>state.user===user&&state.page===page&&state.collectRaId===bill.id&&formRequestVersion===formVersion&&fields.isConnected;
  try{
    const [cash,bank]=await Promise.all([
      loadActiveOptions("cash",{type:"Cash"}),
      loadActiveOptions("bank",{type:"Bank"})
    ]);
    if(!current())return;
    const accounts=[...cash,...bank];
    fields.innerHTML=`<div class="col-12"><p class="fw-semibold mb-1">${e(bill.number)} · ${e(bill.customer)}</p><p class="small text-secondary">Amount still due: ${money.format(bill.balance)}</p><input name="raBillId" type="hidden" value="${bill.id}"></div><div class="col-12"><label class="form-label">Received into</label><select class="form-select" name="moneyAccountId" required><option value="">Select Cash/Bank</option>${accounts.map(a=>`<option value="${a.id}">${e(a.code)} · ${e(a.name)} (${e(a.type)})</option>`).join("")}</select></div><div class="col-sm-6"><label class="form-label">Receipt reference</label><input class="form-control" name="reference" maxlength="100" required></div><div class="col-sm-6"><label class="form-label">Receipt date</label><input class="form-control" name="receiptDate" type="date" min="${e(bill.date)}" required></div><div class="col-sm-6"><label class="form-label">Received amount</label><input class="form-control" name="amount" type="number" min="0.01" max="${bill.balance}" step="0.01" required></div><div class="col-12"><label class="form-label" for="receiptNotes">Notes (optional)</label><textarea class="form-control" id="receiptNotes" name="notes" rows="2" maxlength="300"></textarea></div><div class="col-12" id="receiptExtraBills"><button type="button" class="btn btn-outline-primary btn-sm" id="addReceiptBill">Add another RA bill</button><div id="receiptExtraLines" class="mt-2"></div><p class="small text-secondary mb-0" id="receiptExtraStatus"></p></div><p class="col-12 small fw-semibold mb-0" id="receiptImpact" role="status" aria-live="polite">Select the receiving account and amount to preview balances.</p>`;
    if(!inlineBody)form.reset();
    foldOptionalFields(form,["notes"],"Notes (optional)",fields);
    const today=new Date();
    form.elements.namedItem("receiptDate").value=
      [today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
        String(today.getDate()).padStart(2,"0")].join("-");
    const targetAccount=form.elements.namedItem("moneyAccountId");
    const amountField=form.elements.namedItem("amount");
    const impact=fields.querySelector("#receiptImpact");
    const updateImpact=wireFinancialAllocations({fields,primary:bill,partyId:bill.customerId,partyKey:"customerId",
      source:"salesHistory",screen:"sales",filters:{},eligible:"Issued",kind:"receipt",documentName:"RA bill",addId:"addReceiptBill",
      amountField,current,onPreview:({valid,cents,due})=>{
        const selected=accounts.find(x=>x.id===Number(targetAccount.value));
        submit.disabled=!valid||!selected||Boolean(inlineBody&&root.querySelector("#returnSourceInvoice").disabled);
        if(!valid||!selected){impact.textContent="Select a receiving account, distinct bills and valid amounts.";return;}
        const after=Math.round(Number(selected.balance)*100)+cents;
        impact.textContent="Cash/Bank before: "+money.format(selected.balance)+" → after: "+money.format(after/100)+
          " · Total received: "+money.format(cents/100)+" · Selected bills due after receipt: "+money.format(due/100)+
          " · Server validates current balances before posting.";
      }});
    targetAccount.addEventListener("change",updateImpact);
    root.onreceiptvoucherrevalidate=updateImpact;
    if(!accounts.length)fields.insertAdjacentHTML("beforeend",
      '<p class="small text-danger">Create an active Cash/Bank account first.</p>');
  }catch(error){
    if(!current())return;
    fields.textContent=error.message;submit.disabled=true;
  }
}

function showCustomerCashForm(direction){return showPartyCashForm(direction,false);}
async function showPartyCashForm(direction,supplier) {
  const page=supplier?"supplierLedger":"customerLedger",partyKey=supplier?"ledgerSupplierId":"ledgerCustomerId";
  const partyField=supplier?"supplierId":"customerId",prefix=supplier?"supplierCash":"customerCash";
  if(state.page!==page||!state[partyKey]||
    !["Admin","Accountant"].includes(state.user?.role)||!["In","Out"].includes(direction))return;
  const partyId=state[partyKey],user=state.user;
  resetFormContext();
  setSaveLabel("Save Cash "+direction);
  document.getElementById("recordDrawerGroup").textContent=supplier?"Supplier Ledger":"Customer Ledger";
  document.getElementById("recordDrawerTitle").textContent="Cash "+direction;
  document.querySelector(".form-preview-message").textContent=supplier?"Direct supplier money movement. Invoice allocation is unchanged.":"Updates customer, project (when selected) and Cash/Bank balances.";
  const form=document.getElementById("recordForm"),fields=document.getElementById("recordFormFields");
  const submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading accounts…</p>';
  submit.disabled=true;drawer.show();
  const version=formRequestVersion;
  const current=()=>state.page===page&&state.user===user&&state[partyKey]===partyId&&formRequestVersion===version;
  try{
    const [cash,bank]=await Promise.all([loadActiveOptions("cash",{type:"Cash"}),loadActiveOptions("bank",{type:"Bank"})]);
    if(!current())return;
    const accounts=[...cash,...bank];
    const projects=supplier?[]:state.projects.filter(p=>p.customerId===partyId&&!p.financiallyClosedUtc);
    fields.innerHTML='<input type="hidden" name="requestId" value="'+e(newTransferRequestId())+'"><input type="hidden" name="'+partyField+'" value="'+partyId+'"><input type="hidden" name="direction" value="'+direction+'">'+
      '<div class="col-12"><strong>'+e(supplier?state.ledgerSupplierName:state.ledgerCustomerName)+'</strong></div>'+
      (supplier?"":'<div class="col-12"><label class="form-label" for="customerCashProject">Project (optional)</label><select class="form-select" name="projectId" id="customerCashProject"><option value="">No project</option>'+projects.map(project=>'<option value="'+project.id+'">'+e(project.name)+'</option>').join("")+'</select></div>')+
      '<div class="col-12"><label class="form-label" for="'+prefix+'Account">'+(direction==="In"?"Received into":"Paid from")+'</label><select class="form-select" id="'+prefix+'Account" name="moneyAccountId" required><option value="">Select Cash/Bank</option>'+accounts.map(account=>'<option value="'+account.id+'">'+e(account.code+" · "+account.name+" ("+account.type+")")+'</option>').join("")+'</select></div>'+
      '<div class="col-sm-6"><label class="form-label" for="'+prefix+'Date">Date</label><input id="'+prefix+'Date" class="form-control" type="date" name="entryDate" required></div>'+
      '<div class="col-sm-6"><label class="form-label" for="'+prefix+'Amount">Amount (₹)</label><input id="'+prefix+'Amount" class="form-control" type="number" name="amount" min="0.01" max="1000000000000" step="0.01" required></div>'+
      '<p class="col-12 small mb-0" id="'+prefix+'Preview" role="status"></p>'+
      '<div class="col-12"><label class="form-label" for="'+prefix+'Reference">Reference (optional)</label><input id="'+prefix+'Reference" class="form-control" name="reference" maxlength="100"></div>'+
      '<div class="col-12"><label class="form-label" for="'+prefix+'Notes">Notes (optional)</label><textarea id="'+prefix+'Notes" class="form-control" name="notes" maxlength="300" rows="2"></textarea></div>';
    form.reset();foldOptionalFields(form,["reference","notes"],"Additional details (optional)");
    if(projects.length===1)form.elements.namedItem("projectId").value=String(projects[0].id);
    const today=new Date();
    const dateField=form.elements.namedItem("entryDate"),amountField=form.elements.namedItem("amount"),accountField=form.elements.namedItem("moneyAccountId");
    dateField.value=[today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),String(today.getDate()).padStart(2,"0")].join("-");
    const preview=fields.querySelector("#"+prefix+"Preview");
    const validate=()=>{
      if(!current()||formSaving)return;
      const account=accounts.find(x=>x.id===Number(accountField.value));
      const amount=Number(amountField.value),available=account?Number(account.balance):0;
      const valid=Boolean(account&&dateField.value>=account.openingDate&&amountField.checkValidity()&&amount>0&&(direction==="In"||amount<=available));
      submit.disabled=!valid;
      preview.textContent=!account?"Select Cash/Bank.":dateField.value<account.openingDate?"Date precedes account opening.":
        direction==="Out"&&amount>available?"Insufficient available cash/bank balance.":
        valid?"Account after: "+money.format((Math.round(available*100)+(direction==="In"?1:-1)*Math.round(amount*100))/100):"Enter amount.";
    };
    for(const field of [accountField,dateField,amountField])field.addEventListener("input",validate);
    fields.oncustomercashrevalidate=validate;validate();
    if(!accounts.length)preview.textContent="Create an active Cash/Bank account first.";
  }catch(error){if(current()){fields.textContent=error.message;submit.disabled=true;}}
}

async function showSupplierAllocationForm(payment) {
  if(state.page!=="purchasePayments" ||
     !["Admin","Accountant"].includes(state.user?.role) ||
     payment.status!=="Unallocated")return;
  state.allocatePaymentId=payment.id;
  setSaveLabel("Update paying account");
  document.getElementById("recordDrawerGroup").textContent="Supplier Payment";
  document.getElementById("recordDrawerTitle").textContent="Select paying account";
  document.querySelector(".form-preview-message").textContent=
    "Confirm the existing payment was funded from this account. Its recorded supplier payable is not deducted twice.";
  const fields=document.getElementById("recordFormFields");
  const form=document.getElementById("recordForm");
  const submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<p class="small text-secondary">Loading eligible accounts…</p>';
  submit.disabled=true;drawer.show();
  const formVersion=formRequestVersion;
  try {
    const type=payment.mode==="Cash"?"Cash":"Bank";
    const options=await loadActiveOptions(type==="Cash"?"cash":"bank",{type});
    if(state.page!=="purchasePayments"||state.allocatePaymentId!==payment.id||formRequestVersion!==formVersion)return;
    const accounts=options.filter(a=>a.balance>=payment.amount);
    fields.innerHTML=`<div class="col-12"><p class="fw-semibold mb-1">${e(payment.number)} · ${e(payment.supplier)}</p><p class="small text-secondary">Recorded ${money.format(payment.amount)} by ${e(payment.mode)}. Account balance not yet updated.</p><input type="hidden" name="purchasePaymentId" value="${payment.id}"></div><div class="col-12"><label class="form-label">Source account (sufficient balance)</label><select class="form-select" name="moneyAccountId" required><option value="">Select account</option>${accounts.map(a=>`<option value="${a.id}">${e(a.code)} · ${e(a.name)} · ${money.format(a.balance)}</option>`).join("")}</select></div>`;
    submit.disabled=!accounts.length;
    if(!accounts.length)fields.insertAdjacentHTML("beforeend",
      '<p class="text-danger small">No active matching account with enough balance.</p>');
  }catch(error){
    if(formRequestVersion!==formVersion)return;
    fields.textContent=error.message;submit.disabled=true;
  }
}

function showRaDraftForm() {
  if(!data.billingEnabled)return;
  if(state.page!=="sales"||!canEdit("sales"))return;
  state.editId=null;
  state.issueRaId=null;
  state.creditRaId=null;
  state.collectRaId=null;
  const projects=state.projects.filter(p=>!p.financiallyClosedUtc && (!state.project || p.id===Number(state.project)));
  setSaveLabel("Save RA draft");
  document.getElementById("recordDrawerGroup").textContent="RA Billing";
  document.getElementById("recordDrawerTitle").textContent="New RA invoice";
  document.querySelector(".form-preview-message").textContent=
    "Draft only — receivable updates when issued.";
  const fields=document.getElementById("recordFormFields");
  fields.innerHTML=`<div class="col-12 col-md-6"><label class="form-label" for="raProject">Project</label><select class="form-select" name="projectId" id="raProject" required><option value="">Select project</option>${projects.map(p=>`<option value="${p.id}">${e(p.name)}</option>`).join("")}</select></div><div class="col-12 col-md-6"><label class="form-label" for="raBillNo">RA bill reference</label><input class="form-control" id="raBillNo" name="billNumber" maxlength="50" required></div><div class="col-sm-6 col-md-4"><label class="form-label" for="raBillDate">Bill date</label><input class="form-control" id="raBillDate" name="billDate" type="date" required></div><details class="col-12 optional-fields" id="raPeriodDetails"><summary>Billing period (optional)</summary><div class="row g-2 optional-field-grid"><p class="col-12 form-text mb-0">Defaults to bill date. Change only if needed.</p><div class="col-sm-6"><label class="form-label" for="raPeriodStart">Period start</label><input class="form-control" id="raPeriodStart" name="periodStart" type="date" required></div><div class="col-sm-6"><label class="form-label" for="raPeriodEnd">Period end</label><input class="form-control" id="raPeriodEnd" name="periodEnd" type="date" required></div></div></details><div class="col-12"><label class="form-label" for="raNotes">Measurement notes (optional)</label><textarea class="form-control" id="raNotes" name="notes" maxlength="500" rows="2"></textarea></div><div class="col-12"><div class="d-flex justify-content-between align-items-center mb-2"><strong>Work measurements</strong></div><div id="raLines"></div><button type="button" class="btn btn-sm btn-outline-primary" id="addRaLine" data-add-row>Add work line</button><div id="raDraftTotals" class="text-end fw-semibold mt-2" role="status" aria-live="polite">Invoice total: ₹0.00</div></div>`;
  if(state.user?.role==="Admin")fields.insertAdjacentHTML("beforeend",
    '<div class="col-12"><label class="form-check"><input type="checkbox" class="form-check-input" name="issueNow" id="raIssueNow"><span class="form-check-label">Issue invoice now — I verify the measured work and the project client.</span></label><input type="hidden" name="expectedCustomerId" id="raExpectedCustomer"></div>');
  const form=document.getElementById("recordForm");
  form.reset();
  fields.append(fields.querySelector("#raPeriodDetails"));
  foldOptionalFields(form,["notes"],"Notes (optional)");
  const today=new Date();
  const date=[today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
    String(today.getDate()).padStart(2,"0")].join("-");
  for(const key of ["billDate","periodStart","periodEnd"])
    form.elements.namedItem(key).value=date;
  const billDate=form.elements.namedItem("billDate"),periodStart=form.elements.namedItem("periodStart"),periodEnd=form.elements.namedItem("periodEnd");
  let customPeriod=false;
  for(const field of [periodStart,periodEnd])field.addEventListener("input",()=>{customPeriod=true;});
  billDate.addEventListener("input",()=>{if(!customPeriod)periodStart.value=periodEnd.value=billDate.value;});
  if(state.project)form.elements.namedItem("projectId").value=state.project;
  const clientInfo=document.createElement("p");clientInfo.className="col-12 form-text mb-1";clientInfo.setAttribute("role","status");
  const projectSelect=form.elements.namedItem("projectId");
  const issueNow=fields.querySelector("#raIssueNow"),expectedCustomer=fields.querySelector("#raExpectedCustomer");
  const updateIssueMode=()=>{
    setSaveLabel(issueNow?.checked?"Issue invoice":"Save RA draft");
    document.querySelector(".form-preview-message").textContent=issueNow?.checked?
      "Issuing creates the customer receivable immediately.":"Draft only — receivable updates when issued.";
  };
  const clearIssueConfirmation=()=>{
    if(issueNow?.checked){issueNow.checked=false;updateIssueMode();}
  };
  // Changes after verification require a new explicit confirmation.
  fields.querySelectorAll("input:not([type=hidden]),select,textarea").forEach(field=>{
    if(field===issueNow)return;
    field.addEventListener("input",clearIssueConfirmation);
    field.addEventListener("change",clearIssueConfirmation);
  });
  issueNow?.addEventListener("change",updateIssueMode);
  const updateClient=()=>{
    const project=projects.find(x=>x.id===Number(projectSelect.value));
    clientInfo.textContent=project?`Client: ${project.clientName}`:"Select a project to view its client.";
    if(expectedCustomer)expectedCustomer.value=project?.customerId||"";
  };
  projectSelect.closest("div").insertAdjacentElement("afterend",clientInfo);projectSelect.addEventListener("change",updateClient);updateClient();
  const lines=fields.querySelector("#raLines");
  function updateDraftTotal(){
    const amount=[...lines.querySelectorAll(".ra-line")].reduce((sum,row)=>{
      const qty=Number(row.querySelector('[name="workQuantity"]').value)||0;
      const rate=Number(row.querySelector('[name="workRate"]').value)||0;
      const lineTotal=contract.lineAmount(qty,rate);
      row.querySelector(".ra-line-total").textContent=money.format(lineTotal);
      return sum+lineTotal;
    },0);
    fields.querySelector("#raDraftTotals").textContent=
      "Invoice total: "+money.format(amount);
  }
  lines.addEventListener("input",()=>{clearIssueConfirmation();updateDraftTotal();});
  function addLine(){
    clearIssueConfirmation();
    if(lines.children.length>=50)return;
    const row=document.createElement("div");
    row.className="ra-line border rounded p-2 mb-2";
    row.innerHTML='<div class="invoice-line-grid ra-grid"><label class="invoice-line-material"><span class="form-label">Work description (optional)</span><input class="form-control" name="workDescription" maxlength="200"></label><label><span class="form-label">Unit</span><input class="form-control" name="workUnit" maxlength="30" required></label><label><span class="form-label">Qty</span><input class="form-control" name="workQuantity" type="number" min="0.001" max="1000000" step="0.001" required></label><label><span class="form-label">Rate (₹)</span><input class="form-control" name="workRate" type="number" min="0" max="1000000" step="0.01" required></label><div class="invoice-line-amount"><span class="form-label">Amount</span><output class="ra-line-total" aria-live="polite">₹0.00</output></div><button type="button" class="btn btn-sm btn-outline-secondary remove-ra-line invoice-line-remove" aria-label="Remove work line">×</button></div>';
    lines.appendChild(row);
    fields.querySelector("#addRaLine").disabled=lines.children.length>=50;
    updateDraftTotal();
    lines.querySelectorAll(".remove-ra-line").forEach(button=>{button.disabled=lines.children.length===1;});
  }
  fields.querySelector("#addRaLine").addEventListener("click",()=>{addLine();formDirty=true;lines.lastElementChild?.querySelector("input")?.focus();});
  lines.addEventListener("click",event=>{
    if(!event.target.closest(".remove-ra-line")||lines.children.length<=1)return;
    event.target.closest(".ra-line").remove();
    clearIssueConfirmation();
    fields.querySelector("#addRaLine").disabled=false;
    updateDraftTotal();
    lines.querySelectorAll(".remove-ra-line").forEach(button=>{button.disabled=lines.children.length===1;});
  });
  addLine();
  form.querySelector('[type="submit"]').disabled=!projects.length;
  if(!projects.length)
    fields.insertAdjacentHTML("beforeend",
      '<p class="small text-danger">Create an active project first.</p>');
  drawer.show();
}

function showPurchaseReturnForm(invoice,inlineBody=null) {
  if(!["purchase","purchaseReturns"].includes(state.page)||state.user?.role!=="Admin"||invoice.status!=="Received")return;
  const lines=invoice.lines.filter(line=>(line.returnableQuantity??line.quantity)>0);
  if(!lines.length)return;
  state.editId=null;state.paymentInvoiceId=null;state.returnInvoiceId=invoice.id;
  setSaveLabel("Save return");
  document.getElementById("recordDrawerGroup").textContent="Purchase Return";
  document.getElementById("recordDrawerTitle").textContent="New purchase return voucher";
  document.querySelector(".form-preview-message").textContent="Updates stock and supplier credit together.";
  const form=document.getElementById("recordForm"),root=document.getElementById("recordFormFields"),fields=inlineBody||root,submit=form.querySelector('[type="submit"]');
  fields.innerHTML='<input type="hidden" name="requestId" value="'+e(newTransferRequestId())+'"><input type="hidden" name="purchaseInvoiceId" value="'+e(invoice.id)+'">'+
    '<div class="col-12"><p class="small text-secondary mb-1">'+e(invoice.number)+" — "+e(invoice.supplier)+'</p><p class="small mb-1">Return from: '+e(invoice.project)+'</p><p class="fw-semibold">Outstanding: '+money.format(invoice.balance)+'</p></div>'+
    '<div class="col-12"><div class="table-responsive" id="returnVoucherLines"><table class="table table-sm align-middle"><thead><tr><th>Material</th><th>Invoice returnable</th><th>Location stock</th><th>Return now</th><th>Estimated credit</th></tr></thead><tbody>'+
    lines.map(x=>'<tr data-return-line="'+e(x.id)+'"><td>'+e(x.materialName+" ("+x.unit+")")+'</td><td>'+number.format(x.returnableQuantity??x.quantity)+'</td><td class="return-stock">Checking…</td><td><input class="form-control return-voucher-qty" type="number" name="returnQty" min="0" max="0" step="0.001" value="0" disabled aria-label="Return '+e(x.materialName)+'"></td><td class="return-credit">—</td></tr>').join("")+
    '</tbody></table></div></div><div class="col-12"><label class="form-label" for="returnReason">Return reason</label><input class="form-control" id="returnReason" name="reason" maxlength="200" required></div><p class="col-12 fw-semibold small mb-0" id="returnImpact" role="status" aria-live="polite">Checking stock…</p>';
  if(!inlineBody)form.reset();submit.disabled=true;if(!inlineBody)drawer.show();
  const version=formRequestVersion,user=state.user;
  const current=()=>state.user===user&&formRequestVersion===version&&state.returnInvoiceId===invoice.id&&fields.isConnected;
  const rows=[...fields.querySelectorAll("[data-return-line]")],preview=fields.querySelector("#returnImpact"),positions=new Map(),failed=new Set();
  function previewReturn(){
    if(!current()||formSaving)return;
    if(positions.size!==rows.length){
      submit.disabled=true;
      preview.textContent=failed.size?"Stock check failed. Reopen the return to retry.":"Checking stock for all materials…";
      return;
    }
    let cents=0,positive=0,valid=true;
    const totals=new Map();
    for(const row of rows){
      const line=lines.find(x=>x.id===Number(row.dataset.returnLine)),input=row.querySelector(".return-voucher-qty");
      const qty=Number(input.value),stock=positions.get(row);
      if(input.disabled){row.querySelector(".return-credit").textContent="—";continue;}
      if(!input.checkValidity()||!Number.isFinite(qty)){valid=false;continue;}
      if(qty>0)positive++;
      totals.set(line.materialId,(totals.get(line.materialId)||0)+qty);
      if(totals.get(line.materialId)>stock)valid=false;
      const amount=Math.round(qty*Number(line.unitPrice)*100);
      cents+=amount;row.querySelector(".return-credit").textContent=money.format(amount/100);
    }
    // Final return rounding, stock and payable are authoritatively checked on the server.
    submit.disabled=!valid||positive===0||Boolean(inlineBody&&root.querySelector("#returnSourceInvoice").disabled);
    preview.textContent=(valid?"":"Check available quantities. ")+positive+" material line(s) · Estimated supplier credit: "+money.format(cents/100)+
      " · Server verifies outstanding and final rounding.";
  }
  rows.forEach(async row=>{
    const line=lines.find(x=>x.id===Number(row.dataset.returnLine)),input=row.querySelector(".return-voucher-qty"),label=row.querySelector(".return-stock");
    input.addEventListener("input",previewReturn);
    try{
      const response=await api.list("valuation",{...(invoice.warehouseId?{warehouseId:invoice.warehouseId}:{siteId:invoice.siteId}),materialId:line.materialId,page:1,pageSize:1});
      if(!current()||!row.isConnected)return;
      const stockQty=Math.max(0,Number(response.items?.[0]?.quantity??0));
      positions.set(row,stockQty);
      const max=Math.min(Number(line.returnableQuantity??line.quantity),stockQty);
      label.textContent=number.format(stockQty)+" "+line.unit+" · Maximum return now: "+number.format(max);
      input.max=String(max);input.disabled=max<=0;
      previewReturn();
    }catch(error){if(current()&&row.isConnected){label.textContent="Unavailable: "+error.message;input.disabled=true;failed.add(row);previewReturn();}}
  });
  root.onreturnvoucherrevalidate=previewReturn;
}

async function showPurchasePaymentForm(invoice,inlineBody=null) {
  if(!["purchase","purchasePayments"].includes(state.page) || !["Admin","Accountant"].includes(state.user?.role) ||
     invoice.status!=="Received" || !(invoice.balance>0))return;
  state.editId=null;
  state.returnInvoiceId=null;
  state.paymentInvoiceId=invoice.id;
  setSaveLabel("Save payment");
  document.getElementById("recordDrawerGroup").textContent="Supplier Payment";
  document.getElementById("recordDrawerTitle").textContent="Record supplier payment";
  document.querySelector(".form-preview-message").textContent=
    "Updates supplier dues and the selected Cash/Bank account together.";
  const root=document.getElementById("recordFormFields"),fields=inlineBody||root;
  fields.innerHTML=`<div class="col-12"><p class="small text-secondary mb-1">${e(invoice.number)} — ${e(invoice.supplier)}</p><p class="fw-semibold">Outstanding: ${money.format(invoice.balance)}</p><input type="hidden" name="purchaseInvoiceId" value="${invoice.id}"></div><div class="col-sm-6"><label class="form-label" for="paymentAmount">Amount (₹) *</label><input class="form-control" name="amount" id="paymentAmount" type="number" min="0.01" max="${invoice.balance}" step="0.01" required></div><div class="col-sm-6"><label class="form-label" for="paymentDate">Payment date *</label><input class="form-control" name="paymentDate" id="paymentDate" type="date" required></div><div class="col-12"><label class="form-label" for="paymentAccount">Paying account *</label><select class="form-select" name="moneyAccountId" id="paymentAccount" required disabled><option value="">Loading Cash/Bank…</option></select><input type="hidden" name="method"></div><div class="col-12"><label class="form-label" for="paymentReference">Payment / voucher reference *</label><input class="form-control" name="reference" id="paymentReference" maxlength="100" required></div><div class="col-12"><label class="form-label" for="paymentNotes">Notes (optional)</label><textarea class="form-control" name="notes" id="paymentNotes" maxlength="300" rows="2"></textarea></div><div class="col-12" id="paymentExtraBills"><button type="button" class="btn btn-outline-primary btn-sm" id="addPaymentInvoice">Add another invoice</button><div id="paymentExtraLines" class="mt-2"></div><p id="paymentExtraStatus" class="small text-secondary mb-0"></p></div><p class="col-12 small fw-semibold mb-0" id="paymentVoucherImpact" role="status" aria-live="polite"></p>`;
  const form=document.getElementById("recordForm");
  if(!inlineBody)form.reset();
  foldOptionalFields(form,["notes"],"Notes (optional)",fields);
  const today=new Date();
  form.elements.namedItem("paymentDate").value=
    [today.getFullYear(),String(today.getMonth()+1).padStart(2,"0"),
      String(today.getDate()).padStart(2,"0")].join("-");
  if(!inlineBody)drawer.show();
  const submit=form.querySelector('[type="submit"]'),formVersion=formRequestVersion,page=state.page,user=state.user;
  const current=()=>state.user===user&&state.page===page&&state.paymentInvoiceId===invoice.id&&formRequestVersion===formVersion&&fields.isConnected;
  submit.disabled=true;
  try{
    const [cash,bank]=await Promise.all([loadActiveOptions("cash",{type:"Cash"}),loadActiveOptions("bank",{type:"Bank"})]);
    if(!current())return;
    const accounts=[...cash,...bank];
    const accountField=form.elements.namedItem("moneyAccountId");
    const methodField=form.elements.namedItem("method");
    accountField.innerHTML='<option value="">Select Cash/Bank</option>'+accounts.map(account=>'<option value="'+account.id+'">'+e(account.code+" · "+account.name+" ("+account.type+")")+'</option>').join("");
    accountField.disabled=false;
    const impact=fields.querySelector("#paymentVoucherImpact");
    const dateField=form.elements.namedItem("paymentDate");
    const revalidate=wireFinancialAllocations({fields,primary:invoice,partyId:invoice.supplierId,partyKey:"supplierId",
    source:"purchase",screen:"purchase",filters:{status:"Received"},eligible:"Received",kind:"payment",documentName:"Invoice",addId:"addPaymentInvoice",
    amountField:form.elements.namedItem("amount"),current,onPreview:({valid,cents,due})=>{
      const account=accounts.find(x=>x.id===Number(accountField.value));
      methodField.value=account?(account.type==="Cash"?"Cash":"BankTransfer"):"";
      const available=account?Math.round(Number(account.balance)*100):0;
      const validDate=account&&dateField.value>=account.openingDate;
      submit.disabled=!valid||!account||!validDate||cents>available||Boolean(inlineBody&&root.querySelector("#returnSourceInvoice").disabled);
      impact.textContent=!account?"Select the paying account.":!validDate?"Payment date precedes account opening.":
        !valid?"Enter valid invoice amounts.":cents>available?"Insufficient available cash/bank balance.":
        "Payment: "+money.format(cents/100)+" · Account after: "+money.format((available-cents)/100)+" · Selected invoices due: "+money.format(due/100);
    }});
    const refresh=()=>{
      const account=accounts.find(x=>x.id===Number(accountField.value));
      methodField.value=account?(account.type==="Cash"?"Cash":"BankTransfer"):"";
      revalidate();
    };
    accountField.addEventListener("change",refresh);
    dateField.addEventListener("input",refresh);
    root.onpaymentvoucherrevalidate=refresh;
    if(!accounts.length)impact.textContent="Create an active Cash/Bank account first.";
  }catch(error){
    if(current()){fields.querySelector("#paymentVoucherImpact").textContent=error.message;submit.disabled=true;}
  }
}

document.getElementById("recordForm").addEventListener("invalid",event=>{
  const optional=event.target.closest("details.optional-fields");
  if(optional)optional.open=true;
},true);

document.getElementById("recordForm").addEventListener("submit",async event=>{
  event.preventDefault();
  const form=event.currentTarget;
  if(!form.reportValidity()||!liveScreens.has(state.page))return;
  const button=form.querySelector('[type="submit"]');
  if(button.disabled)return;
  const errorBox=document.getElementById("recordFormError");
  form.querySelectorAll("[data-server-error]").forEach(node=>node.remove());
  form.querySelectorAll('[aria-invalid="true"]').forEach(node=>node.removeAttribute("aria-invalid"));
  errorBox.textContent="";
  button.disabled=true;
  formSaving=true;
  const controls=[...recordDrawer.querySelectorAll("button,input,select,textarea")].filter(control=>!control.disabled);
  const page=state.page;
  try {
    const fields=Object.fromEntries(new FormData(form));
    controls.forEach(control=>{control.disabled=true;});
    if(["customerLedger","supplierLedger"].includes(page)){
      const supplier=page==="supplierLedger",partyField=supplier?"supplierId":"customerId";
      if(Number(fields[partyField])!==(supplier?state.ledgerSupplierId:state.ledgerCustomerId))throw new Error("Select the same party again.");
      await api.save(page,{
        [partyField]:Number(fields[partyField]),...(!supplier?{projectId:fields.projectId?Number(fields.projectId):null}:{}),
        moneyAccountId:Number(fields.moneyAccountId),direction:fields.direction,amount:Number(fields.amount),entryDate:fields.entryDate,
        reference:fields.reference||"",notes:fields.notes||"",requestId:fields.requestId
      });
      state.current=Math.max(1,Math.ceil((state.total+1)/20));
      closeRecordDrawer();toast((supplier?"Supplier":"Customer")+" cash entry posted.");
      await refreshAfterSave(page);return;
    }
    if(page==="adjustment"){
      fields.lines=[...form.querySelectorAll(".adjustment-line")].map(row=>({
        materialId:row.querySelector(".adjustment-material").value,physicalQuantity:row.querySelector(".adjustment-qty").value,
        bookQuantity:row.dataset.bookQuantity
      }));
      await api.postAdjustmentVoucher(contract.createRequest("adjustment",fields));
      state.current=1;closeRecordDrawer();toast("Stock adjustment voucher posted.");
      await refreshAfterSave(page);return;
    }
    if(page==="opening"){
      fields.lines=[...form.querySelectorAll(".opening-line")].map(row=>({
        materialId:row.querySelector(".opening-material").value,quantity:row.querySelector(".opening-qty").value,
        unitCost:row.querySelector(".opening-cost").value
      }));
      await api.postOpeningVoucher(contract.createRequest("opening",fields));
      state.current=1;closeRecordDrawer();toast("Opening stock voucher posted.");
      await refreshAfterSave(page);return;
    }
    if(page==="siteIssues"){
      fields.lines=[...form.querySelectorAll(".issue-line")].map(row=>({materialId:row.querySelector(".issue-material").value,quantity:row.querySelector(".issue-quantity").value}));
      await api.postSiteIssueVoucher(contract.createRequest("siteIssues",fields));
      state.current=1;closeRecordDrawer();toast("Material issue voucher posted. All site stock updated.");
      await refreshAfterSave(page);return;
    }
    if(page==="materialTransfers"){
      if(fields.transferMode==="dispatch"){
        fields.lines=[...form.querySelectorAll(".transfer-line")].map(line=>({
          materialId:line.querySelector(".transfer-material").value,
          quantity:line.querySelector(".transfer-quantity").value
        }));
        await api.dispatchMaterialVoucher(contract.createRequest("materialTransfers",fields));
      }else if(fields.transferMode==="receiveVoucher"){
        const lines=[...form.querySelectorAll(".voucher-receipt-qty")].filter(x=>Number(x.value)>0).map(x=>({
          transferId:Number(x.dataset.transferId),requestId:x.dataset.requestId,quantity:Number(x.value),remarks:fields.remarks.trim()
        }));
        await api.receiveMaterialVoucher(Number(fields.voucherId),{lines});
      }else if(fields.transferMode==="receive"){
        await api.receiveMaterialTransfer(Number(fields.transferId),{requestId:fields.requestId,quantity:Number(fields.quantity),remarks:fields.remarks.trim()});
      }else if(fields.transferMode==="loss"){
        await api.resolveMaterialTransferLoss(Number(fields.transferId),{requestId:fields.requestId,quantity:Number(fields.quantity),kind:fields.kind,remarks:fields.remarks.trim()});
      }else throw new Error("Unknown transfer operation.");
      state.current=1;closeRecordDrawer();toast("Material transfer updated.");
      await refreshAfterSave(page);
      return;
    }
    if(page==="purchasePayments" && state.reverseSupplierPaymentId){
      if(fields.confirmed!=="on")
        throw new Error("Confirm the supplier payment correction.");
      await api.reverseSupplierPayment(state.reverseSupplierPaymentId,
        fields.reversalDate,fields.reason.trim(),
        fields.fundsRestoredConfirmed==="on");
      state.reverseSupplierPaymentId=null;
      closeRecordDrawer();toast("Supplier payment reversed and balances corrected.");
      await refreshAfterSave("purchasePayments");
      return;
    }
    if(page==="customerReceipts" && state.reverseReceiptId){
      if(fields.confirmed!=="on")
        throw new Error("Confirm the receipt correction.");
      await api.reverseCustomerReceipt(
        state.reverseReceiptId,fields.reversalDate,fields.reason.trim());
      state.reverseReceiptId=null;
      closeRecordDrawer();toast("Receipt reversal posted and balances corrected.");
      await refreshAfterSave("customerReceipts");
      return;
    }
    if(["sales","customerReceipts"].includes(page) && state.collectRaId){
      const extra=[...form.querySelectorAll(".receipt-allocation")];
      if(extra.length)fields.lines=[{raBillId:fields.raBillId,amount:fields.amount},...extra.map(row=>({
        raBillId:row.querySelector("select").value,amount:row.querySelector("input").value
      }))];
      const payload=contract.createRequest("customerReceipts",fields);
      if(fields.lines)await api.postCustomerReceiptVoucher(payload);
      else await api.save("customerReceipts",payload);
      state.collectRaId=null;
      closeRecordDrawer();toast("Customer receipt recorded and account balance updated.");
      await refreshAfterSave(page);
      return;
    }
    if(page==="purchasePayments" && state.allocatePaymentId){
      const payload=contract.createRequest("supplierPaymentAllocations",fields);
      await api.save("supplierPaymentAllocations",payload);
      state.allocatePaymentId=null;
      closeRecordDrawer();toast("Supplier payment funded from selected account.");
      await refreshAfterSave("purchasePayments");
      return;
    }
    if(["cash","bank","moneyTransfers"].includes(page) && state.transferFromAccountId){
      const payload=contract.createRequest("moneyTransfers",fields);
      await api.save("moneyTransfers",payload);
      state.transferFromAccountId=null;
      closeRecordDrawer();toast("Internal transfer posted to both account balances.");
      await refreshAfterSave(page);
      return;
    }
    if(["purchase","purchaseReturns"].includes(page) && state.returnInvoiceId){
      fields.lines=[...form.querySelectorAll("[data-return-line]")].filter(row=>Number(row.querySelector(".return-voucher-qty").value)>0).map(row=>({
        purchaseInvoiceLineId:row.dataset.returnLine,quantity:row.querySelector(".return-voucher-qty").value
      }));
      const payload=contract.createRequest("purchaseReturns",fields);
      await api.postPurchaseReturnVoucher(payload);
      state.current=1;
      state.returnInvoiceId=null;
      closeRecordDrawer();toast("Supplier return posted. Stock and payable updated.");
      await refreshAfterSave(page);
      return;
    }
    if(["purchase","purchasePayments"].includes(page) && state.paymentInvoiceId){
      const extra=[...form.querySelectorAll(".payment-allocation")];
      if(extra.length)fields.lines=[{purchaseInvoiceId:fields.purchaseInvoiceId,amount:fields.amount},...extra.map(row=>({
        purchaseInvoiceId:row.querySelector("select").value,amount:row.querySelector("input").value
      }))];
      const payment=contract.createRequest("purchasePayments",fields);
      if(!payment.moneyAccountId)throw new Error("Select the paying account.");
      if(fields.lines)await api.postSupplierPaymentVoucher(payment);
      else await api.save("purchasePayments",payment);
      state.paymentInvoiceId=null;
      closeRecordDrawer();toast("Payment posted. Supplier dues and Cash/Bank updated.");
      await refreshAfterSave(page);
      return;
    }
    if(["sales","salesReturns"].includes(page) && state.creditRaId){
      const payload=contract.createRequest("salesReturns",fields);
      await api.save("salesReturns",payload);
      state.creditRaId=null;
      closeRecordDrawer();toast("Credit adjustment posted against issued RA bill.");
      await refreshAfterSave(page);
      return;
    }
    if(page==="sales" && state.issueRaId){
      if(fields.measurementVerified!=="on")
        throw new Error("Confirm the measured work before issuing.");
      await api.issueRaBill(state.issueRaId,Number(fields.customerId));
      state.issueRaId=null;
      closeRecordDrawer();toast("RA bill issued to the project client.");
      await refreshAfterSave("sales");
      return;
    }
    if(page==="sales"){
      fields.lines=[...form.querySelectorAll(".ra-line")].map(row=>({
        description: row.querySelector('[name="workDescription"]').value,
        unit: row.querySelector('[name="workUnit"]').value,
        quantity: row.querySelector('[name="workQuantity"]').value,
        rate: row.querySelector('[name="workRate"]').value
      }));
    }
    if(page==="purchase"){
      // Receipt intent exists only for this explicit authorized submit action.
      // Implicit submits and keyboard navigation always save a draft.
      fields.receiveNow=event.submitter?.id==="purchaseReceiveButton"&&state.user?.role==="Admin"?"yes":"";
      fields.lines=[...form.querySelectorAll(".purchase-line")].map(row=>({
        materialId: row.querySelector('[name="lineMaterialId"]').value,
        quantity: row.querySelector('[name="lineQuantity"]').value,
        unitPrice: row.querySelector('[name="lineUnitPrice"]').value
      }));
      if(new Set(fields.lines.map(line=>line.materialId)).size!==fields.lines.length){
        toast("Each material can appear only once.");
        return;
      }
    }
    const payload=contract.createRequest(page,fields);
    const saved=await api.save(page,payload,state.editId,page==="purchase"?state.purchaseDraftVersion:null);
    if(page==="purchase"){
      // The project selector filters the register, not where purchases may be received.
      // If the saved invoice is outside the filter, reveal it without forcing a project.
      if(state.project&&Number(state.project)!==saved.projectId){
        state.project="";
        projectControl.value="";
      }
      if(state.status&&state.status!==saved.status){
        state.status="";
        document.getElementById("statusFilter").value="";
      }
      if(state.query.trim()&&![saved.invoiceNumber,saved.supplierName].some(value=>String(value??"").toLowerCase().includes(state.query.trim().toLowerCase()))){
        state.query="";
        document.getElementById("tableSearch").value="";
      }
    }
    if(["opening","adjustment","siteIssues","purchase"].includes(page))state.current=1;
    closeRecordDrawer();toast(({purchase:payload.receiveNow?"Purchase saved and materials received.":"Purchase draft saved. Receive materials when delivered.",sales:saved?.status==="Issued"?"RA invoice issued.":"RA draft saved. Issue the bill after verification.",opening:"Opening stock posted.",adjustment:"Stock adjustment posted.",siteIssues:"Material issued. Site stock updated."})[page]||"Record saved.");state.editId=null;
    await refreshAfterSave(page);
  } catch(error){
    errorBox.textContent=error.message;
    const validationErrors=page==="purchase"&&error.status===409&&error.message==="Supplier invoice number already exists."
        ? {InvoiceNumber:[error.message]} : error.validationErrors;
    showFieldErrors(form,validationErrors);
    errorBox.focus();
  }
  finally{formSaving=false;controls.forEach(control=>{control.disabled=false;});button.disabled=false;if(page==="adjustment")document.getElementById("recordFormFields").onadjustmentvoucherrevalidate?.();if(page==="opening")document.getElementById("recordFormFields").onopeningvoucherrevalidate?.();if(page==="siteIssues")document.getElementById("recordFormFields").onissuevoucherrevalidate?.();if(state.returnInvoiceId)document.getElementById("recordFormFields").onreturnvoucherrevalidate?.();if(state.collectRaId)document.getElementById("recordFormFields").onreceiptvoucherrevalidate?.();if(state.paymentInvoiceId)document.getElementById("recordFormFields").onpaymentvoucherrevalidate?.();if(state.creditRaId)document.getElementById("recordFormFields").oncreditrevalidate?.();if(state.transferFromAccountId)document.getElementById("recordFormFields").onmoneytransferrevalidate?.();if(["customerLedger","supplierLedger"].includes(page))document.getElementById("recordFormFields").oncustomercashrevalidate?.();}
});
document.getElementById("openMenu").addEventListener("click",()=>{
  document.getElementById("sidebar").classList.add("open");
  document.getElementById("menuScrim").classList.add("show");
  document.getElementById("openMenu").setAttribute("aria-expanded","true");
  syncMenuAccess();
  document.getElementById("closeMenu").focus();
});
document.getElementById("closeMenu").addEventListener("click",closeMenu);
document.getElementById("menuScrim").addEventListener("click",closeMenu);
document.getElementById("toggleSidebar").addEventListener("click",event=>{
  const collapsed=document.getElementById("appShell").classList.toggle("sidebar-collapsed");
  const toggle=event.currentTarget;
  const label=collapsed?"Expand sidebar":"Collapse sidebar";
  toggle.setAttribute("aria-expanded",String(!collapsed));
  toggle.setAttribute("aria-label",label);
  toggle.title=label;
});
function validateRequiredText(field){
  if(field.willValidate && field.required && field.matches("input:not([type]), input[type=text], textarea") &&
      field.value && !field.value.trim() && field.validity.valid){
    field.setCustomValidity("Enter a value. Spaces alone are invalid.");
    field.reportValidity();
    field.setCustomValidity("");
    return false;
  }
  return true;
}
document.addEventListener("submit",event=>{
  const invalid=[...event.target.elements].find(field=>!validateRequiredText(field));
  if(invalid){
    event.preventDefault();
    event.stopPropagation();
  }
},true);
// Prevent accidental numeric changes while scrolling. Delegation covers
// every current and dynamically added number input, including modal fields.
// Blur rather than cancel the wheel event so native scrolling remains available.
document.addEventListener("wheel",event=>{
  const field=document.activeElement;
  if(event.deltaY!==0 && !event.ctrlKey && field?.matches('input[type="number"]') &&
      event.target===field)field.blur();
},{capture:true,passive:true});
// A single keyboard flow for login, master, transaction and catalog forms.
function visibleFormControl(control){
  return !control.matches(':disabled, [readonly], [type="hidden"]') &&
    control.tabIndex>=0 && !control.closest("details:not([open]), [hidden]") &&
    control.getClientRects().length>0 && getComputedStyle(control).visibility==="visible";
}
function keyboardFields(form){
  return [...form.elements].filter(control=>
    (control.matches("input, select, textarea") &&
      !control.matches('[type="button"], [type="reset"], [type="submit"], [type="image"]') ||
      control.matches("button[data-add-row]")) && visibleFormControl(control));
}
document.addEventListener("keydown",event=>{
  if(!["Enter","ArrowUp","ArrowDown"].includes(event.key) || event.defaultPrevented || event.isComposing ||
      event.shiftKey || event.ctrlKey || event.altKey || event.metaKey)return;
  const field=event.target, form=field.form;
  if(!form || !field.matches("input, select, textarea, button"))return;
  const submit=[...form.elements].find(control=>
    control.matches('button[type="submit"], input[type="submit"]') && visibleFormControl(control));
  if(![...form.elements].some(control=>control.matches('[type="submit"]')))return;
  const fields=keyboardFields(form);
  if(submit)fields.push(submit);
  const index=fields.indexOf(field);
  if(index<0)return;
  // Buttons keep their native explicit activation. Never post on held Enter.
  if(event.key==="Enter" && field.matches("button, input[type=submit]")){
    if(event.repeat)event.preventDefault();
    return;
  }
  if(event.key!=="Enter"){
    // Native controls retain their essential internal keyboard interaction.
    // For a single select, use Alt+Down (or Space) to open the option list.
    if(field.matches("textarea, select[multiple], select[size]:not([size=\"1\"]), input[type=date], input[type=time], input[type=datetime-local], input[type=month], input[type=week], input[type=radio], input[type=checkbox], input[type=range], input[type=color], input[type=file]"))return;
    event.preventDefault();
    fields[index+(event.key==="ArrowUp"?-1:1)]?.focus();
    return;
  }
  if(field.type==="file" && !field.files.length)return;
  event.preventDefault();
  if(event.repeat || !validateRequiredText(field) || !field.reportValidity())return;
  // A final Enter focuses Save. Only a deliberate second key press submits.
  fields[index+1]?.focus();
});
document.addEventListener("keydown",event=>{
  const sidebar=document.getElementById("sidebar");
  if(!sidebar.classList.contains("open"))return;
  if(event.key==="Escape"){event.preventDefault();closeMenu();return;}
  if(event.key!=="Tab"||!window.matchMedia("(max-width: 991px)").matches)return;
  const focusable=[...sidebar.querySelectorAll('a[href],summary,button:not([disabled]),[tabindex]:not([tabindex="-1"])')]
    .filter(node=>node.getClientRects().length>0 &&
      (!node.closest("details:not([open])")||node.matches("summary")));
  if(!focusable.length)return;
  const first=focusable[0],last=focusable[focusable.length-1];
  if(event.shiftKey&&(document.activeElement===first||!sidebar.contains(document.activeElement))){
    event.preventDefault();last.focus();
  }else if(!event.shiftKey&&(document.activeElement===last||!sidebar.contains(document.activeElement))){
    event.preventDefault();first.focus();
  }
});
window.matchMedia("(max-width: 991px)").addEventListener("change",closeMenu);
const recordForm=document.getElementById("recordForm");
const drawerBody=recordDrawer.querySelector(".drawer-body");
const drawerActions=recordForm.querySelector(".drawer-actions");
function focusFirstRecordField(){
  if(!recordDrawer.classList.contains("show") || recordDrawer.classList.contains("hiding"))return;
  if(recordForm.contains(document.activeElement) && document.activeElement!==recordForm)return;
  keyboardFields(recordForm).find(field=>!field.matches("button"))?.focus();
}
recordDrawer.addEventListener("shown.bs.offcanvas",focusFirstRecordField);
const recordFields=document.getElementById("recordFormFields");
new MutationObserver(focusFirstRecordField).observe(recordFields,{childList:true,subtree:true,attributes:true,attributeFilter:["disabled"]});
recordForm.addEventListener("focusin",event=>{
  const field=event.target;
  if(!field.matches("input, select, textarea"))return;
  requestAnimationFrame(()=>{
    if(document.activeElement!==field || !field.getClientRects().length)return;
    const body=drawerBody.getBoundingClientRect();
    const actions=drawerActions.getBoundingClientRect();
    const input=field.getBoundingClientRect();
    const label=field.labels?.[0];
    const top=(label?.getClientRects().length ? Math.min(input.top,label.getBoundingClientRect().top) : input.top)-8;
    const bottom=Math.min(body.bottom,actions.top)-8;
    if(input.bottom>bottom)drawerBody.scrollTop+=input.bottom-bottom;
    else if(top<body.top)drawerBody.scrollTop+=top-body.top;
  });
});
function markFormDirty(event){
  if(!event.target.matches("#returnSourceSearch, #returnSourceInvoice, #receiptSourceCustomer"))formDirty=true;
}
recordForm.addEventListener("input",markFormDirty);
recordForm.addEventListener("change",markFormDirty);
recordDrawer.addEventListener("show.bs.offcanvas",()=>{
  document.querySelectorAll("#toastContainer [data-next-action]").forEach(node=>bootstrap.Toast.getOrCreateInstance(node).hide());
  formRequestVersion++;
  formDirty=false;
  allowDrawerClose=false;
  document.getElementById("recordFormError").textContent="";
});
recordDrawer.addEventListener("hide.bs.offcanvas",event=>{
  if(formSaving&&!allowDrawerClose){event.preventDefault();return;}
  if(state.user && formDirty && !allowDrawerClose &&
      !window.confirm("Discard unsaved changes?")){
    event.preventDefault();
    return;
  }
  formRequestVersion++;
  allowDrawerClose=false;
});
recordDrawer.addEventListener("hidden.bs.offcanvas",()=>{
  clearPurchaseReceiveButton();
  resetFormContext();
  document.getElementById("recordFormFields").onpaymentvoucherrevalidate=null;
  document.getElementById("recordFormFields").oncreditrevalidate=null;
  document.getElementById("recordFormFields").onmoneytransferrevalidate=null;
  document.getElementById("recordFormFields").oncustomercashrevalidate=null;
  document.getElementById("recordFormFields").onreceiptvoucherrevalidate=null;
  document.getElementById("recordFormFields").onadjustmentvoucherrevalidate=null;
  document.getElementById("recordFormFields").onopeningvoucherrevalidate=null;
  document.getElementById("recordFormFields").onissuevoucherrevalidate=null;
  document.getElementById("recordFormFields").onreturnvoucherrevalidate=null;
  formDirty=false;
});
document.getElementById("helpButton").addEventListener("click",()=>window.open(location.port==="5500"?"user-manual/README.md":"user-manual.txt","_blank","noopener,noreferrer"));
projectControl.addEventListener("change",event=>{
  state.project=event.target.value;state.site="";state.transferTo="";state.current=1;
  if(["valuation","purchaseHistory","materialTransfers"].includes(state.page))list();
  if(projectScopedScreens.has(state.page))loadMaster();
});
window.addEventListener("hashchange",render);
if(!location.hash)location.hash="#overview";
syncMenuAccess();
showLogin();
})();
