const assert = require("node:assert/strict");
const { chromium } = require("playwright");

const browserUrl = process.env.SR_BROWSER_URL || "http://localhost:5500";
const apiUrl = process.env.SR_BROWSER_API_URL || "http://localhost:5055";
const email = process.env.SR_ADMIN_EMAIL;
const password = process.env.SR_ADMIN_PASSWORD;
const date = new Date().toISOString().slice(0, 10);
const runId = Date.now().toString(36).toUpperCase();

async function legacyBillingFixture(page) {
  await page.route("**/assets/data.js*",async route=>{
    const response=await route.fetch();
    const source=await response.text();
    assert.ok(source.includes("const billingEnabled = false;"));
    await route.fulfill({response,body:source.replace("const billingEnabled = false;","const billingEnabled = true;")});
  });
}
async function navigate(page, route) {
  const parent = { materialSubgroups:"materialGroups", materialCategories:"materialGroups",
    materialUnits:"materialGroups", purchaseHistory:"purchase", salesHistory:"sales",
    supplierOutstanding:"outstanding", bank:"cash", moneyTransfers:"cash" }[route] || route;
  const link = page.locator(`#primaryNav a[href="#${parent}"]`);
  const closedGroup = link.locator("xpath=ancestor::details[not(@open)]");
  if (await closedGroup.count()) await closedGroup.locator("summary").click();
  await link.click();
  if(parent!==route)await page.locator(`nav[aria-label="Section views"] a[href="#${route}"]`).click();
}

async function open(page, route, title) {
  await navigate(page, route);
  await page.locator(".page-title").getByText(title, { exact: true }).waitFor();
  await page.locator("#results .table-responsive").waitFor();
}

async function fill(page, fields) {
  for (const [name, value] of Object.entries(fields)) {
    if(name==="code"){assert.equal(await page.locator('#recordForm [name="code"]').count(),0);continue;}
    await page.locator(`#recordForm [name="${name}"]`).fill(String(value));
  }
}

async function verifyNumberWheel(page, name) {
  const selector = '#recordForm [name="' + name + '"]';
  const field = page.locator(selector).first();
  const original = await field.inputValue();
  for (const delta of [120, -120]) {
    await field.hover();
    await field.focus();
    assert.equal(await field.evaluate(el => el === document.activeElement), true);
    await page.mouse.wheel(0, delta);
    await page.waitForFunction(selector => document.activeElement !== document.querySelector(selector), selector);
    assert.equal(await field.inputValue(), original, name + " must not change on mouse wheel");
  }
}

async function choose(page, name, label) {
  await page.locator(`#recordForm [name="${name}"]`).selectOption({ label });
}

async function submit(page, endpoint, selector='#recordForm button[type="submit"]:not(#purchaseReceiveButton)') {
  const pending = page.waitForResponse(response =>
    response.request().method() === "POST" &&
    new URL(response.url()).pathname === endpoint);
  await page.locator(selector).click();
  const response = await pending;
  assert.equal(response.status(), 201,
    `${endpoint}: ${response.status()} ${await response.text()}`);
  await page.locator("#recordDrawer").waitFor({ state: "hidden" });
  return response.json();
}

async function createMaster(page, route, title, endpoint, fields) {
  await open(page, route, title);
  await page.locator("#createButton").click();
  await page.locator("#recordDrawer").waitFor({ state: "visible" });
  await fill(page, fields);
  const record=await submit(page, endpoint);
  assert.match(record.code,/^\d+$/);
  return record;
}

async function detail(page, text) {
  const row = page.locator("#results tbody tr").filter({ hasText: text });
  await row.first().waitFor();
  await row.first().locator("button[data-record]").click();
  await page.locator("#detailModal").waitFor({ state: "visible" });
}

async function nextAction(page, button) {
  await page.locator(`#detailModal #${button}`).click();
  await page.locator("#recordDrawer").waitFor({ state: "visible" });
}

