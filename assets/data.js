/* Screen metadata only. Business records always come from authenticated APIs. */
(() => {
  // Optional tax workspace; change to true when the client needs GST/TDS.
  const taxEnabled = false;
  const bankReconciliationEnabled = false;
  // New billing is retired. Keep legacy registers for existing financial history.
  const billingEnabled = false;
  const columns=(...defs)=>defs.map(([key,label,type])=>({key,label,type:type||"text"}));
  const screens={
    projects:{detailOnly:["location", "manager", "progress", "budget"],title:"Projects",subtitle:"Building contracts, active sites and execution status.",action:"New project",
      columns:columns(["code","Project no."],["name","Project name"],["client","Client"],["location","Location"],["manager","Project manager"],["progress","Progress","percent"],["budget","Contract value","money"],["status","Status","status"]),rows:[]},
    sites:{detailOnly:["location", "supervisor", "stage"],title:"Construction Sites",subtitle:"Site registers, project allocation and on-site supervision.",action:"Add site",
      columns:columns(["code","Site no."],["site","Site / block"],["project","Project"],["location","Address"],["supervisor","Site in-charge"],["stage","Current stage"],["status","Status","status"]),rows:[]},
    warehouses:{detailOnly:["location", "supervisor"],title:"Warehouse Master",subtitle:"Manage independent storage locations.",action:"Add warehouse",
      columns:columns(["code","Warehouse no."],["name","Warehouse name"],["location","Location"],["supervisor","Store in-charge"],["status","Status","status"]),rows:[]},
    items:{title:"Material / Item Master",subtitle:"Material records, units and standard rates.",action:"Add material",
      columns:columns(["code","Material no."],["name","Description"],["category","Category"],["unit","Unit"],["rate","Standard rate","money"],["min","Minimum stock","number"],["status","Status","status"]),rows:[]},
    materialGroups:{title:"Material Groups",subtitle:"Define the top level of the material classification.",action:"Add group",catalogType:"Group",rows:[]},
    materialSubgroups:{title:"Material Subgroups",subtitle:"Organize materials within a group.",action:"Add subgroup",catalogType:"Subgroup",rows:[]},
    materialCategories:{title:"Material Categories",subtitle:"Define the categories assigned to individual materials.",action:"Add category",catalogType:"Category",rows:[]},
    materialUnits:{title:"Material Units",subtitle:"Manage units of measure used by materials.",action:"Add unit",catalogType:"Unit",rows:[]},
    opening:{title:"Opening Stock",subtitle:"Opening material quantity recorded against each site or warehouse.",action:"New opening entry",
      columns:columns(["number","Voucher no."],["date","Date"],["project","Stock location"],["lineCount","Materials","number"],["value","Value","money"],["status","Status","status"]),rows:[]},
    adjustment:{title:"Stock Adjustment",subtitle:"Record verified physical-count differences, loss or damaged materials.",action:"New adjustment",
      columns:columns(["number","Voucher no."],["date","Date"],["project","Stock location"],["lineCount","Materials","number"],["reason","Reason"],["status","Status","status"]),rows:[]},
    valuation:{title:"Location Stock",subtitle:"Site and warehouse stock after posted receipts, returns, issues and adjustments.",action:null,
      columns:columns(["code","Material no."],["name","Material"],["project","Stock location"],["qty","Available quantity","number"],["unit","Unit"],["minimum","Minimum stock","number"],["stockState","Stock level","status"],["rate","Average cost","money"],["value","Stock value","money"]),rows:[]},
    suppliers:{detailOnly:["contact", "city"],title:"Supplier Management",subtitle:"Material vendors, contact details and account balances.",action:"Add supplier",
      columns:columns(["code","Supplier no."],["name","Supplier name"],["contact","Contact person"],["phone","Phone"],["city","City"],["balance","Outstanding","money"],["status","Status","status"]),rows:[]},
    purchase:{title:"Purchase Invoices",subtitle:"Supplier invoice drafts, received materials, returns and outstanding.",action:"New purchase invoice",
      columns:columns(["number","Invoice no."],["date","Date"],["supplier","Supplier"],["project","Project / site"],["material","Material"],["amount","Invoice value","money"],["balance","Balance","money"],["status","Status","status"]),rows:[]},
    purchaseReturns:{title:"Purchase Returns",subtitle:"Posted supplier returns linked to received purchase invoices.",action:"Return material",
      columns:columns(["number","Return no."],["date","Date"],["supplier","Supplier"],["site","Stock location"],["reference","Purchase invoice"],["lineCount","Materials","number"],["amount","Amount","money"],["status","Status","status"]),rows:[]},
    purchasePayments:{title:"Purchase Payments",subtitle:"Record supplier payments and select the account used to pay.",action:"Record payment",
      columns:columns(["number","Payment no."],["date","Payment date"],["supplier","Supplier"],["reference","Against invoice(s)"],["mode","Mode"],["amount","Amount paid","money"],["status","Status","status"]),rows:[]},
    supplierOutstanding:{title:"Supplier Outstanding",subtitle:"Supplier bills, payments, direct money movements and returns.",action:null,
      columns:columns(["code","Supplier no."],["name","Supplier"],["invoiced","Received value","money"],["paid","Paid","money"],["directCashIn","Direct Cash In","money"],["directCashOut","Direct Cash Out","money"],["tds",taxEnabled?"TDS withheld":"Deductions","money"],["balance","Outstanding","money"]),rows:[]},
    purchaseHistory:{title:"Purchase History",subtitle:"Received invoices and material history with return-adjusted value.",action:null,
      invoiceColumns:columns(["number","Invoice no."],["date","Date"],["supplier","Supplier"],["project","Stock location"],["lineCount","Materials","number"],["gross","Gross value","money"],["returnedAmount","Returns","money"],["amount","Net value","money"],["status","Status","status"]),
      materialColumns:columns(["number","Invoice no."],["date","Date"],["supplier","Supplier"],["material","Material"],["project","Project / site"],["qty","Net qty","number"],["returned","Returned","number"],["amount","Net value","money"],["status","Status","status"]),
      columns:columns(["number","Invoice no."],["date","Date"],["supplier","Supplier"],["material","Material"],["project","Project / site"],["qty","Net qty","number"],["returned","Returned","number"],["amount","Net value","money"],["status","Status","status"]),rows:[]},
    customers:{detailOnly:["contact", "city"],title:"Customer Management",subtitle:"Client companies and billing contacts. Receivable balances follow certified billing.",action:"Add customer",
      columns:columns(["code","Customer no."],["name","Customer / client"],["contact","Contact person"],["phone","Phone"],["city","City"],["balance","Amount to receive","money"],["status","Status","status"]),rows:[]},
    sales:{title:billingEnabled?"Sales Invoices / RA Bills":"Previous Billing",subtitle:billingEnabled?"Project measurement drafts, issued bills and allocated customer receipts.":"Historical documents and outstanding settlements only. New entries use Customer Ledger.",action:billingEnabled?"New RA draft":null,
      columns:columns(["number","RA bill / Invoice"],["date","Date"],["customer","Client"],["project","Project"],["description","Work description"],["amount","Bill value","money"],["balance","Amount to receive","money"],["status","Status","status"]),rows:[]},
    salesReturns:{title:"Sales Credit Notes",subtitle:"Reduce the outstanding bill amount without refunding cash or returning materials.",action:"New credit note",
      columns:columns(["number","Credit note"],["date","Date"],["customer","Client"],["project","Project"],["reference","Invoice"],["reason","Reason"],["amount","Amount","money"],["status","Status","status"]),rows:[]},
    salesHistory:{title:"Sales History",subtitle:"Issued RA bill register with separately recorded credits and receipts.",action:null,
      columns:columns(["number","RA bill no."],["date","Bill date"],["customer","Customer"],["project","Project"],["description","Measured work"],["amount","Issued amount","money"],["credits","Credited","money"],["received","Collected","money"],["balance","Still due","money"],["status","Status","status"]),rows:[]},
    cash:{title:"Cash Accounts",subtitle:"Opening and current cash balances including funded movements and internal transfers.",action:"Add cash account",
      columns:columns(["code","Account no."],["name","Cash account"],["openingDate","Opening date"],["opening","Opening balance","money"],["balance","Current balance","money"],["status","Status","status"]),rows:[]},
    bank:{title:"Bank Accounts",subtitle:"Opening and current bank balances.",action:"Add bank account",
      columns:columns(["code","Account no."],["name","Account name"],["bankName","Bank"],["maskedAccount","Account last 4"],["opening","Opening balance","money"],["balance","Current balance","money"],["status","Status","status"]),rows:[]},
    moneyTransfers:{title:"Internal Transfers",subtitle:"Record money moved between your own Cash and Bank accounts.",action:"New transfer",
      columns:columns(["reference","Transfer reference"],["date","Date"],["from","From account"],["to","To account"],["amount","Amount","money"],["status","Status","status"]),rows:[]},
    customerReceipts:{title:"Customer Receipts",subtitle:"Recorded payments and one-time audited corrections.",action:"Record receipt",
      columns:columns(["reference","Receipt reference"],["date","Receipt date"],["customer","Customer"],["number","RA bill(s)"],["account","Cash / bank"],["amount","Amount","money"],["status","Status","status"]),rows:[]},
    customerLedger:{title:billingEnabled?"Customer Billing Statement":"Customer Ledger",subtitle:"Customer balance and Cash In / Cash Out by project.",action:null,
      columns:columns(["date","Date"],["number","Document"],["customer","Client"],["project","Project"],["description","Transaction"],["debit","Debit","money"],["credit","Credit","money"],["cashIn","Cash In","money"],["cashOut","Cash Out","money"],["balance","Balance","money"]),rows:[]},
    supplierLedger:{title:"Supplier Ledger",subtitle:"Purchases, returns, payments and direct Cash In / Cash Out. Direct movements do not allocate invoices.",action:null,
      columns:columns(["date","Date"],["number","Document"],["supplier","Supplier"],["invoice","Purchase invoice"],["description","Narration"],["debit","Debit","money"],["credit","Credit","money"],["cashIn","Cash In","money"],["cashOut","Cash Out","money"],["balance","Balance","money"]),rows:[]},
    ...(taxEnabled ? {taxRegister:{title:"GST / TDS Tax Register",subtitle:"Approved line-level tax snapshots for received purchases and issued RA bills. Existing balances remain pre-tax.",action:null,
      columns:columns(["date","Invoice date"],["number","Invoice no."],["type","Document"],["base","Taxable value","money"],["cgst","CGST","money"],["sgst","SGST","money"],["igst","IGST","money"],["gst","GST total","money"],["gross","Invoice + GST","money"],["tds","Estimated TDS","money"]),rows:[]}} : {}),
    ...(bankReconciliationEnabled ? {bankReconciliation:{title:"Bank Reconciliation",subtitle:"Match actual bank statement lines with recorded bank movements. No duplicate postings.",action:null,
      columns:columns(["date","Statement date"],["reference","Bank reference"],["direction","Money in / out"],["amount","Amount","money"],["description","Narration"],["status","Match status","status"]),rows:[]}} : {}),
    dayBook:{title:"Cash/Bank Day Book",subtitle:"Internal transfers and funded customer/supplier movements; not a general ledger.",action:null,
      columns:columns(["date","Date"],["number","Voucher no."],["type","Voucher type"],["party","Party / account"],["project","Account type"],["description","Description"],["debit","Money in","money"],["credit","Money out","money"]),rows:[]},
    outstanding:{title:"Outstanding Report",subtitle:"Net balances across all projects, including direct customer and supplier cash.",action:null,
      columns:columns(["party","Party"],["type","Type"],["invoices","Open bills","number"],["billed","Issued / received","money"],["adjustments","Credits / returns","money"],["paid","Invoice Payments","money"],["directCashIn","Direct Cash In","money"],["directCashOut","Direct Cash Out","money"],["tds",taxEnabled?"TDS withheld":"Deductions","money"],["amount","Net balance","money"],["lastDate","Last activity"],["status","Status","status"]),rows:[]},
    materialTransfers:{title:"Material Transfers",subtitle:"Dispatch between sites and warehouses; receive partially and track stock in transit.",action:"Dispatch material",
      columns:columns(["number","Transfer no."],["date","Dispatched"],["from","From location"],["to","To location"],["lineCount","Materials","number"],["pendingLineCount","Pending lines","number"],["value","Transfer value","money"],["remainingValue","Transit value","money"],["status","Status","status"]),rows:[]},
    siteIssues:{title:"Site Material Issues",subtitle:"Issue one or more materials to a site work front in a single voucher.",action:"New material issue",
      columns:columns(["number","Issue voucher"],["date","Date"],["project","Project / site"],["workFront","Work / location"],["material","Materials"],["lineCount","Lines","number"],["qty","Quantity issued","number"],["unit","Unit"],["issuedTo","Issued to"],["issueCost","Posted material cost","money"],["status","Status","status"]),rows:[]}
  };
  const groups=[
    {label:"Projects",items:[["overview","Dashboard","bi-grid-1x2"],["projects","Projects","bi-buildings"],["sites","Construction Sites","bi-geo-alt"]]},
    {label:"Inventory",items:[["items","Material / Item Master","bi-box-seam"],
      ["adjustment","Stock Adjustment","bi-sliders"],["valuation","Location Stock","bi-bar-chart-line"],["siteIssues","Material Issue","bi-box-arrow-right"],["materialTransfers","Material Transfer","bi-arrow-left-right"]]},
    {label:"Purchase",items:[["suppliers","Supplier Management","bi-truck"],["purchase","Purchase Invoices","bi-receipt"],["purchaseReturns","Purchase Returns","bi-arrow-return-left"],["purchasePayments","Purchase Payments","bi-wallet2"]]},
    {label:billingEnabled?"Sales & Billing":"Customers",items:[["customers","Customer Management","bi-people"],["sales","Sales Invoices / RA Bills","bi-file-earmark-text"],["salesReturns","Credit Notes","bi-arrow-counterclockwise"],["customerReceipts","Customer Receipts","bi-cash-coin"]]},
    {label:"Accounts",items:[["cash","Cash / Bank Accounts","bi-wallet2"],...(bankReconciliationEnabled ? [["bankReconciliation","Bank Reconciliation","bi-check2-square"]] : []),...(taxEnabled ? [["taxRegister","GST / TDS Register","bi-receipt-cutoff"]] : []),["customerLedger","Customer Ledger","bi-journal-bookmark"],["supplierLedger","Supplier Ledger","bi-journal-check"],["dayBook","Day Book","bi-calendar3"],["outstanding","Outstanding Report","bi-clipboard-data"]]},
    {label:"Setup",items:[["warehouses","Warehouse Master","bi-house-door"],["opening","Opening Stock","bi-box-arrow-in-down"],["materialGroups","Material Settings","bi-gear"]]}
  ];
  const tabs={
    materialGroups:[["materialCategories","Categories"],["materialUnits","Units"],["materialGroups","Groups"],["materialSubgroups","Subgroups"]],
    purchase:[["purchase","Invoices"],["purchaseHistory","History"]],
    cash:[["cash","Cash Accounts"],["bank","Bank Accounts"],["moneyTransfers","Internal Transfers"]],
    sales:[["sales","Invoices"],["salesHistory","History"]],
    outstanding:[["outstanding","All parties"],["supplierOutstanding","Supplier summary"]]
  };
  // Sidebar shortcuts are role-focused, not a new permission system.
  // Direct routes and existing API authorization remain unchanged.
  const dailyMenus={
    StoreKeeper:["overview","projects","sites","items","adjustment","valuation","siteIssues","materialTransfers","purchase","purchaseReturns","warehouses","opening"],
    ProjectManager:["overview","projects","sites","items","valuation","siteIssues","materialTransfers","purchase","purchaseReturns","customers","sales","materialGroups","warehouses"],
    Accountant:["overview","projects","sites","items","valuation","siteIssues","materialTransfers","adjustment","suppliers","purchase","purchaseReturns","purchasePayments","customers","sales","salesReturns","customerReceipts","cash","customerLedger","supplierLedger","dayBook","outstanding","bankReconciliation","taxRegister"],
    Viewer:groups.filter(group=>group.label!=="Setup").flatMap(group=>group.items.map(([id])=>id))
  };
  function navigationGroups(role){
    const allowed=role==="Admin"?null:new Set(dailyMenus[role]||["overview"]);
    return groups.map(group=>({label:group.label,items:group.items.filter(([id])=>(billingEnabled||!["sales","salesReturns","customerReceipts"].includes(id))&&(!allowed||allowed.has(id)))}))
      .filter(group=>group.items.length);
  }
  window.SR_DATA={groups,screens,tabs,taxEnabled,bankReconciliationEnabled,billingEnabled,navigationGroups};
})();