async function main() {
  assert.ok(email && password, "Browser E2E requires test administrator credentials");
  const browser = await chromium.launch({ headless: true });
  const page = await browser.newPage({ viewport: { width: 1366, height: 900 } });
  const pageErrors = [];
  page.on("pageerror", error => pageErrors.push(error.message));

  try {
    await legacyBillingFixture(page);
    await page.goto(browserUrl, { waitUntil: "domcontentloaded" });
    const login = page.waitForResponse(response =>
      new URL(response.url()).pathname === "/api/auth/login" &&
      response.request().method() === "POST");
    await page.locator("#loginEmail").fill(email);
    await page.locator("#loginPassword").fill(password);
    await page.locator("#loginButton").click();
    const loggedIn = await login;
    assert.equal(loggedIn.status(), 200);
    const { accessToken } = await loggedIn.json();
    assert.ok(accessToken);
    await page.locator("#appShell").waitFor({ state: "visible" });

    const request = async (endpoint, params = {}) => {
      const url = new URL(endpoint, apiUrl);
      for (const [name, value] of Object.entries(params))
        url.searchParams.set(name, String(value));
      const response = await page.request.get(url.toString(), {
        headers: { Authorization: `Bearer ${accessToken}` }
      });
      assert.equal(response.status(), 200, url.toString());
      return response.json();
    };

    const post = (path, data, bearer = accessToken) =>
      page.request.post(new URL(path, apiUrl).toString(), {
        data, headers: bearer ? { Authorization: `Bearer ${bearer}` } : {}
      });

    const projectName = `Finance Project ${runId}`;
    const materialName = `Cement ${runId}`;
    const supplierName = `Finance Supplier ${runId}`;
    const customerName = `Finance Customer ${runId}`;
    const bankName = `Finance Bank ${runId}`;
    const invoiceNumber = `FIN-PUR-${runId}`;
    const billNumber = `FIN-RA-${runId}`;

    const customer = await createMaster(page, "customers", "Customer Management",
      "/api/customers", {
        code: `FIN-C-${runId}`, name: customerName
      });

    await open(page, "projects", "Projects");
    await page.locator("#createButton").click();
    await page.locator("#recordDrawer").waitFor({ state: "visible" });
    await page.locator('#projectClient option[value="'+customer.id+'"]').waitFor({state:"attached"});
    await page.locator("#projectClient").selectOption(String(customer.id));
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await fill(page, {
        code: `FIN-P-${runId}`, name: projectName,
        location: "Kanpur", manager: "Finance Tester", budget: 250000, progress: 0
    });
    const project = await submit(page, "/api/projects");
    assert.ok(Number.isInteger(project.id) && project.id > 0);
    assert.equal(project.customerId, customer.id);
    assert.equal(project.clientName, customer.name);

    await open(page, "sites", "Construction Sites");
    await page.locator("#createButton").click();
    await choose(page, "projectId", projectName);
    assert.equal(await page.locator("#field_location").isVisible(),false);
    for(const field of ["location","supervisor","stage"])assert.match(await page.locator('label[for="field_'+field+'"]').textContent(),/optional/i);
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await fill(page, {
      code: `FIN-S-${runId}`, site: `Finance Site ${runId}`,
      location: "Kanpur", supervisor: "Supervisor", stage: "Foundation"
    });
    const site = await submit(page, "/api/sites");
    assert.equal(site.projectId, project.id);

    const catalogScreens = {
      Group: ["materialGroups", "Material Groups"],
      Subgroup: ["materialSubgroups", "Material Subgroups"],
      Category: ["materialCategories", "Material Categories"],
      Unit: ["materialUnits", "Material Units"]
    };
    const createCatalog = async (type, code, name, parentId = null) => {
      const [route, title] = catalogScreens[type];
      await navigate(page, route);
      await page.getByRole("heading", { name: title, exact: true }).waitFor();
      await page.locator("#catalogAdd").click();
      assert.equal(await page.locator("#catalogCode").count(),0);
      await page.locator("#catalogName").fill(name);
      if (parentId !== null)
        await page.locator("#catalogParent").selectOption(String(parentId));
      if (type === "Unit") {
        await page.locator("#catalogSymbol").fill("bag");
        assert.equal(await page.locator("#catalogUnitType").evaluate(el=>el.required),false);
        assert.match(await page.locator('label[for="catalogUnitType"]').textContent(),/optional/i);
      }
      const endpoint = "/api/material-catalog/" +
        (type === "Unit" ? "units" : "classifications");
      const posted = page.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname === endpoint);
      await page.locator('#catalogForm button[type="submit"]').click();
      const response = await posted;
      assert.equal(response.status(), 201, await response.text());
      const result = await response.json();
      await page.locator("#catalogRows tbody tr")
        .filter({ hasText: name }).waitFor();
      assert.match(result.code,/^\d+$/);
      return result;
    };
    const group = await createCatalog("Group", "GRP-" + runId, "Civil " + runId);
    const subgroup = await createCatalog(
      "Subgroup", "SUB-" + runId, "Binding " + runId, group.id);
    const category = await createCatalog(
      "Category", "CAT-" + runId, "Cement " + runId, subgroup.id);
    const unit = await createCatalog("Unit", "BAG-" + runId, "Bag " + runId);
    assert.equal(unit.unitType,"Other");
    const incompleteGroup = await createCatalog("Group", "EMPTY-" + runId, "Incomplete " + runId);
    await navigate(page, "materialCategories");
    await page.locator("#catalogGroupFilter").selectOption(String(subgroup.id));
    assert.equal(await page.locator("#catalogRows tbody tr").count(),1);
    assert.match(await page.locator("#catalogRows tbody").innerText(),new RegExp(category.code));
    await page.locator("#catalogAdd").click();
    await page.locator("#catalogName").fill("UNSAVED-" + runId);
    page.once("dialog",dialog=>dialog.dismiss());
    await page.locator("#catalogAdd").click();
    assert.equal(await page.locator("#catalogName").inputValue(),"UNSAVED-" + runId);
    page.once("dialog",dialog=>dialog.accept());
    await page.locator("#catalogCancel").click();
    await page.locator("#catalogForm").waitFor({state:"detached"});
    await navigate(page, "materialSubgroups");
    await page.locator("#catalogGroupFilter").selectOption(String(group.id));
    assert.equal(await page.locator("#catalogRows tbody tr").count(), 1);
    assert.match(await page.locator("#catalogRows tbody").innerText(), new RegExp(subgroup.code));
    await open(page, "items", "Material / Item Master");
    assert.equal(await page.locator("#materialMasterPanel").count(), 0);
    await page.locator("#createButton").click();
    assert.equal(await page.locator("#field_group, #field_subgroup").count(),0);
    await page.locator("#field_categoryId").selectOption(String(category.id));
    const categoryLabel=await page.locator("#field_categoryId option:checked").textContent();
    assert.equal(categoryLabel,group.name+" / "+subgroup.name+" / "+category.code+" · "+category.name);
    assert.ok(!(await page.locator("#field_categoryId").innerText()).includes(incompleteGroup.name));
    await page.locator("#field_unitId").selectOption(String(unit.id));
    assert.equal(await page.locator("#field_rate").isVisible(),false);
    for(const field of ["rate","min"])assert.match(await page.locator('label[for="field_'+field+'"]').textContent(),/optional/i);
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await fill(page, {
      code: `FIN-M-${runId}`, name: materialName, rate: 100, min: 0
    });
    const material = await submit(page, "/api/materials");
    assert.equal(material.classificationId, category.id);
    assert.equal(material.unitId, unit.id);
    assert.equal(material.unit,unit.symbol);
    const supplier = await createMaster(page, "suppliers", "Supplier Management",
      "/api/suppliers", {
        code: `FIN-V-${runId}`, name: supplierName
      });
    const warehouse = await createMaster(page,"warehouses","Warehouse Master","/api/warehouses",{
      code:"FIN-W-"+runId,name:"Finance warehouse "+runId
    });
    assert.equal(warehouse.location,"");
    await detail(page,warehouse.name);
    await page.locator("#warehouseStockLink").click();
    await page.locator(".page-title").getByText("Location Stock",{exact:true}).waitFor();
    await page.waitForFunction(expected=>document.querySelector("#stockSite")?.value===expected,"warehouse:"+warehouse.id);
    assert.equal(await page.locator("#activeProject").inputValue(),"");
    await open(page, "opening", "Opening Stock");
    await page.locator("#createButton").click();
    await page.locator("#field_siteId").selectOption("warehouse:"+warehouse.id);
    await page.locator("#field_materialId").selectOption(String(material.id));
    await page.locator('#recordForm [name="quantity"]').fill("5");
    await page.locator('#recordForm [name="unitCost"]').fill("100");
    await page.locator("#openingStockPreview").getByText(/500\.00/).waitFor();
    await submit(page,"/api/opening-stock/vouchers");
    const warehouseBalance=await request("/api/stock/balances",{warehouseId:warehouse.id,materialId:material.id});
    assert.equal(warehouseBalance.items[0].quantity,5);
    assert.equal(warehouseBalance.items[0].value,500);
    await page.locator("#createButton").click();
    await page.locator("#field_siteId").selectOption("warehouse:"+warehouse.id);
    await page.locator("#field_materialId").selectOption(String(material.id));
    await page.locator('#recordForm [name="quantity"]').fill("2");
    await page.locator('#recordForm [name="unitCost"]').fill("100");
    await page.locator('#recordForm button[type="submit"]').click();
    await page.locator("#recordFormError").getByText("Opening stock already posted for this location and material.",{exact:true}).waitFor();
    assert.equal(await page.locator('#recordForm [name="quantity"]').inputValue(),"2");
    const unchangedWarehouse=await request("/api/stock/balances",{warehouseId:warehouse.id,materialId:material.id});
    assert.equal(unchangedWarehouse.items[0].quantity,5);
    assert.equal(unchangedWarehouse.items[0].value,500);
    page.once("dialog",dialog=>dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await page.locator("#createButton").click();
    await page.locator("#field_siteId").selectOption(String(site.id));
    await page.locator("#field_materialId").selectOption(String(material.id));
    await page.locator('#recordForm [name="quantity"]').fill("2.125");
    await page.locator('#recordForm [name="unitCost"]').fill("12.50");
    await page.locator("#openingStockPreview").getByText(/26\.56/).waitFor();
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state:"hidden" });

    const bank = await createMaster(page, "bank", "Bank Accounts",
      "/api/money-accounts", {
        name: bankName,
        bankName: "Test Bank", openingDate: date, openingBalance: 500
      });
    assert.ok([material.id, supplier.id, customer.id, bank.id]
      .every(id => Number.isInteger(id) && id > 0));

    // Cash, Bank and internal transfers are tabs of the same sidebar entry.
    assert.equal(await page.locator('#primaryNav a[href="#bank"]').count(),0);
    assert.equal(await page.locator('#primaryNav a[href="#moneyTransfers"]').count(),0);
    assert.equal(await page.locator('#primaryNav a[href="#cash"]').getAttribute("aria-current"),"page");
    await page.locator('nav[aria-label="Section views"] a[href="#cash"]').click();
    await page.locator(".page-title").getByText("Cash Accounts",{exact:true}).waitFor();
    assert.equal((await page.locator("#createButton").innerText()).trim(),"Add cash account");
    await page.locator('nav[aria-label="Section views"] a[href="#moneyTransfers"]').click();
    await page.locator(".page-title").getByText("Internal Transfers",{exact:true}).waitFor();
    assert.equal((await page.locator("#createButton").innerText()).trim(),"New transfer");
    // Legacy deep-link and the dashboard's hash still open the correct account view.
    await page.evaluate(()=>{location.hash="#bank";});
    await page.locator(".page-title").getByText("Bank Accounts",{exact:true}).waitFor();

    // Detail navigation retains the selected bank account in the destination Day Book.
    await detail(page, bankName);
    const accountBookFromDetail=page.waitForResponse(response=>{
      const url=new URL(response.url());
      return url.pathname==="/api/day-book" &&
        url.searchParams.get("moneyAccountId")===String(bank.id);
    });
    await page.locator("#accountDayBook").click();
    assert.equal((await accountBookFromDetail).status(),200);
    await page.waitForFunction(id=>
      document.querySelector("#dayBookAccount")?.value===String(id),bank.id);

    await open(page, "purchase", "Purchase Invoices");
    await page.locator("#createButton").click();
    await page.locator("#purchaseSupplier option").filter({ hasText: supplierName })
      .waitFor({ state: "attached" });
    await page.locator("#purchaseSupplier").selectOption(String(supplier.id));
    const siteValue = await page.locator("#purchaseSite option")
      .filter({ hasText: projectName }).last().getAttribute("value");
    await page.locator("#purchaseSite").selectOption(siteValue);
    await fill(page, { invoiceNumber, invoiceDate: date });
    await page.locator('#purchaseLines [name="lineMaterialId"]')
      .selectOption(String(material.id));
    assert.match(await page.locator('#purchaseLines [name="lineMaterialId"] option:checked').innerText(),new RegExp(material.unit));
    assert.match(await page.locator(".purchase-qty-label").innerText(),new RegExp(material.unit));
    await fill(page, { lineQuantity: 10, lineUnitPrice: 100 });
    await verifyNumberWheel(page, "lineQuantity");
    await verifyNumberWheel(page, "lineUnitPrice");
    await page.locator(".purchase-line-total").getByText(/1,000/).waitFor();
    assert.equal(await page.locator(".remove-purchase-line").isDisabled(),true);
    await page.locator("#addPurchaseLine").click();
    assert.equal(await page.locator(".purchase-line").count(),2);
    await page.locator('.purchase-line:nth-child(2) [name="lineMaterialId"]').selectOption(String(material.id));
    assert.equal(await page.locator("#purchaseDuplicateNote").isVisible(),true);
    assert.equal(await page.locator('#recordForm button[type="submit"]:not(#purchaseReceiveButton)').isDisabled(),true);
    assert.equal(await page.locator("#purchaseReceiveButton").isDisabled(),true);
    await page.locator(".remove-purchase-line").last().click();
    assert.equal(await page.locator("#purchaseDuplicateNote").isHidden(),true);
    assert.equal(await page.locator('#recordForm button[type="submit"]:not(#purchaseReceiveButton)').isEnabled(),true);
    assert.equal(await page.locator("#purchaseReceiveButton").isEnabled(),true);
    const desktop=await page.locator(".purchase-grid").evaluate(grid=>({columns:getComputedStyle(grid).gridTemplateColumns.split(" ").length,overflow:grid.scrollWidth>grid.clientWidth+1}));
    assert.equal(desktop.columns,5);assert.equal(desktop.overflow,false);
    await page.setViewportSize({width:390,height:844});
    const mobile=await page.locator(".purchase-grid").evaluate(grid=>({columns:getComputedStyle(grid).gridTemplateColumns.split(" ").length,overflow:grid.scrollWidth>grid.clientWidth+1}));
    assert.equal(mobile.columns,2);assert.equal(mobile.overflow,false);
    await page.setViewportSize({width:1366,height:900});
    assert.equal(await page.locator('#recordForm button[type="submit"]').first().innerText(),"Save Draft");
    assert.equal(await page.locator("#purchaseReceiveButton").innerText(),"Save & Receive");
    assert.equal(await page.locator(".purchase-stock-check").count(),0);
    // Closed optional notes must not swallow Enter on the final visible field.
    assert.equal(await page.locator("#recordFormFields details.optional-fields").getAttribute("open"),null);
    assert.equal(await page.locator("#recordForm").evaluate(form=>form.checkValidity()),true);
    // Enter traverses the grid; adding a line focuses its material, without posting.
    const rateField=page.locator('#purchaseLines [name="lineUnitPrice"]');
    await rateField.press("Enter");
    assert.equal(await page.locator("#addPurchaseLine").evaluate(el=>el===document.activeElement),true);
    await page.locator("#addPurchaseLine").press("Enter");
    assert.equal(await page.locator('#purchaseLines [name="lineMaterialId"]').last().evaluate(el=>el===document.activeElement),true);
    await page.locator(".remove-purchase-line").last().click();
    assert.equal(await rateField.count(),1);
    await rateField.press("Enter");
    await page.locator("#addPurchaseLine").press("ArrowDown");
    const draftButton=page.locator('#recordForm button[type="submit"]').first();
    assert.equal(await draftButton.evaluate(el=>el===document.activeElement),true);
    assert.equal(await page.locator("#recordDrawer").isVisible(),true);
    const draftPost=page.waitForResponse(response=>response.request().method()==="POST"&&
      new URL(response.url()).pathname==="/api/purchase-invoices");
    await draftButton.press("Enter");
    const draftResponse=await draftPost;
    assert.equal(draftResponse.status(),201);
    assert.equal(draftResponse.request().postDataJSON().receiveNow??false,false);
    const invoice=await draftResponse.json();
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    assert.equal(invoice.amount, 1000);
    assert.equal(invoice.status, "Draft");
    assert.equal(invoice.outstanding,null);
    const beforeReceiptStock=await request("/api/stock/balances",{siteId:site.id,materialId:material.id});
    assert.equal(beforeReceiptStock.items.length,0);
    assert.equal((await request("/api/purchase-invoices",{search:invoiceNumber,status:"Draft"})).total,1);
    assert.equal((await request("/api/purchase-invoices",{search:invoiceNumber,status:"Received"})).total,0);

    await detail(page, invoiceNumber);
    await page.locator("#editPurchaseDraft").click();
    await page.locator("#purchaseNumber").waitFor();
    assert.equal(await page.locator("#purchaseNumber").inputValue(),invoiceNumber);
    assert.equal(await page.locator('#purchaseLines [name="lineQuantity"]').inputValue(),"10");
    assert.equal(await page.locator("#purchaseNotes").isVisible(),false,"Blank notes should not crowd the invoice");
    assert.match(await page.locator('label[for="purchaseNotes"]').textContent(),/optional/i);
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await page.locator("#purchaseNotes").fill("Verified edited draft");
    const editing=page.waitForResponse(response=>response.request().method()==="PUT"&&new URL(response.url()).pathname===`/api/purchase-invoices/${invoice.id}`);
    await page.locator('#recordForm button[type="submit"]:not(#purchaseReceiveButton)').click();
    assert.equal((await editing).status(),200);
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    const edited=await request(`/api/purchase-invoices/${invoice.id}`);
    assert.equal(edited.notes,"Verified edited draft");
    assert.equal(edited.amount,1000);
    assert.equal(edited.outstanding,null);
    assert.equal((await request("/api/stock/balances",{siteId:site.id,materialId:material.id})).items.length,0);
    await detail(page, invoiceNumber);
    page.once("dialog", dialog => dialog.accept());
    const receiving = page.waitForResponse(response =>
      response.request().method() === "POST" &&
      new URL(response.url()).pathname ===
        `/api/purchase-invoices/${invoice.id}/receive`);
    await page.locator("#receiveInvoice").click();
    assert.equal((await receiving).status(), 201);
    assert.equal((await request("/api/purchase-invoices",{search:invoiceNumber,status:"Received"})).total,1);
    assert.equal((await request("/api/purchase-invoices",{search:invoiceNumber,status:"Draft"})).total,0);
    await page.locator("#detailModal").waitFor({ state: "hidden" });
    const received = await request(`/api/purchase-invoices/${invoice.id}`);
    assert.equal(received.status, "Received");
    assert.equal(received.outstanding, 1000);

    // Cancel a separate unposted draft and retain its register history.
    const cancelNumber="VOID-PUR-"+runId;
    const cancelResponse=await post("/api/purchase-invoices",{
      supplierId:supplier.id,siteId:site.id,invoiceNumber:cancelNumber,invoiceDate:date,
      lines:[{materialId:material.id,quantity:5,unitPrice:100}]
    });
    assert.equal(cancelResponse.status(),201);
    const cancelDraft=await cancelResponse.json();
    await page.locator("#tableSearch").fill(cancelNumber);
    await detail(page,cancelNumber);
    await page.locator("#cancelPurchaseDraft").click();
    await page.locator("#purchaseCancelReason").fill("Incorrect supplier document");
    const cancellation=page.waitForResponse(response=>response.request().method()==="POST"&&new URL(response.url()).pathname===`/api/purchase-invoices/${cancelDraft.id}/cancel`);
    await page.locator("#confirmPurchaseCancel").click();
    assert.equal((await cancellation).status(),200);
    await page.locator("#detailModal").waitFor({state:"hidden"});
    const cancelled=await request(`/api/purchase-invoices/${cancelDraft.id}`);
    assert.equal(cancelled.status,"Cancelled");
    assert.equal(cancelled.outstanding,null);
    assert.equal(cancelled.cancellationReason,"Incorrect supplier document");
    await detail(page,cancelNumber);
    assert.equal(await page.locator("#receiveInvoice").count(),0);
    assert.equal(await page.locator("#editPurchaseDraft").count(),0);
    assert.match(await page.locator("#purchaseCancellationHistory").innerText(),/Incorrect supplier document/);
    await page.locator('#detailModal button[data-bs-dismiss="modal"]').first().click();
    await page.locator("#detailModal").waitFor({state:"hidden"});
    await page.locator("#tableSearch").fill("");

    // Purchase history drill-down searches the original supplier invoice register.
    await open(page, "purchaseHistory", "Purchase History");
    await page.locator("#tableSearch").fill(invoiceNumber);
    await detail(page, invoiceNumber);
    await page.locator("#findSourceInvoice").click();
    await page.locator(".page-title").getByText("Purchase Invoices", { exact: true }).waitFor();
    assert.equal(await page.locator("#tableSearch").inputValue(), invoiceNumber);
    await page.locator("#results tbody tr").filter({ hasText: invoiceNumber }).first().waitFor();

    const stock = await request("/api/stock/balances", {
      siteId: site.id, materialId: material.id
    });
    assert.equal(stock.items.find(row => row.materialId === material.id).quantity, 10);

    // Existing valuation API filters and reorder status are visible in the browser.
    await open(page, "valuation", "Location Stock");
    await page.locator("#stockSite option").filter({ hasText: "Finance Site" }).waitFor({ state: "attached" });
    await page.locator("#stockSite").selectOption(String(site.id));
    await page.locator("#stockMaterial option").filter({ hasText: materialName }).waitFor({ state: "attached" });
    await page.locator("#stockMaterial").selectOption(String(material.id));
    await page.locator("#results tbody tr").filter({ hasText: materialName }).waitFor();
    await page.locator("#results").getByText("Visible stock value (this page):", { exact: false }).waitFor();

    // P1 stock UI: show the book/physical/remaining quantities without posting.
    await open(page, "adjustment", "Stock Adjustment");
    await page.locator("#createButton").click();
    await page.locator("#field_siteId").selectOption(String(site.id));
    await page.locator("#field_materialId").selectOption(String(material.id));
    await page.locator("#stockAvailable").getByText("Available stock: 10 " + material.unit).waitFor();
    await page.locator('#recordForm [name="physicalQuantity"]').fill("8.125");
    await verifyNumberWheel(page, "physicalQuantity");
    await page.locator("#stockAvailable").getByText(/Difference: -1\.875/).waitFor();
    await page.setViewportSize({width:390,height:844});
    assert.equal(await page.locator("#recordDrawer .drawer-body").evaluate(el=>el.scrollWidth<=el.clientWidth+1),true,"Stock adjustment form must fit mobile");
    await page.setViewportSize({width:1366,height:900});
    await page.locator("#addAdjustmentLine").click();
    assert.equal(await page.locator(".adjustment-line").count(),2);
    await page.locator(".adjustment-material").last().selectOption(String(material.id));
    await page.locator("#adjustmentMessage").getByText("Each material may appear only once.").waitFor();
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),true);
    await page.locator(".adjustment-line .invoice-line-remove").last().click();
    assert.equal(await page.locator(".adjustment-line").count(),1);
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state:"hidden" });

    await open(page, "siteIssues", "Site Material Issues");
    await page.locator("#createButton").click();
    await page.locator("#field_siteId").selectOption(String(site.id));
    await page.locator("#field_materialId").selectOption(String(material.id));
    await page.locator("#stockAvailable").getByText("Available stock: 10 " + material.unit).waitFor();
    await page.locator('#recordForm [name="quantity"]').fill("2.125");
    await verifyNumberWheel(page, "quantity");
    await page.locator("#stockAvailable").getByText(/Remaining: 7\.875/).waitFor();
    await page.setViewportSize({width:390,height:844});
    assert.equal(await page.locator("#recordDrawer .drawer-body").evaluate(el=>el.scrollWidth<=el.clientWidth+1),true,"Material issue form must fit mobile");
    await page.setViewportSize({width:1366,height:900});
    await page.locator('#recordForm [name="quantity"]').fill("99");
    await page.locator("#stockAvailable").getByText(/Insufficient site stock/).waitFor();
    await page.locator("#addIssueLine").click();
    const secondIssue = page.locator(".issue-line").nth(1);
    await secondIssue.locator(".issue-material").selectOption(String(material.id));
    await page.locator("#issueLineMessage").getByText("Each material may appear only once.").waitFor();
    await secondIssue.locator(".issue-remove").click();
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),true);
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state:"hidden" });

    // Historical unallocated payment fixture: legacy correction flow remains available,
    // but the normal browser form now posts directly to the selected money account.
    const legacyPayment=await post("/api/purchase-payments",{
      purchaseInvoiceId:invoice.id,amount:200,paymentDate:date,
      reference:`FIN-PAY-${runId}`,method:"BankTransfer"
    });
    assert.equal(legacyPayment.status(),201);
    const payment=await legacyPayment.json();
    assert.equal(payment.amount,200);
    assert.equal(payment.moneyAccountId,null);

    // Record payment entry is also accessible from its own register.
    // Cancel this second draft; the amount already posted must remain unchanged.
    await open(page, "purchasePayments", "Purchase Payments");
    await page.locator("#createButton").click();
    await page.locator('#returnSourceInvoice option[value="' + invoice.id + '"]')
      .waitFor({ state: "attached" });
    await page.locator("#returnSourceInvoice").selectOption(String(invoice.id));
    assert.equal(await page.locator("#returnSourceNext").count(),0);
    await page.locator("#paymentAmount").waitFor({ state: "visible" });
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(invoice.id));
    // Selecting a source is not a dirty payment draft. Do not leave a dialog listener armed.
    await page.locator('#recordDrawer [data-bs-dismiss="offcanvas"]').last().click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });

    assert.equal((await request("/api/purchase-payments",{search:invoiceNumber,status:"Unallocated"})).total,1);
    assert.equal((await request("/api/purchase-payments",{search:invoiceNumber,status:"Funded"})).total,0);
    await page.locator("#statusFilter").selectOption("Unallocated");
    await page.locator("#results tbody tr").filter({hasText:invoiceNumber}).getByText("Account pending",{exact:true}).waitFor();
    await page.locator("#resetFilters").click();
    await page.waitForFunction(()=>document.querySelector("#statusFilter")?.value==="");
    const payable = await request("/api/supplier-outstanding", {
      search: supplierName
    });
    assert.equal(payable.items.find(row => row.supplierId === supplier.id).outstanding, 800);
    const accountBeforeFunding = await request(`/api/money-accounts/${bank.id}`);
    assert.equal(accountBeforeFunding.balance, 500);

    // Keep the main account untouched while testing stale funding balances.
    const pendingFunding = await createMaster(page, "bank", "Bank Accounts",
      "/api/money-accounts", {
        code: `FIN-STAGED-${runId}`, name: `Staged Funding ${runId}`,
        bankName: "Test Bank", openingDate: date, openingBalance: 200
      });
    const holding = await createMaster(page, "bank", "Bank Accounts",
      "/api/money-accounts", {
        code: `FIN-HOLD-${runId}`, name: `Correction Holding ${runId}`,
        bankName: "Test Bank", openingDate: date, openingBalance: 0
      });

    await open(page, "moneyTransfers", "Internal Transfers");
    await page.locator("#createButton").click();
    await page.locator("#transferSource").selectOption(String(bank.id));
    assert.equal(await page.locator("#transferSourceNext").count(),0);
    await page.locator("#transferDestination").waitFor({ state: "visible" });
    assert.equal(await page.locator('#recordForm [name="fromAccountId"]').inputValue(), String(bank.id));
    await page.locator("#transferReference").fill("UNSAVED-" + runId);
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });

    // The one-step transfer form must post both balances, and the account detail
    // action must reuse that same form with the source already selected.
    await page.locator("#createButton").click();
    await page.locator("#transferSource").selectOption(String(pendingFunding.id));
    assert.equal(await page.locator('#transferDestination option[value="'+pendingFunding.id+'"]').count(),0);
    await page.locator("#transferDestination").selectOption(String(holding.id));
    await fill(page,{reference:"DIRECT-XFER-"+runId,transferDate:"2000-01-01",amount:10});
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),true);
    await fill(page,{transferDate:date,amount:201});
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),true);
    await fill(page,{amount:10});
    const directTransfer=await submit(page,"/api/money-transfers");
    assert.equal(directTransfer.fromAccountId,pendingFunding.id);
    assert.equal(directTransfer.toAccountId,holding.id);
    assert.equal((await request("/api/money-accounts/"+pendingFunding.id)).balance,190);
    assert.equal((await request("/api/money-accounts/"+holding.id)).balance,10);
    await open(page,"bank","Bank Accounts");
    await detail(page,holding.name);
    await nextAction(page,"transferAccount");
    assert.equal(await page.locator("#transferSource").inputValue(),String(holding.id));
    await page.locator("#transferDestination").selectOption(String(pendingFunding.id));
    await fill(page,{reference:"DIRECT-XFER-BACK-"+runId,transferDate:date,amount:10});
    await submit(page,"/api/money-transfers");
    assert.equal((await request("/api/money-accounts/"+pendingFunding.id)).balance,200);
    assert.equal((await request("/api/money-accounts/"+holding.id)).balance,0);

    await open(page, "purchasePayments", "Purchase Payments");
    await detail(page, invoiceNumber);
    // Cancelled correction must not hijack the next funding operation.
    await nextAction(page, "reverseSupplierPayment");
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    await detail(page, invoiceNumber);
    await nextAction(page, "allocateSupplierPayment");
    const accountValue = await page.locator('#recordForm [name="moneyAccountId"] option')
      .filter({ hasText: bankName }).getAttribute("value");
    const stagedValue = await page.locator('#recordForm [name="moneyAccountId"] option')
      .filter({ hasText: pendingFunding.name }).getAttribute("value");
    await page.locator('#recordForm [name="moneyAccountId"]')
      .selectOption(stagedValue);

    // Another posting depletes the account after the form loaded.
    assert.equal((await post("/api/money-transfers", {
      fromAccountId: pendingFunding.id, toAccountId: holding.id,
      amount: 150, reference: `FUND-HOLD-${runId}`, transferDate: date
    })).status(), 201);
    assert.equal((await request(`/api/money-accounts/${pendingFunding.id}`)).balance, 50);

    const rejectedFunding = page.waitForResponse(response =>
      response.request().method() === "POST" &&
      new URL(response.url()).pathname === "/api/supplier-payment-allocations");
    await page.locator('#recordForm button[type="submit"]').click();
    assert.equal((await rejectedFunding).status(), 409);
    await page.locator("#recordFormError")
      .getByText("Insufficient available cash/bank balance.").waitFor();
    assert.equal((await request("/api/supplier-payment-allocations", {
      purchasePaymentId: payment.id
    })).total, 0);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 500);
    assert.equal((await request(`/api/money-accounts/${pendingFunding.id}`)).balance, 50);

    // Retry the same form with an account that still has enough funds.
    await page.locator('#recordForm [name="moneyAccountId"]')
      .selectOption(accountValue);
    const allocation = await submit(page, "/api/supplier-payment-allocations");
    assert.equal(allocation.purchasePaymentId, payment.id);
    assert.equal((await request("/api/purchase-payments",{search:invoiceNumber,status:"Funded"})).total,1);
    const afterFunding = await request(`/api/money-accounts/${bank.id}`);
    assert.equal(afterFunding.balance, 300);

    await open(page, "sales", "Sales Invoices / RA Bills");
    await page.locator("#createButton").click();
    await page.locator("#raProject").selectOption({ label: projectName });
    await fill(page, {
      billNumber, billDate: date,
      workDescription: "Foundation work", workUnit: "Sqm",
      workQuantity: 5, workRate: 300
    });
    assert.equal(await page.locator("#raPeriodDetails").evaluate(el=>el.open),false);
    assert.equal(await page.locator("#raPeriodStart").inputValue(),date);
    assert.equal(await page.locator("#raPeriodEnd").inputValue(),date);
    await verifyNumberWheel(page, "workQuantity");
    await verifyNumberWheel(page, "workRate");
    const raLayout=await page.locator(".ra-grid").evaluate(grid=>({columns:getComputedStyle(grid).gridTemplateColumns.split(" ").length,overflow:grid.scrollWidth>grid.clientWidth+1}));
    assert.equal(raLayout.columns,6);assert.equal(raLayout.overflow,false);
    await page.setViewportSize({width:390,height:844});
    const raMobile=await page.locator(".ra-grid").evaluate(grid=>({columns:getComputedStyle(grid).gridTemplateColumns.split(" ").length,overflow:grid.scrollWidth>grid.clientWidth+1}));
    assert.equal(raMobile.columns,3);assert.equal(raMobile.overflow,false);
    await page.setViewportSize({width:1366,height:900});
    await page.locator(".ra-line-total").getByText(/1,500/).waitFor();
    const bill = await submit(page, "/api/ra-bills");
    assert.equal(bill.status, "Draft");
    assert.equal(bill.amount, 1500);

    await detail(page, billNumber);
    await nextAction(page, "issueRaBill");
    assert.equal(await page.locator("#raIssueCustomer").getAttribute("type"), "hidden");
    await page.locator("#recordForm").getByText(customerName, {exact:false}).first().waitFor();
    assert.equal(await page.locator("#raIssueCustomer").inputValue(), String(customer.id),
      "RA bill must preselect the linked project client");
    await page.locator('[name="measurementVerified"]').check();
    const issueResponse = page.waitForResponse(response =>
      response.request().method() === "POST" &&
      new URL(response.url()).pathname === `/api/ra-bills/${bill.id}/issue`);
    await page.locator('#recordForm button[type="submit"]').click();
    assert.equal((await issueResponse).status(), 201);
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    const issued = await request(`/api/ra-bills/${bill.id}`);
    assert.equal(issued.status, "Issued");
    assert.equal(issued.customerId, customer.id);
    assert.equal(issued.openAmount, 1500);

    // Sales history uses the existing RA bill register to find the source.
    await open(page, "salesHistory", "Sales History");
    await detail(page, billNumber);
    await page.locator("#findSourceInvoice").click();
    await page.locator(".page-title").getByText("Sales Invoices / RA Bills", { exact: true }).waitFor();
    assert.equal(await page.locator("#tableSearch").inputValue(), billNumber);
    await page.locator("#results tbody tr").filter({ hasText: billNumber }).first().waitFor();

    await open(page, "customerReceipts", "Customer Receipts");
    await page.locator("#createButton").click();
    await page.locator("#receiptSourceCustomer").selectOption(String(customer.id));
    await page.locator("#returnSourceInvoice").selectOption(String(bill.id));
    assert.equal(await page.locator("#returnSourceNext").count(),0);
    await page.locator('#recordForm [name="raBillId"]').waitFor({ state: "attached" });
    assert.equal(await page.locator("#receiptSourceCustomer").inputValue(),String(customer.id));
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(bill.id));
    const receiptAccount = await page.locator('#recordForm [name="moneyAccountId"] option')
      .filter({ hasText: bankName }).getAttribute("value");
    await page.locator('#recordForm [name="moneyAccountId"]')
      .selectOption(receiptAccount);
    await fill(page, {
      reference: `FIN-RCPT-${runId}`, receiptDate: date,
      amount: 400
    });
    // Changing source cannot silently discard a filled receipt.
    page.once("dialog", dialog=>dialog.dismiss());
    await page.locator("#receiptSourceCustomer").selectOption("");
    assert.equal(await page.locator("#receiptSourceCustomer").inputValue(),String(customer.id));
    assert.equal(await page.locator('#recordForm [name="amount"]').inputValue(),"400");
    const receipt = await submit(page, "/api/customer-receipts");
    assert.equal(receipt.amount, 400);

    const afterReceipt = await request(`/api/ra-bills/${bill.id}`);
    assert.equal(afterReceipt.openAmount, 1100);
    const bankBalance = await request(`/api/money-accounts/${bank.id}`);
    assert.equal(bankBalance.balance, 700);

    await open(page, "outstanding", "Outstanding Report");
    await page.locator("#outstandingType").selectOption("Customer");
    await page.locator("#tableSearch").fill(customerName);
    await page.locator("#results tbody tr").filter({ hasText: customerName }).waitFor();
    const customers = await request("/api/outstanding-report", {
      type: "Customer", search: customerName
    });
    assert.equal(customers.items.find(row => row.partyId === customer.id).outstanding, 1100);

    await page.locator("#outstandingType").selectOption("Supplier");
    await page.locator("#tableSearch").fill(supplierName);
    await page.locator("#results tbody tr").filter({ hasText: supplierName }).waitFor();
    const suppliers = await request("/api/outstanding-report", {
      type: "Supplier", search: supplierName
    });
    assert.equal(suppliers.items.find(row => row.partyId === supplier.id).outstanding, 800);

    const ledger = await request("/api/customer-ledger", { customerId: customer.id });
    assert.equal(ledger.items.at(-1).balance, 1100);
    const supplierLedger = await request("/api/supplier-ledger", { supplierId: supplier.id });
    assert.equal(supplierLedger.items.at(-1).balance, 800);
    const dayBook = await request("/api/day-book", { moneyAccountId: bank.id });
    assert.equal(dayBook.items.reduce((sum, row) => sum + row.debit, 0), 400);
    assert.equal(dayBook.items.reduce((sum, row) => sum + row.credit, 0), 200);


    // Verify rejected postings never alter previously reconciled balances.
    const paymentFields = {
      purchaseInvoiceId: invoice.id, amount: 200, paymentDate: date,
      reference: payment.reference, method: "BankTransfer"
    };
    assert.equal((await post("/api/purchase-payments", paymentFields)).status(), 409);
    assert.equal((await post("/api/purchase-payments", {
      ...paymentFields, reference: `OVERPAY-${runId}`, amount: 801
    })).status(), 409);
    assert.equal((await post("/api/supplier-payment-allocations", {
      purchasePaymentId: payment.id, moneyAccountId: bank.id
    })).status(), 409);
    assert.equal((await post("/api/customer-receipts", {
      raBillId: bill.id, moneyAccountId: bank.id, receiptDate: date,
      reference: `OVER-RECEIPT-${runId}`, amount: 1101
    })).status(), 409);

    const reversalUrl = `/api/customer-receipt-reversals/receipt/${receipt.id}`;
    const correction = { reversalDate: date, reason: "Duplicate receipt recorded" };
    assert.equal((await post(reversalUrl, correction, null)).status(), 401);

    const accountantPassword = "StrongFinanceTestPassword#42";
    const accountantEmail = `fin-${runId.toLowerCase()}@srconstruction.test`;
    const staff = await post("/api/users", {
      email: accountantEmail, fullName: "Finance Test Accountant",
      password: accountantPassword, role: "Accountant"
    });
    assert.equal(staff.status(), 201);
    assert.ok(Number.isInteger((await staff.json()).id));
    const loginAccountant = await post("/api/auth/login", {
      email: accountantEmail, password: accountantPassword
    }, null);
    assert.equal(loginAccountant.status(), 200);
    const accountantToken = (await loginAccountant.json()).accessToken;
    assert.equal((await post(reversalUrl, correction, accountantToken)).status(), 403);

    // The simplified workspace does not expose tax UI to accountants.
    const accountantPage = await browser.newPage({ viewport: { width: 1280, height: 800 } });
    const accountantErrors = [];
    accountantPage.on("pageerror", error => accountantErrors.push(error.message));
    try {
      await legacyBillingFixture(accountantPage);
      await accountantPage.goto(browserUrl, { waitUntil: "domcontentloaded" });
      await accountantPage.locator("#loginEmail").fill(accountantEmail);
      await accountantPage.locator("#loginPassword").fill(accountantPassword);
      await accountantPage.locator("#loginButton").click();
      await accountantPage.locator("#appShell").waitFor({ state: "visible" });
      assert.equal(await accountantPage.locator('a[href="#taxRegister"]').count(), 0);
      await accountantPage.evaluate(() => { location.hash = "#taxRegister"; });
      await accountantPage.waitForFunction(() => location.hash === "#cash");
      await accountantPage.locator(".page-title").getByText("Cash Accounts").waitFor();
      assert.equal(await accountantPage.locator("#taxForm").count(), 0);
      assert.equal((await accountantPage.locator("#createButton").innerText()).trim(),"Add cash account");
      await accountantPage.locator('nav[aria-label="Section views"] a[href="#bank"]').click();
      await accountantPage.locator(".page-title").getByText("Bank Accounts",{exact:true}).waitFor();
      assert.equal((await accountantPage.locator("#createButton").innerText()).trim(),"Add bank account");
      await open(accountantPage,"purchase","Purchase Invoices");
      await accountantPage.locator("#createButton").click();
      await accountantPage.locator("#purchaseSupplier").waitFor();
      assert.equal(await accountantPage.locator("#purchaseReceiveButton").count(),0);
      assert.equal(await accountantPage.locator('#recordForm button[type="submit"]').innerText(),"Save Draft");
      await accountantPage.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
      await accountantPage.locator("#recordDrawer").waitFor({state:"hidden"});
      await navigate(accountantPage,"materialTransfers");
      await accountantPage.locator(".page-title").getByText("Material Transfers",{exact:true}).waitFor();
      assert.equal(await accountantPage.locator("#createButton").count(),0);
      await accountantPage.locator('[data-transfer-view="Pending"]').click();
      assert.equal(await accountantPage.locator('[data-transfer-view="Pending"]').getAttribute("aria-pressed"),"true");
      // Exercise the same deployed frontend with only the optional flag changed.
      await accountantPage.route("**/assets/data.js*", async route => {
        const response = await route.fetch();
        const source = await response.text();
        assert.ok(source.includes("const taxEnabled = false;"));
        await route.fulfill({ response, body: source.replace("const taxEnabled = false;", "const taxEnabled = true;").replace("const billingEnabled = false;", "const billingEnabled = true;") });
      });
      await accountantPage.goto(browserUrl, { waitUntil: "domcontentloaded" });
      await accountantPage.locator("#loginEmail").fill(accountantEmail);
      await accountantPage.locator("#loginPassword").fill(accountantPassword);
      await accountantPage.locator("#loginButton").click();
      await accountantPage.locator("#appShell").waitFor({ state: "visible" });
      assert.equal(await accountantPage.locator('#primaryNav a[href="#taxRegister"]').count(), 1);
      await navigate(accountantPage, "purchase");
      await detail(accountantPage, invoiceNumber);
      await accountantPage.locator("#reviewInvoiceTax").click();
      await accountantPage.locator(".page-title").getByText("GST / TDS Tax Register").waitFor();
      await accountantPage.locator("#taxForm").waitFor({ state: "visible" });
      await accountantPage.waitForFunction(id => document.querySelector("#taxInvoice")?.value === String(id), invoice.id);
      assert.equal(await accountantPage.locator("#taxPost").count(), 0);
      assert.deepEqual(accountantErrors, []);
    } finally {
      await accountantPage.close();
    }

    const transfer = (fromAccountId, toAccountId, reference) =>
      post("/api/money-transfers", {
        fromAccountId, toAccountId, amount: 400,
        reference, transferDate: date
      });

    assert.equal((await transfer(bank.id, holding.id, `HOLD-${runId}`)).status(), 201);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 300);

    // First reversal is blocked because original account has only 300 of 400.
    await open(page, "customerReceipts", "Customer Receipts");
    await detail(page, receipt.reference);
    await nextAction(page, "reverseReceipt");
    await fill(page, correction);
    await page.locator('#recordForm [name="confirmed"]').check();
    const declined = page.waitForResponse(response =>
      response.request().method() === "POST" &&
      new URL(response.url()).pathname === reversalUrl);
    await page.locator('#recordForm button[type="submit"]').click();
    assert.equal((await declined).status(), 409);
    await page.locator("#recordFormError")
      .getByText("Insufficient account balance to reverse this receipt.").waitFor();
    assert.equal((await request(`/api/customer-receipts/${receipt.id}`)).isReversed, false);
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });

    assert.equal((await transfer(holding.id, bank.id, `RESTORE-${runId}`)).status(), 201);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 700);

    // Correct once through Bootstrap UI; original receipt stays in history.
    await detail(page, receipt.reference);
    await nextAction(page, "reverseReceipt");
    await fill(page, correction);
    await page.locator('#recordForm [name="confirmed"]').check();
    const reversed = await submit(page, reversalUrl);
    assert.ok(Number.isInteger(reversed.id) && reversed.id > 0);
    assert.equal(reversed.customerReceiptId, receipt.id);
    assert.equal(reversed.amount, 400);
    assert.equal((await post(reversalUrl, correction)).status(), 409);

    const correctedReceipt = await request(`/api/customer-receipts/${receipt.id}`);
    assert.equal(correctedReceipt.isReversed, true);
    assert.equal(correctedReceipt.reversalReason, correction.reason);
    assert.equal((await request(`/api/ra-bills/${bill.id}`)).openAmount, 1500);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 300);

    const correctedLedger = await request("/api/customer-ledger", { customerId: customer.id });
    assert.equal(correctedLedger.items.at(-1).type, "Receipt Reversal");
    assert.equal(correctedLedger.items.at(-1).balance, 1500);
    const correctedOutstanding = await request("/api/outstanding-report", {
      type: "Customer", search: customerName
    });
    assert.equal(correctedOutstanding.items.find(row =>
      row.partyId === customer.id).outstanding, 1500);
    assert.equal((await request("/api/supplier-outstanding", {
      search: supplierName
    })).items.find(row => row.supplierId === supplier.id).outstanding, 800);
    const correctedDayBook = await request("/api/day-book", { moneyAccountId: bank.id });
    assert.equal(correctedDayBook.items.reduce((sum, row) =>
      sum + row.debit - row.credit, 0), -200);
    assert.equal(correctedDayBook.items.filter(row =>
      row.type === "Receipt Reversal").length, 1);
    await detail(page, receipt.reference);
    assert.equal(await page.locator("#reverseReceipt").count(), 0);
    await page.locator('#detailModal [data-bs-dismiss="modal"]').first().click();

    // Parallel posting must persist exactly one transaction at the available balance.
    const paymentAttempts = await Promise.all([
      post("/api/purchase-payments", {
        ...paymentFields, reference: `PAR-PAY-A-${runId}`, amount: 500
      }),
      post("/api/purchase-payments", {
        ...paymentFields, reference: `PAR-PAY-B-${runId}`, amount: 500
      })
    ]);
    assert.deepEqual(paymentAttempts.map(r => r.status()).sort((a, b) => a - b),
      [201, 409]);
    const concurrentPayment = await paymentAttempts.find(r => r.status() === 201).json();
    assert.ok(Number.isInteger(concurrentPayment.id) && concurrentPayment.id > 0);
    assert.equal((await request(`/api/purchase-invoices/${invoice.id}`)).outstanding, 300);
    assert.equal((await request("/api/purchase-payments", {
      purchaseInvoiceId: invoice.id
    })).total, 2);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 300);

    const receiptFields = {
      raBillId: bill.id, moneyAccountId: bank.id, receiptDate: date, amount: 900
    };
    const receiptAttempts = await Promise.all([
      post("/api/customer-receipts", {
        ...receiptFields, reference: `PAR-RCPT-A-${runId}`
      }),
      post("/api/customer-receipts", {
        ...receiptFields, reference: `PAR-RCPT-B-${runId}`
      })
    ]);
    assert.deepEqual(receiptAttempts.map(r => r.status()).sort((a, b) => a - b),
      [201, 409]);
    assert.equal((await request(`/api/ra-bills/${bill.id}`)).openAmount, 600);
    assert.equal((await request("/api/customer-receipts", {
      raBillId: bill.id
    })).total, 2);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 1200);

    const allocationAttempts = await Promise.all([
      post("/api/supplier-payment-allocations", {
        purchasePaymentId: concurrentPayment.id, moneyAccountId: bank.id
      }),
      post("/api/supplier-payment-allocations", {
        purchasePaymentId: concurrentPayment.id, moneyAccountId: bank.id
      })
    ]);
    assert.deepEqual(allocationAttempts.map(r => r.status()).sort((a, b) => a - b),
      [201, 409]);
    assert.equal((await request("/api/supplier-payment-allocations", {
      purchasePaymentId: concurrentPayment.id
    })).total, 1);
    assert.equal((await request(`/api/money-accounts/${bank.id}`)).balance, 700);
    assert.equal((await request("/api/customer-ledger", {
      customerId: customer.id
    })).items.at(-1).balance, 600);
    assert.equal((await request("/api/supplier-outstanding", {
      search: supplierName
    })).items.find(row => row.supplierId === supplier.id).outstanding, 300);


    // Correct a funded payment through the Bootstrap UI.
    const supplierCorrectionUrl = "/api/supplier-payment-reversals/payment/" + payment.id;
    const supplierCorrection = {
      reversalDate: date, reason: "Incorrect funded payment",
      fundsRestoredConfirmed: true
    };
    assert.equal((await post(supplierCorrectionUrl, supplierCorrection, accountantToken)).status(), 403);
    assert.equal((await post(supplierCorrectionUrl, {
      ...supplierCorrection, fundsRestoredConfirmed: false
    })).status(), 409);

    await open(page, "purchasePayments", "Purchase Payments");
    const paymentNumber = "PAY-" + String(payment.id).padStart(6, "0");
    await detail(page, paymentNumber);
    await nextAction(page, "reverseSupplierPayment");
    await fill(page, { reversalDate: date, reason: supplierCorrection.reason });
    await page.locator('#recordForm [name="fundsRestoredConfirmed"]').check();
    await page.locator('#recordForm [name="confirmed"]').check();
    const supplierReversal = await submit(page, supplierCorrectionUrl);
    assert.equal(supplierReversal.amount, 200);
    assert.equal(supplierReversal.purchasePaymentId, payment.id);
    assert.equal((await post(supplierCorrectionUrl, supplierCorrection)).status(), 409);

    assert.equal((await request("/api/purchase-invoices/" + invoice.id)).outstanding, 500);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
    const supplierAfterCorrection = await request("/api/supplier-outstanding", {
      search: supplierName
    });
    assert.equal(supplierAfterCorrection.items.find(row =>
      row.supplierId === supplier.id).outstanding, 500);
    const supplierStatement = await request("/api/supplier-ledger", {
      supplierId: supplier.id
    });
    assert.equal(supplierStatement.items.at(-1).type, "Supplier Payment Reversal");
    assert.equal(supplierStatement.items.at(-1).balance, 500);
    const supplierDayBook = await request("/api/day-book", {
      moneyAccountId: bank.id
    });
    assert.equal(supplierDayBook.items.filter(row =>
      row.type === "Supplier Payment Reversal").length, 1);
    assert.equal(supplierDayBook.items.reduce((sum, row) =>
      sum + row.debit - row.credit, 0), 400);

    // A concurrent unallocated reversal must be posted only once.
    const unallocatedPaymentResponse = await post("/api/purchase-payments", {
      ...paymentFields, amount: 100, reference: "UNFUNDED-" + runId
    });
    assert.equal(unallocatedPaymentResponse.status(), 201);
    const unallocatedPayment = await unallocatedPaymentResponse.json();
    const unallocatedUrl = "/api/supplier-payment-reversals/payment/" +
      unallocatedPayment.id;
    const unallocatedAttempts = await Promise.all([
      post(unallocatedUrl, { reversalDate: date, reason: "Unfunded correction" }),
      post(unallocatedUrl, { reversalDate: date, reason: "Unfunded correction" })
    ]);
    assert.deepEqual(unallocatedAttempts.map(x => x.status()).sort((a, b) => a - b),
      [201, 409]);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
    assert.equal((await request("/api/purchase-invoices/" + invoice.id)).outstanding, 500);
    const reconciled = await request("/api/outstanding-report", {
      type: "Supplier", search: supplierName
    });
    assert.equal(reconciled.items.find(x => x.partyId === supplier.id).outstanding, 500);


    // Default release hides bank reconciliation and its direct invoice/account route.
    assert.equal(await page.locator('a[href="#bankReconciliation"]').count(),0);
    await page.evaluate(() => { location.hash = "#bankReconciliation"; });
    await page.waitForFunction(() => location.hash === "#bank");
    await page.locator(".page-title").getByText("Bank Accounts").waitFor();
    await detail(page, bankName);
    assert.equal(await page.locator("#reconcileBank").count(),0);
    await page.locator("#detailModal .btn-close").click();
    assert.equal(await page.evaluate(() => typeof window.SR_BANK_RECONCILIATION),"undefined");
    // A hidden bookmark landing on the same page must not discard an open form.
    await page.locator("#createButton").click();
    await page.locator("#accountName").fill("UNSAVED-BANK-" + runId);
    await page.evaluate(() => { location.hash = "#bankReconciliation"; });
    await page.waitForFunction(() => location.hash === "#bank");
    assert.equal(await page.locator("#accountName").inputValue(),"UNSAVED-BANK-" + runId);
    assert.equal(await page.locator("#recordDrawer").isVisible(),true);
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer button[data-bs-dismiss="offcanvas"]').first().click();
    await page.locator("#recordDrawer").waitFor({ state:"hidden" });

    // Retain the entire reconciliation browser regression in an enabled client.
    const reconPage = await browser.newPage({ viewport: { width: 1366, height: 900 } });
    reconPage.on("pageerror", error => pageErrors.push(error.message));
    try {
      await reconPage.route("**/assets/data.js*", async route => {
        const response = await route.fetch();
        const source = await response.text();
        assert.ok(source.includes("const bankReconciliationEnabled = false;"));
        await route.fulfill({ response, body: source.replace("const bankReconciliationEnabled = false;", "const bankReconciliationEnabled = true;").replace("const billingEnabled = false;", "const billingEnabled = true;") });
      });
      await reconPage.goto(browserUrl, { waitUntil: "domcontentloaded" });
      await reconPage.locator("#loginEmail").fill(email);
      await reconPage.locator("#loginPassword").fill(password);
      await reconPage.locator("#loginButton").click();
      await reconPage.locator("#appShell").waitFor({ state:"visible" });
      // Reconcile a real bank statement line against the funded supplier correction.
      await navigate(reconPage, "bankReconciliation");
      await reconPage.locator("#reconBank option").filter({ hasText: bankName })
        .waitFor({ state: "attached" });
      await reconPage.locator("#reconBank").selectOption(String(bank.id));
      await reconPage.locator("#reconAdd").click();
      await reconPage.locator('#reconEntryForm [name="transactionDate"]').fill(date);
      await reconPage.locator('#reconEntryForm [name="direction"]').selectOption("In");
      await reconPage.locator('#reconEntryForm [name="reference"]').fill("FIN-BANK-UTR-" + runId);
      await reconPage.locator('#reconEntryForm [name="amount"]').fill("200");
      const statementSaved = reconPage.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname === "/api/bank-statement-entries");
      await reconPage.locator('#reconEntryForm [type="submit"]').click();
      assert.equal((await statementSaved).status(), 201);
      const statementRows = await request("/api/bank-statement-entries", {
        bankAccountId: bank.id
      });
      assert.equal(statementRows.total, 1);
      const statementEntry = statementRows.items[0];
  
      await reconPage.locator("#reconResults tr")
        .filter({ hasText: "FIN-BANK-UTR-" + runId })
        .locator("[data-recon-match]").click();
      await reconPage.locator("#reconCandidates option").filter({
        hasText: "SupplierPaymentReversal"
      }).waitFor({ state: "attached" });
      await reconPage.locator("#reconCandidates")
        .selectOption("SupplierPaymentReversal:" + supplierReversal.id);
      const bankMatched = reconPage.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname ===
          "/api/bank-statement-entries/" + statementEntry.id + "/match");
      await reconPage.locator('#reconMatchForm [type="submit"]').click();
      assert.equal((await bankMatched).status(), 200);
  
      await reconPage.locator("#reconClose").click();
      await reconPage.locator('#reconClosingForm [name="closingDate"]').fill(date);
      await reconPage.locator('#reconClosingForm [name="closingBalance"]').fill("900");
      const closingSaved = reconPage.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname === "/api/bank-reconciliation/closings");
      await reconPage.locator('#reconClosingForm [type="submit"]').click();
      assert.equal((await closingSaved).status(), 201);
      const reconSummary = await request("/api/bank-reconciliation/summary", {
        bankAccountId: bank.id
      });
      assert.equal(reconSummary.bookBalance, 900);
      assert.equal(reconSummary.statementBalance, 900);
      assert.equal(reconSummary.difference, 0);
      assert.equal(reconSummary.matchedEntries, 1);
      assert.ok(reconSummary.unmatchedBookEntries > 0);
      assert.equal(reconSummary.isReconciled, false);
      assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
      assert.equal((await post(
        "/api/bank-statement-entries/" + statementEntry.id + "/match", {
          sourceKind: "SupplierPaymentReversal", sourceId: supplierReversal.id
        })).status(), 409);
  
      // Correct a mistaken match and keep its history, without moving money.
      const matchHistoryUrl = "/api/bank-statement-entries/" + statementEntry.id + "/audit";
      const unmatchUrl = "/api/bank-statement-entries/" + statementEntry.id + "/unmatch";
      assert.equal((await post(unmatchUrl, { reason: "Wrong bank reference" }, accountantToken))
        .status(), 403);
  
      await reconPage.locator("#reconResults tr")
        .filter({ hasText: "FIN-BANK-UTR-" + runId })
        .locator("[data-recon-unmatch]").click();
      await reconPage.locator('#reconUnmatchForm [name="reason"]')
        .fill("Correcting an incorrect book match");
      await reconPage.locator('#reconUnmatchForm [name="confirmed"]').check();
      const unmatchedResponse = reconPage.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname === unmatchUrl);
      await reconPage.locator('#reconUnmatchForm [type="submit"]').click();
      assert.equal((await unmatchedResponse).status(), 200);
  
      const afterUnmatch = await request(matchHistoryUrl);
      assert.equal(afterUnmatch.total, 2);
      assert.equal(afterUnmatch.items[0].action, "Unmatched");
      assert.equal(afterUnmatch.items[0].reason,
        "Correcting an incorrect book match");
      assert.equal(afterUnmatch.items[1].action, "Matched");
      assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
      assert.equal((await post(unmatchUrl, {
        reason: "Already unmatched"
      })).status(), 409);
  
      await reconPage.locator("#reconResults tr")
        .filter({ hasText: "FIN-BANK-UTR-" + runId })
        .locator("[data-recon-match]").click();
      await reconPage.locator("#reconCandidates option").filter({
        hasText: "SupplierPaymentReversal"
      }).waitFor({ state: "attached" });
      await reconPage.locator("#reconCandidates")
        .selectOption("SupplierPaymentReversal:" + supplierReversal.id);
      const rematchResponse = reconPage.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname ===
          "/api/bank-statement-entries/" + statementEntry.id + "/match");
      await reconPage.locator('#reconMatchForm [type="submit"]').click();
      assert.equal((await rematchResponse).status(), 200);
      assert.equal((await request(matchHistoryUrl)).total, 3);
  
      await reconPage.locator("#reconResults tr")
        .filter({ hasText: "FIN-BANK-UTR-" + runId })
        .locator("[data-recon-audit]").click();
      await reconPage.locator("#reconHistory").getByText(
        "Correcting an incorrect book match").waitFor();
  
      // Import a quoted CSV through the browser; duplicate files must be atomic.
      await reconPage.locator("#reconImport").click();
      const csv = "Date,Reference,Direction,Amount,Description\n" +
        date + ",BANK-CSV-" + runId +
        ',Out,25.50,"Service, bank charge"\n';
      await reconPage.locator('#reconImportForm [name="statementFile"]')
        .setInputFiles({
          name: "bank-statement.csv", mimeType: "text/csv",
          buffer: Buffer.from(csv)
        });
      const importResponse = reconPage.waitForResponse(response =>
        response.request().method() === "POST" &&
        new URL(response.url()).pathname === "/api/bank-statement-entries/import");
      await reconPage.locator('#reconImportForm [type="submit"]').click();
      assert.equal((await importResponse).status(), 201);
      assert.equal((await request("/api/bank-statement-entries", {
        bankAccountId: bank.id
      })).total, 2);
      const duplicateImport = await post("/api/bank-statement-entries/import", {
        bankAccountId: bank.id,
        entries: [
          {
            transactionDate: date, reference: "NEW-CSV-" + runId,
            direction: "In", amount: 50, description: "Should not persist"
          },
          {
            transactionDate: date, reference: "BANK-CSV-" + runId,
            direction: "Out", amount: 25.50, description: "Existing bank reference"
          }
        ]
      });
      assert.equal(duplicateImport.status(), 409);
      const afterImport = await request("/api/bank-statement-entries", {
        bankAccountId: bank.id
      });
      assert.equal(afterImport.total, 2);
      assert.equal(afterImport.items.filter(row =>
        row.reference === "NEW-CSV-" + runId).length, 0);
      assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
      const finalRecon = await request("/api/bank-reconciliation/summary", {
        bankAccountId: bank.id
      });
      assert.equal(finalRecon.bookBalance, 900);
      assert.equal(finalRecon.unmatchedStatementEntries, 1);
      assert.equal(finalRecon.isReconciled, false);
    } finally {
      await reconPage.close();
    }

    // Tax is hidden from the standard UI; retained API behavior is still exercised.
    assert.equal(await page.locator('a[href="#taxRegister"]').count(), 0);
    await page.evaluate(() => { location.hash = "#overview"; });
    await page.locator(".page-title").getByText("Dashboard").waitFor();
    assert.equal(await page.locator('a[href="#taxRegister"]').count(), 0);
    await page.evaluate(() => { location.hash = "#taxRegister"; });
    await page.waitForFunction(() => location.hash === "#cash");
    await page.locator(".page-title").getByText("Cash Accounts").waitFor();
    assert.equal(await page.locator("#taxForm").count(), 0);
    assert.equal(await page.evaluate(() => typeof window.SR_INVOICE_TAX), "undefined");
    await open(page, "purchase", "Purchase Invoices");
    await detail(page, invoiceNumber);
    assert.equal(await page.locator("#reviewInvoiceTax").count(), 0);
    await page.locator("#detailModal .btn-close").click();
    await open(page, "sales", "Sales Invoices / RA Bills");
    await detail(page, billNumber);
    assert.equal(await page.locator("#reviewInvoiceTax").count(), 0);
    await page.locator("#detailModal .btn-close").click();

    const purchaseTaxPayload = {
      documentType: "Purchase", documentId: invoice.id,
      taxMode: "IntraState", sellerGstin: "09ABCDE1234F1Z5",
      sellerStateCode: "09", placeOfSupplyStateCode: "09",
      complianceConfirmed: true,
      lines: received.lines.map(x => ({
        sourceLineId: x.id, hsnSac: "252329", gstRate: 18
      }))
    };
    const accountantPreview = await post("/api/invoice-tax-postings/preview", purchaseTaxPayload, accountantToken);
    assert.equal(accountantPreview.status(), 200);
    assert.equal((await post("/api/invoice-tax-postings", purchaseTaxPayload, accountantToken)).status(), 403);
    const purchaseTaxPreviewResponse = await post("/api/invoice-tax-postings/preview", purchaseTaxPayload);
    assert.equal(purchaseTaxPreviewResponse.status(), 200);
    const purchaseTaxPreview = await purchaseTaxPreviewResponse.json();
    assert.equal(purchaseTaxPreview.taxableAmount, 1000);
    assert.equal(purchaseTaxPreview.cgst, 90);
    assert.equal(purchaseTaxPreview.sgst, 90);
    assert.equal(purchaseTaxPreview.igst, 0);
    assert.equal(purchaseTaxPreview.invoiceTotal, 1180);
    const purchaseTaxPostedResponse = await post("/api/invoice-tax-postings", purchaseTaxPayload);
    assert.equal(purchaseTaxPostedResponse.status(), 201);
    assert.ok((await purchaseTaxPostedResponse.json()).id > 0);
    assert.equal((await request("/api/purchase-invoices/" + invoice.id)).outstanding, 500);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
    const raTaxPayload = {
      documentType: "RaBill", documentId: bill.id,
      taxMode: "InterState", sellerGstin: "09ABCDE1234F1Z5",
      buyerGstin: "27ABCDE1234F1Z5", sellerStateCode: "09",
      placeOfSupplyStateCode: "27", tdsRate: 2,
      tdsSection: "393(1) Table 6(i)", complianceConfirmed: true,
      lines: issued.lines.map(x => ({ sourceLineId: x.id, hsnSac: "995411", gstRate: 18 }))
    };
    const raTaxPreviewResponse = await post("/api/invoice-tax-postings/preview", raTaxPayload);
    assert.equal(raTaxPreviewResponse.status(), 200);
    const raTaxPreview = await raTaxPreviewResponse.json();
    assert.equal(raTaxPreview.taxableAmount, 1500);
    assert.equal(raTaxPreview.igst, 270);
    assert.equal(raTaxPreview.estimatedTds, 30);
    assert.equal((await post("/api/invoice-tax-postings", raTaxPayload)).status(), 201);
    const taxRegister = await request("/api/invoice-tax-postings/summary");
    assert.equal(taxRegister.documents, 2);
    assert.equal(taxRegister.gstTotal, 450);
    assert.equal(taxRegister.purchaseGst, 180);
    assert.equal(taxRegister.outputGst, 270);
    assert.equal(taxRegister.estimatedTds, 30);
    assert.equal((await request("/api/ra-bills/" + bill.id)).openAmount, 600);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
    const duplicateTax = await post("/api/invoice-tax-postings", {
      documentType: "Purchase", documentId: invoice.id,
      taxMode: "IntraState", sellerGstin: "09ABCDE1234F1Z5",
      sellerStateCode: "09", placeOfSupplyStateCode: "09",
      complianceConfirmed: true,
      lines: received.lines.map(x => ({
        sourceLineId: x.id, hsnSac: "252329", gstRate: 18
      }))
    });
    assert.equal(duplicateTax.status(), 409);

    // The retained APIs still reconcile GST corrections with recorded credit/return documents.
    const returnedResponse = await post("/api/purchase-returns", {
      purchaseInvoiceLineId: received.lines[0].id,
      quantity: 1, reason: "Tax reconciliation return"
    });
    assert.equal(returnedResponse.status(), 201);
    const returnedTaxSource = await returnedResponse.json();
    const purchaseAdjustment = await post("/api/invoice-tax-adjustments", {
      sourceType: "PurchaseReturn", sourceId: returnedTaxSource.id, lines: [],
      supplierCreditNoteNumber: "VENDOR-CN-" + runId,
      complianceConfirmed: true, recipientItcChecked: false
    });
    assert.equal(purchaseAdjustment.status(), 201);
    const purchaseReduction = await purchaseAdjustment.json();
    assert.equal(purchaseReduction.cgst, 9);
    assert.equal(purchaseReduction.sgst, 9);
    assert.equal((await request("/api/purchase-invoices/" + invoice.id)).outstanding, 400);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
    const creditedResponse = await post("/api/sales-credit-notes", {
      raBillId: bill.id, creditNumber: "FIN-TAX-CN-" + runId,
      creditDate: date, amount: 100,
      reason: "Corrected verified measurement"
    });
    assert.equal(creditedResponse.status(), 201);
    const creditSource = await creditedResponse.json();
    const outputAdjustment = await post("/api/invoice-tax-adjustments", {
      sourceType: "SalesCreditNote", sourceId: creditSource.id,
      lines: [{ sourceLineId: issued.lines[0].id, taxableAmount: 100 }],
      supplierCreditNoteNumber: "", complianceConfirmed: true, recipientItcChecked: true
    });
    assert.equal(outputAdjustment.status(), 201);
    assert.equal((await outputAdjustment.json()).igst, 18);
    assert.equal((await request("/api/ra-bills/" + bill.id)).openAmount, 500);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);

    // Withholding affects a supplier's open payable, not the bank balance.
    const tdsInvoiceResponse = await post("/api/purchase-invoices", {
      supplierId: supplier.id, siteId: site.id,
      invoiceDate: date, invoiceNumber: "FIN-TDS-" + runId,
      lines: [{ materialId: material.id, quantity: 1, unitPrice: 1000 }]
    });
    assert.equal(tdsInvoiceResponse.status(), 201);
    const tdsInvoice = await tdsInvoiceResponse.json();
    assert.equal((await post("/api/purchase-invoices/" + tdsInvoice.id +
      "/receive", {})).status(), 201);
    const tdsTaxResponse = await post("/api/invoice-tax-postings", {
      documentType: "Purchase", documentId: tdsInvoice.id,
      taxMode: "IntraState",
      sellerStateCode: "09", placeOfSupplyStateCode: "09",
      sellerGstin: "09ABCDE1234F1Z5", complianceConfirmed: true,
      tdsSection: "393(1) Table 6(i)", tdsRate: 2,
      lines: [{ sourceLineId: tdsInvoice.lines[0].id,
        hsnSac: "995411", gstRate: 18 }]
    });
    assert.equal(tdsTaxResponse.status(), 201);
    const tdsSaved = await post("/api/supplier-tds-withholdings", {
      purchaseInvoiceId: tdsInvoice.id, deductionDate: date,
      reference: "FIN-TDS-POST-" + runId, complianceConfirmed: true
    });
    assert.equal(tdsSaved.status(), 201);
    const withheld = await tdsSaved.json();
    assert.equal(withheld.amount, 20);
    assert.equal((await request("/api/purchase-invoices/" + tdsInvoice.id)).outstanding, 980);
    assert.equal((await request("/api/supplier-tds-withholdings/summary")).pendingGovernmentDeposit, 20);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);
    assert.equal((await request("/api/invoice-tax-postings/summary")).purchaseGst, 360);
    const taxReductions = await request("/api/invoice-tax-adjustments/summary");
    assert.equal(taxReductions.purchaseCgstReductions, 9);
    assert.equal(taxReductions.purchaseSgstReductions, 9);
    assert.equal(taxReductions.outputIgstReductions, 18);
    assert.equal((await post("/api/supplier-tds-withholdings", {
      purchaseInvoiceId: tdsInvoice.id, deductionDate: date,
      reference: "DUP-TDS-" + runId, complianceConfirmed: true
    })).status(), 409);

    // P0 UX: a return/credit starts directly on its own register, using
    // existing backend posting rules; decimal amounts must stay visible.
    const extraReturnMaterialResponse=await post("/api/materials",{code:"RET-M-"+runId,name:"Return test material "+runId,classificationId:category.id,unitId:unit.id,category:material.category,unit:material.unit,standardRate:50,reorderLevel:0});
    assert.equal(extraReturnMaterialResponse.status(),201);
    const extraReturnMaterial=await extraReturnMaterialResponse.json();
    const uxPurchaseNumber = "UX-PUR-" + runId;
    const uxPurchaseResponse = await post("/api/purchase-invoices", {
      supplierId: supplier.id, siteId: site.id,
      invoiceDate: date, invoiceNumber: uxPurchaseNumber,
      lines: [{ materialId: material.id, quantity: 2, unitPrice: 123.45 }, { materialId: extraReturnMaterial.id, quantity: 2, unitPrice: 50 }]
    });
    assert.equal(uxPurchaseResponse.status(), 201);
    const uxPurchase = await uxPurchaseResponse.json();
    assert.equal(uxPurchase.amount, 346.9);
    assert.equal((await post("/api/purchase-invoices/" + uxPurchase.id +
      "/receive", {})).status(), 201);

    await open(page, "purchase", "Purchase Invoices");
    await detail(page, uxPurchaseNumber);
    const uxAmounts = await page.locator('[aria-label="Purchase invoice amounts"]').innerText();
    assert.match(uxAmounts, /346\.90/);
    assert.match(uxAmounts, /Supplier outstanding/);
    await page.locator("#detailModal .btn-close").click();

    await open(page, "purchaseReturns", "Purchase Returns");
    await page.locator("#createButton").click();
    await page.locator("#recordDrawer").waitFor({ state: "visible" });
    await page.locator("#returnSourceSearch").fill(uxPurchaseNumber);
    await page.locator("#returnSourceInvoice option[value='" + uxPurchase.id + "']")
      .waitFor({ state: "attached" });
    await page.locator("#returnSourceInvoice").selectOption(String(uxPurchase.id));
    assert.equal(await page.locator("#returnSourceNext").count(),0);
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(uxPurchase.id));
    const returnQty = page.locator('[data-return-line="'+uxPurchase.lines[0].id+'"] .return-voucher-qty');
    await returnQty.fill("1");
    const extraLine=uxPurchase.lines.find(x=>x.materialId===extraReturnMaterial.id);
    await page.locator('[data-return-line="'+extraLine.id+'"] .return-voucher-qty').fill("1");
    assert.match(await page.locator("#recordFormFields").innerText(),/Return from:/);
    await fill(page, { reason: "Returned after inspection" });
    await page.locator("#returnImpact").getByText(/173\.45/).waitFor();
    page.once("dialog", dialog=>dialog.dismiss());
    await page.locator("#returnSourceInvoice").selectOption("");
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(uxPurchase.id));
    assert.equal(await returnQty.inputValue(),"1");
    const uxReturned = await submit(page, "/api/purchase-returns/vouchers");
    assert.equal(uxReturned.amount, 173.45);
    assert.equal(uxReturned.lines.length,2);
    assert.equal((await request("/api/purchase-invoices/" + uxPurchase.id)).outstanding,
      173.45);
    const returnNumber="RET-"+String(uxReturned.id).padStart(6,"0");
    await page.locator("#tableSearch").fill(returnNumber);
    await detail(page,returnNumber);
    assert.equal(await page.locator("#detailModalBody table tbody tr").count(),2);
    await page.locator("#detailModal .btn-close").click();
    await page.locator("#detailModal").waitFor({state:"hidden"});
    await page.locator("#tableSearch").fill(extraReturnMaterial.name);
    await page.waitForFunction(number=>document.querySelector("#results tbody")?.textContent.includes(number),returnNumber);
    await page.locator("#tableSearch").fill("");


    const uxBillNumber = "UX-RA-" + runId;
    await open(page, "sales", "Sales Invoices / RA Bills");
    await page.locator("#createButton").click();
    await page.locator("#raProject").selectOption(String(project.id));
    await fill(page, {
      billNumber: uxBillNumber, billDate: date,
      workDescription: "Measured civil work", workUnit: "Sqm", workQuantity: 1, workRate: 321.75
    });
    assert.equal(await page.locator("#raExpectedCustomer").inputValue(),String(customer.id));
    await page.locator("#raIssueNow").check();
    await page.locator('[name="workRate"]').fill("321.74");
    assert.equal(await page.locator("#raIssueNow").isChecked(),false);
    await page.locator('[name="workRate"]').fill("321.75");
    await page.locator("#raIssueNow").check();
    const uxBill = await submit(page, "/api/ra-bills");
    assert.equal(uxBill.status, "Issued");
    assert.equal(uxBill.amount, 321.75);
    assert.equal(uxBill.openAmount, 321.75);
    assert.equal(uxBill.customerId, customer.id);
    await open(page, "sales", "Sales Invoices / RA Bills");
    await detail(page, uxBillNumber);
    const salesAmounts = await page.locator('[aria-label="Sales invoice amounts"]').innerText();
    assert.match(salesAmounts, /321\.75/);
    assert.match(salesAmounts, /Still due/);
    await page.locator("#detailModal .btn-close").click();

    await open(page, "salesReturns", "Sales Credit Notes");
    await page.locator("#createButton").click();
    await page.locator("#returnSourceSearch").fill(uxBillNumber);
    await page.locator("#returnSourceInvoice option[value='" + uxBill.id + "']")
      .waitFor({ state: "attached" });
    await page.locator("#returnSourceInvoice").selectOption(String(uxBill.id));
    assert.equal(await page.locator("#returnSourceNext").count(),0);
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(uxBill.id));
    await fill(page, {
      creditNumber: "UX-CN-" + runId, creditDate: date,
      amount: 10.25, reason: "Corrected measurement"
    });
    await page.locator("#creditImpact").getByText(/311\.50/).waitFor();
    page.once("dialog",dialog=>dialog.dismiss());
    await page.locator("#returnSourceInvoice").selectOption("");
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(uxBill.id));
    assert.equal(await page.locator("#creditAmount").inputValue(),"10.25");
    assert.equal(await page.locator("#creditReason").inputValue(),"Corrected measurement");
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),false);
    const previousDate=new Date(new Date(date).getTime()-86400000).toISOString().slice(0,10);
    await page.locator("#creditDate").fill(previousDate);
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),true);
    await page.locator("#creditDate").fill(date);
    await page.locator("#creditAmount").fill("999999");
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(),true);
    await page.locator("#creditAmount").fill("10.25");
    const uxCredit = await submit(page, "/api/sales-credit-notes");
    assert.equal(uxCredit.amount, 10.25);
    assert.equal((await request("/api/ra-bills/" + uxBill.id)).openAmount, 311.5);
    assert.equal((await request("/api/money-accounts/" + bank.id)).balance, 900);

    // P1 UX: direct party choice on either ledger and book account filter.
    await open(page, "customerLedger", "Customer Billing Statement");
    await page.locator('#ledgerParty option[value="' + customer.id + '"]')
      .waitFor({ state: "attached" });
    await page.locator("#ledgerParty").selectOption(String(customer.id));
    await page.locator("#results tbody tr").filter({ hasText: billNumber }).first().waitFor();

    await open(page, "supplierLedger", "Supplier Ledger");
    await page.locator('#ledgerParty option[value="' + supplier.id + '"]')
      .waitFor({ state: "attached" });
    await page.locator("#ledgerParty").selectOption(String(supplier.id));
    await page.locator("#results tbody tr").filter({ hasText: invoiceNumber }).first().waitFor();

    await open(page, "dayBook", "Cash/Bank Day Book");
    await page.locator('#dayBookAccount option[value="' + bank.id + '"]')
      .waitFor({ state: "attached" });
    const filteredBook = page.waitForResponse(response =>
      new URL(response.url()).pathname === "/api/day-book" &&
      new URL(response.url()).searchParams.get("moneyAccountId") === String(bank.id));
    await page.locator("#dayBookAccount").selectOption(String(bank.id));
    assert.equal((await filteredBook).status(), 200);
    const bankBook = await request("/api/day-book", { moneyAccountId: bank.id });
    assert.ok(bankBook.total > 0);
    await page.locator("#results tbody tr").first().waitFor();

    // Existing invoice details also open their party ledger directly.
    await open(page, "purchase", "Purchase Invoices");
    await detail(page, invoiceNumber);
    await page.locator("#detailModal #partyLedgerLink").click();
    await page.locator(".page-title").getByText("Supplier Ledger").waitFor();
    await page.waitForFunction(id=>
      document.querySelector("#ledgerParty")?.value===String(id),supplier.id);
    await open(page, "sales", "Sales Invoices / RA Bills");
    await detail(page, billNumber);
    await page.locator("#detailModal #partyLedgerLink").click();
    await page.locator(".page-title").getByText("Customer Billing Statement").waitFor();
    await page.waitForFunction(id=>
      document.querySelector("#ledgerParty")?.value===String(id),customer.id);

    // Project selection must actually refresh both history registers.
    for (const [route, title, endpoint] of [
      ["purchaseHistory", "Purchase History", "/api/purchase-history/invoices"],
      ["salesHistory", "Sales History", "/api/sales-history"]
    ]) {
      await open(page, route, title);
      await page.locator("#activeProject").selectOption("");
      const filteredRequest = page.waitForResponse(response =>
        response.request().method() === "GET" &&
        new URL(response.url()).pathname === endpoint &&
        new URL(response.url()).searchParams.get("projectId") === String(project.id));
      await page.locator("#activeProject").selectOption(String(project.id));
      assert.equal((await filteredRequest).status(), 200);
    }

    // One real receipt against two bills, with a single cash movement and audited reversal.
    const voucherBills=[];
    for(const suffix of ["A","B"]){
      const draft=await post("/api/ra-bills",{
        projectId:project.id,billNumber:"GROUP-RCPT-"+suffix+"-"+runId,billDate:date,
        periodStart:date,periodEnd:date,lines:[{description:"Voucher test",unit:"Nos",quantity:2,rate:500}]
      });
      assert.equal(draft.status(),201);
      const newBill=await draft.json();
      const issued=await post("/api/ra-bills/"+newBill.id+"/issue",{customerId:customer.id,measurementVerified:true});
      assert.equal(issued.status(),201);voucherBills.push(newBill);
    }
    const balanceBeforeVoucher=(await request("/api/money-accounts/"+bank.id)).balance;
    await open(page,"customerReceipts","Customer Receipts");
    await page.locator("#createButton").click();
    await page.locator("#receiptSourceCustomer").selectOption(String(customer.id));
    await page.locator("#returnSourceInvoice").selectOption(String(voucherBills[0].id));
    assert.equal(await page.locator("#returnSourceNext").count(),0);
    await page.locator('#recordForm [name="raBillId"]').waitFor({state:"attached"});
    await page.locator('#recordForm [name="moneyAccountId"]').selectOption(String(bank.id));
    const groupReference=("GROUP-RCPT-"+runId).toUpperCase();
    await fill(page,{reference:groupReference,receiptDate:date,amount:300});
    await page.locator("#addReceiptBill").click();
    const extraBill=page.locator(".receipt-allocation").first();
    await extraBill.locator("select").selectOption(String(voucherBills[1].id));
    await extraBill.locator("input").fill("500");
    const groupedReceipt=await submit(page,"/api/customer-receipts/vouchers");
    assert.equal(groupedReceipt.amount,800);
    assert.equal(groupedReceipt.lines.length,2);
    assert.equal((await request("/api/money-accounts/"+bank.id)).balance,balanceBeforeVoucher+800);
    assert.equal((await request("/api/ra-bills/"+voucherBills[0].id)).openAmount,700);
    assert.equal((await request("/api/ra-bills/"+voucherBills[1].id)).openAmount,500);
    const groupRegister=await request("/api/customer-receipts/vouchers",{raBillId:voucherBills[1].id});
    assert.equal(groupRegister.total,1);
    assert.equal(groupRegister.items[0].id,groupedReceipt.id);
    const reversedGroup=await post("/api/customer-receipt-reversals/receipt/"+groupedReceipt.id,{reversalDate:date,reason:"Group acceptance correction"});
    assert.equal(reversedGroup.status(),201);
    assert.equal((await request("/api/money-accounts/"+bank.id)).balance,balanceBeforeVoucher);
    for(const b of voucherBills)assert.equal((await request("/api/ra-bills/"+b.id)).openAmount,1000);

    // Multi-invoice supplier voucher posts payable and funding together.
    const voucherInvoices=[];
    for(const suffix of ["A","B"]){
      const draft=await post("/api/purchase-invoices",{
        supplierId:supplier.id,siteId:site.id,invoiceNumber:"GROUP-PAY-"+suffix+"-"+runId,invoiceDate:date,
        lines:[{materialId:material.id,quantity:10,unitPrice:100}]
      });
      assert.equal(draft.status(),201);
      const invoice=await draft.json();
      assert.equal((await post("/api/purchase-invoices/"+invoice.id+"/receive",{})).status(),201);
      voucherInvoices.push(invoice);
    }
    const voucherBank=await createMaster(page,"bank","Bank Accounts","/api/money-accounts",{
      code:"GROUP-BANK-"+runId,name:"Group payment account",bankName:"Test Bank",openingDate:date,openingBalance:1000
    });
    await open(page,"purchasePayments","Purchase Payments");
    await page.locator("#createButton").click();
    await page.locator("#returnSourceInvoice").selectOption(String(voucherInvoices[0].id));
    assert.equal(await page.locator("#returnSourceNext").count(),0);
    await page.locator('#recordForm [name="purchaseInvoiceId"]').waitFor({state:"attached"});
    assert.equal(await page.locator("#returnSourceInvoice").inputValue(),String(voucherInvoices[0].id));
    await page.locator("#paymentAccount").selectOption(String(voucherBank.id));
    await fill(page,{reference:"GROUP-PAY-"+runId,paymentDate:date,amount:300});
    await page.locator("#addPaymentInvoice").click();
    const extraInvoice=page.locator(".payment-allocation").first();
    await extraInvoice.locator("select").selectOption(String(voucherInvoices[1].id));
    await extraInvoice.locator("input").fill("500");
    const groupedPayment=await submit(page,"/api/purchase-payments/vouchers");
    assert.equal(groupedPayment.amount,800);assert.equal(groupedPayment.lines.length,2);
    assert.equal((await request("/api/money-accounts/"+voucherBank.id)).balance,200);
    assert.ok(groupedPayment.lines.every(line=>line.moneyAccountId===voucherBank.id));
    assert.equal((await request("/api/purchase-invoices/"+voucherInvoices[0].id)).outstanding,700);
    assert.equal((await request("/api/purchase-invoices/"+voucherInvoices[1].id)).outstanding,500);
    const groupFunding=await post("/api/supplier-payment-allocations",{purchasePaymentId:groupedPayment.id,moneyAccountId:voucherBank.id});
    assert.equal(groupFunding.status(),409,"Already-funded voucher cannot be debited again");
    assert.equal((await request("/api/money-accounts/"+voucherBank.id)).balance,200);
    const groupedRegister=await request("/api/purchase-payments/vouchers",{purchaseInvoiceId:voucherInvoices[1].id,status:"Funded"});
    assert.equal(groupedRegister.total,1);
    assert.equal(groupedRegister.items[0].id,groupedPayment.id);
    const groupReversal=await post("/api/supplier-payment-reversals/payment/"+groupedPayment.id,{
      reversalDate:date,reason:"Group funding correction",fundsRestoredConfirmed:true
    });
    assert.equal(groupReversal.status(),201);
    assert.equal((await request("/api/money-accounts/"+voucherBank.id)).balance,1000);
    for(const inv of voucherInvoices)assert.equal((await request("/api/purchase-invoices/"+inv.id)).outstanding,1000);

    // Real UI lifecycle: complete, close, review audit, reopen without restarting operations.
    const closeCode="CLOSE-"+runId;
    const closureResponse=await post("/api/projects",{
      code:closeCode,name:"Closing acceptance "+runId,customerId:customer.id,
      location:"Kanpur",managerName:"Finance Tester",contractValue:0,progressPercentage:100
    });
    assert.equal(closureResponse.status(),201);
    const closingProject=await closureResponse.json();
    await open(page,"projects","Projects");
    await detail(page,closeCode);
    await page.locator("#reviewProjectClosing").click();
    await page.locator("#projectClosingReview").getByText("Closing blocked",{exact:true}).waitFor();
    assert.equal(await page.locator("#confirmProjectFinancialStatus").count(),0);
    await page.locator("#statusRecord").click();
    await page.locator("#detailModal").waitFor({state:"hidden"});
    assert.equal((await request("/api/projects/"+closingProject.id)).isActive,false);
    await detail(page,closeCode);
    await page.locator("#reviewProjectClosing").click();
    await page.locator("#projectClosingReview").getByText("Ready to close",{exact:true}).waitFor();
    await page.locator("#projectClosingReason").fill("Final accounts verified");
    await page.locator("#confirmProjectFinancialStatus").click();
    await page.locator("#detailModal").waitFor({state:"hidden"});
    assert.ok((await request("/api/projects/"+closingProject.id)).financiallyClosedUtc);
    await page.locator("#statusFilter").selectOption("Closed");
    await detail(page,closeCode);
    assert.equal(await page.locator("#statusRecord").count(),0);
    await page.locator("#reviewProjectClosing").click();
    await page.locator("#projectClosingReview").getByText("Final accounts verified",{exact:true}).waitFor();
    await page.locator("#projectClosingReason").fill("Recheck final accounts");
    await page.locator("#confirmProjectFinancialStatus").click();
    await page.locator("#detailModal").waitFor({state:"hidden"});
    const reopened=await request("/api/projects/"+closingProject.id);
    assert.equal(reopened.financiallyClosedUtc,null);
    assert.equal(reopened.isActive,false);
    const closureHistory=await request("/api/projects/"+closingProject.id+"/financial-history");
    assert.deepEqual(closureHistory.map(x=>x.action),["Reopened","Closed"]);
    await page.locator("#statusFilter").selectOption("");

    // Explicit Save & Receive can post to a warehouse even while the register is filtered to a project.
    await open(page, "purchase", "Purchase Invoices");
    await page.locator("#activeProject").selectOption(String(project.id));
    await page.locator("#statusFilter").selectOption("Draft");
    const beforeImmediate=(await request("/api/stock/balances",{warehouseId:warehouse.id,materialId:material.id})).items[0]?.quantity || 0;
    await page.locator("#createButton").click();
    await page.locator("#purchaseSupplier").selectOption(String(supplier.id));
    assert.equal(await page.locator("#purchaseSite").inputValue(),"");
    await page.locator("#purchaseSite").selectOption("warehouse:"+warehouse.id);
    assert.equal(await page.locator("#activeProject").inputValue(),String(project.id));
    const immediateNumber="IMMEDIATE-"+runId;
    await fill(page,{invoiceNumber:immediateNumber,invoiceDate:date});
    await page.locator('#purchaseLines [name="lineMaterialId"]').selectOption(String(material.id));
    await fill(page,{lineQuantity:3,lineUnitPrice:100});
    assert.equal(await page.locator("#purchaseReceiveNow").count(),0);
    assert.equal(await page.locator("#purchaseReceiveButton").innerText(),"Save & Receive");
    assert.equal(await page.locator('#recordForm button[type="submit"]').first().innerText(),"Save Draft");
    const immediate=await submit(page,"/api/purchase-invoices","#purchaseReceiveButton");
    assert.equal(immediate.status,"Received");
    assert.equal(immediate.warehouseId,warehouse.id);
    assert.equal(immediate.outstanding,300);
    assert.equal((await request("/api/stock/balances",{warehouseId:warehouse.id,materialId:material.id})).items[0].quantity,beforeImmediate+3);
    assert.equal((await request("/api/purchase-invoices",{search:immediateNumber,status:"Draft"})).total,0);
    assert.equal((await request("/api/purchase-invoices",{search:immediateNumber,status:"Received"})).total,1);
    assert.equal(await page.locator("#activeProject").inputValue(),"");
    assert.equal(await page.locator("#statusFilter").inputValue(),"");
    await page.locator("#results tbody tr").filter({hasText:immediateNumber}).first().waitFor();

    // Dispatch / Pending Receipt are views of the same live register. Actual destination
    // inventory must not increase until the physical receipt is posted.
    await open(page,"materialTransfers","Material Transfers");
    const quantityAt=async filters=>(await request("/api/stock/balances",{...filters,materialId:material.id})).items.reduce((sum,x)=>sum+x.quantity,0);
    const warehouseBefore=await quantityAt({warehouseId:warehouse.id});
    const siteBefore=await quantityAt({siteId:site.id});
    assert.ok(warehouseBefore>=1);
    assert.equal(await page.locator('[data-transfer-view=""]').getAttribute("aria-pressed"),"true");
    await page.locator("#createButton").click();
    await page.locator("#transferFrom").selectOption("warehouse:"+warehouse.id);
    await page.locator("#transferTo").selectOption(String(site.id));
    await page.locator(".transfer-material").first().selectOption(String(material.id));
    await page.locator(".transfer-quantity").first().fill("1");
    const dispatched=await submit(page,"/api/material-transfers/vouchers");
    assert.equal(await quantityAt({warehouseId:warehouse.id}),warehouseBefore-1);
    assert.equal(await quantityAt({siteId:site.id}),siteBefore);
    const pendingRequest=page.waitForResponse(response=>{
      const url=new URL(response.url());
      return url.pathname==="/api/material-transfers/register"&&url.searchParams.get("pending")==="true";
    });
    await page.locator('[data-transfer-view="Pending"]').click();
    assert.equal((await pendingRequest).status(),200);
    assert.equal(await page.locator("#createButton").count(),0);
    const number="MV-"+String(dispatched.id).padStart(6,"0");
    const pendingRow=page.locator("#results tbody tr").filter({hasText:number});
    await pendingRow.waitFor();
    // Pending receipt is directly actionable; view remains for history and loss resolution.
    await pendingRow.locator("[data-receive-record]").click();
    await page.locator(".voucher-receipt-qty").fill("0.5");
    const receiptRequest=page.waitForResponse(response=>
      response.request().method()==="POST"&&new URL(response.url()).pathname==="/api/material-transfers/vouchers/"+dispatched.id+"/receive");
    await page.locator('#recordForm button[type="submit"]').click();
    assert.equal((await receiptRequest).status(),200);
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    assert.equal(await quantityAt({siteId:site.id}),siteBefore+0.5);
    await pendingRow.locator("[data-receive-record]").click();
    await page.locator(".voucher-receipt-qty").fill("0.5");
    const finalReceipt=page.waitForResponse(response=>
      response.request().method()==="POST"&&new URL(response.url()).pathname==="/api/material-transfers/vouchers/"+dispatched.id+"/receive");
    await page.locator('#recordForm button[type="submit"]').click();
    assert.equal((await finalReceipt).status(),200);
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await pendingRow.waitFor({state:"detached"});
    assert.equal(await quantityAt({siteId:site.id}),siteBefore+1);
    const completedRequest=page.waitForResponse(response=>{
      const url=new URL(response.url());
      return url.pathname==="/api/material-transfers/register"&&url.searchParams.get("pending")==="false";
    });
    await page.locator('[data-transfer-view="Closed"]').click();
    assert.equal((await completedRequest).status(),200);
    await pendingRow.waitFor();
    assert.equal(await pendingRow.locator("[data-receive-record]").count(),0);
    await page.locator("#resetFilters").click();
    assert.equal(await page.locator('[data-transfer-view="Closed"]').getAttribute("aria-pressed"),"true");

    // Without any invoice, Cash In and Cash Out post directly from Customer Ledger.
    const directCustomer=await createMaster(page,"customers","Customer Management","/api/customers",{
      code:"CASH-C-"+runId,name:"Direct cash "+runId
    });
    await open(page,"projects","Projects");
    await page.locator("#createButton").click();
    await page.locator('#projectClient option[value="'+directCustomer.id+'"]').waitFor({state:"attached"});
    await page.locator("#projectClient").selectOption(String(directCustomer.id));
    await fill(page,{name:"Direct cash project "+runId});
    const directProject=await submit(page,"/api/projects");
    const directAccount=await createMaster(page,"cash","Cash Accounts","/api/money-accounts",{
      code:"CASH-BOOK-"+runId,name:"Direct cash account",openingDate:date,openingBalance:100
    });
    await open(page,"customerLedger","Customer Billing Statement");
    await page.locator('#ledgerParty option[value="'+directCustomer.id+'"]').waitFor({state:"attached"});
    await page.locator("#ledgerParty").selectOption(String(directCustomer.id));
    for(const [direction,amount] of [["In",75],["Out",25]]){
      await page.locator('[data-customer-cash="'+direction+'"]').click();
      assert.equal(await page.locator("#customerCashProject").inputValue(),String(directProject.id));
      await page.locator("#customerCashAccount").selectOption(String(directAccount.id));
      await fill(page,{entryDate:date,amount});
      await submit(page,"/api/customer-ledger");
    }
    const directLedger=await request("/api/customer-ledger",{customerId:directCustomer.id});
    assert.equal(directLedger.total,2);
    assert.equal(directLedger.items.at(-1).balance,-50);
    assert.ok(directLedger.items.every(x=>x.raBillId===null && x.projectId===directProject.id));
    assert.equal((await request("/api/money-accounts/"+directAccount.id)).balance,150);
    const directDay=await request("/api/day-book",{moneyAccountId:directAccount.id});
    assert.equal(directDay.items.reduce((s,x)=>s+x.debit,0),75);
    assert.equal(directDay.items.reduce((s,x)=>s+x.credit,0),25);
    const directReport=await request("/api/outstanding-report",{type:"Customer",search:directCustomer.name});
    assert.equal(directReport.items[0].outstanding,-50);

    // Revoked session during an open draft must dismiss modal backdrops and explain the loss.
    // Supplier Cash In / Out uses the same compact form and a separate standalone entry.
    const directSupplier=await createMaster(page,"suppliers","Supplier Management","/api/suppliers",{
      name:"Direct supplier cash "+runId
    });
    await open(page,"supplierLedger","Supplier Ledger");
    await page.locator('#ledgerParty option[value="'+directSupplier.id+'"]').waitFor({state:"attached"});
    await page.locator("#ledgerParty").selectOption(String(directSupplier.id));
    for(const [direction,amount] of [["Out",70],["In",20]]){
      await page.locator('[data-supplier-cash="'+direction+'"]').click();
      await page.locator("#supplierCashAccount").selectOption(String(directAccount.id));
      await fill(page,{entryDate:date,amount});
      await submit(page,"/api/supplier-ledger");
    }
    const supplierCashLedger=await request("/api/supplier-ledger",{supplierId:directSupplier.id});
    assert.equal(supplierCashLedger.total,2);
    assert.equal(supplierCashLedger.items.at(-1).balance,-50);
    assert.ok(supplierCashLedger.items.every(row=>row.purchaseInvoiceId===null));
    assert.equal((await request("/api/money-accounts/"+directAccount.id)).balance,100);
    const supplierCashReport=(await request("/api/outstanding-report",{type:"Supplier",search:directSupplier.name})).items.find(x=>x.partyId===directSupplier.id);
    assert.equal(supplierCashReport.outstanding,-50);
    assert.equal(supplierCashReport.directCashIn,20);
    assert.equal(supplierCashReport.directCashOut,70);
    assert.equal(supplierCashReport.openDocuments,0);
    const supplierCashSummary=(await request("/api/supplier-outstanding",{search:directSupplier.name})).items.find(x=>x.supplierId===directSupplier.id);
    assert.equal(supplierCashSummary.outstanding,-50);
    const supplierCashDay=await request("/api/day-book",{moneyAccountId:directAccount.id});
    assert.equal(supplierCashDay.items.filter(x=>x.type==="Supplier Cash In").reduce((n,x)=>n+x.debit,0),20);
    assert.equal(supplierCashDay.items.filter(x=>x.type==="Supplier Cash Out").reduce((n,x)=>n+x.credit,0),70);
    await open(page, "projects", "Projects");
    await page.locator("#createButton").click();
    await page.locator('#recordForm [name="name"]').fill("UNSAVED-" + runId);
    assert.equal((await post("/api/auth/logout", {})).status(), 204);
    await page.evaluate(() => window.SR_API.list("projects", { page: 1, pageSize: 20 }).catch(() => {}));
    await page.locator("#loginError").getByText(/Session expired/).waitFor();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    await page.locator(".offcanvas-backdrop").waitFor({ state: "detached" });
    assert.equal(await page.locator("#appShell").isHidden(), true);

    assert.deepEqual(pageErrors, []);
    process.stdout.write(
      "Financial Browser E2E PASS: purchase/stock, supplier payment/funding, RA issue, receipt, ledgers, posting safeguards, audited reversal and concurrent financial posting.\n");
  } catch (error) {
    await page.screenshot({ path: "browser-finance-failure.png", fullPage: true })
      .catch(() => {});
    throw error;
  } finally {
    await browser.close();
  }
}

main().catch(error => {
  process.stderr.write(String(error.stack || error) + "\n");
  process.exitCode = 1;
});
