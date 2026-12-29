const assert = require("node:assert/strict");
const { chromium } = require("playwright");

const frontUrl = process.env.SR_BROWSER_URL || "http://localhost:5500";
const adminEmail = process.env.SR_ADMIN_EMAIL;
const adminPassword = process.env.SR_ADMIN_PASSWORD;

async function signIn(page) {
  await page.locator("#loginEmail").fill(adminEmail);
  await page.locator("#loginPassword").fill(adminPassword);
  await page.locator("#loginButton").click();
  await page.locator("#appShell").waitFor({ state: "visible" });
  await page.locator("#loginView").waitFor({ state: "hidden" });
}

async function navigate(page, route) {
  const link = page.locator(`#primaryNav a[href="#${route}"]`);
  const closedGroup = link.locator("xpath=ancestor::details[not(@open)]");
  if (await closedGroup.count()) await closedGroup.locator("summary").click();
  await link.click();
}

async function openPage(page, route, title) {
  await navigate(page, route);
  await page.locator(".page-title").getByText(title, { exact: true }).waitFor();
  await page.locator("#results .table-responsive").waitFor();
}

async function run() {
  assert.ok(adminEmail && adminPassword, "E2E admin credentials are required");

  const browser = await chromium.launch({ headless: true });
  const page = await browser.newPage({ viewport: { width: 1366, height: 900 } });
  const errors = [];
  page.on("pageerror", error => errors.push(error.message));

  try {
    await page.goto(frontUrl, { waitUntil: "domcontentloaded" });
    const script = await page.request.get(new URL("/assets/api-client.js", frontUrl).toString());
    assert.equal(script.status(), 200, "Published API client script is missing");
    assert.match(await script.text(), /SR_API/);
    const manual = await page.request.get(new URL("/user-manual.txt", frontUrl).toString());
    assert.equal(manual.status(),200,"Published user manual missing");
    assert.match(await manual.text(),/SR Construction/);
    const missingApi = await page.request.get(new URL("/api/not-a-real-endpoint", frontUrl).toString());
    assert.equal(missingApi.status(), 404, "An unknown API route must not return the frontend");
    await page.locator("#loginForm").waitFor({ state: "visible" });
    assert.equal(await page.locator("#appShell").isHidden(), true);

    await page.locator("#loginEmail").fill(adminEmail);
    await page.locator("#loginPassword").fill("invalid-credential");
    await page.locator("#loginButton").click();
    await page.locator("#loginError").getByText("Invalid email or password.").waitFor();
    assert.equal(await page.locator("#appShell").isHidden(), true);

    await signIn(page);
    for(const route of ["sales","salesReturns","customerReceipts"])
      assert.equal(await page.locator('#primaryNav a[href="#'+route+'"]').count(),0,"Retired billing must not appear in daily navigation");
    assert.equal(await page.locator('[data-dashboard-action][href="#sales"]').count(),0);

    await page.getByRole("heading",{name:"Dashboard",exact:true}).waitFor();
    assert.equal(await page.locator(".topbar-project").isVisible(),false);
    assert.equal(await page.locator('#primaryNav a[href="#opening"]').locator("xpath=ancestor::details").locator("summary").innerText(),"Setup");
    await page.locator('[data-dashboard-value="projects"]').getByText(/^\d+$/).waitFor();
    await page.locator('[data-dashboard-value="cash"]').getByText(/₹/).waitFor();
    await page.locator('[data-dashboard-value="month-in"]').getByText(/₹/).waitFor();
    assert.equal(await page.locator(".dashboard-kpis .dashboard-card").count(),6);
    await page.locator("#dashboardChart .dashboard-chart-row").first().waitFor();
    await page.setViewportSize({width:390,height:844});
    assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=window.innerWidth+1),"Dashboard overflows mobile viewport");
    await page.setViewportSize({width:1366,height:900});

    await page.locator(".dashboard-actions").getByRole("link",{name:"New Project",exact:true}).click();
    await page.locator("#recordDrawer").waitFor({state:"visible"});
    await navigate(page,"overview");
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await page.locator('[data-dashboard-value="projects"]').getByText(/^\d+$/).waitFor();

    await page.locator('[data-dashboard-id="projects"]').click();
    await page.locator(".page-title").getByText("Projects",{exact:true}).waitFor();
    assert.equal(await page.locator("#statusFilter").inputValue(),"Active");
    await page.locator("#resetFilters").click();
    await openPage(page, "projects", "Projects");
    await page.locator("#createButton").click();
    await page.locator("#recordDrawer").waitFor({ state: "visible" });
    await openPage(page, "adjustment", "Stock Adjustment");
    assert.equal(await page.locator(".topbar-project").isVisible(),true);
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    await page.locator(".offcanvas-backdrop").waitFor({ state: "detached" });
    await openPage(page, "projects", "Projects");
    await page.locator("#createButton").click();
    await page.locator("#recordDrawer").waitFor({ state: "visible" });
    await openPage(page, "projects", "Projects");
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    // Fresh database: missing master dependencies must provide an actionable route.
    await openPage(page, "sites", "Construction Sites");
    await page.locator("#createButton").click();
    await page.locator("#siteProjectPrerequisite").getByRole("link", {name:"Open Projects"}).waitFor();
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(), true);
    await page.locator("#siteProjectPrerequisite a").click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    await page.locator(".page-title").getByText("Projects", {exact:true}).waitFor();
    await page.locator("#createButton").click();
    await page.locator("#projectClientPrerequisite").getByRole("link", {name:"Add or activate a client"}).waitFor();
    assert.equal(await page.locator('#recordForm button[type="submit"]').isDisabled(), true);
    assert.equal(await page.locator("#field_progress").inputValue(), "0");
    await page.locator("#projectClientPrerequisite a").click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });
    await page.locator(".page-title").getByText("Customer Management", {exact:true}).waitFor();

    const code = `E2E-${Date.now().toString(36).toUpperCase()}`;
    const projectName = "Browser Construction Project";
    await openPage(page,"customers","Customer Management");
    await page.locator("#createButton").click();
    assert.equal(await page.locator('#recordForm [name="code"]').count(),0);
    await page.locator('#recordForm [name="name"]').fill("=1+1");
    const customerPhone="9"+String(Date.now()).slice(-9);
    await page.locator('#recordForm [name="phone"]').fill(customerPhone);
    const customerPost=page.waitForResponse(r=>new URL(r.url()).pathname==="/api/customers"&&r.request().method()==="POST");
    await page.locator('#recordForm button[type="submit"]').click();
    const customerResponse=await customerPost; assert.equal(customerResponse.status(),201);
    const customer=await customerResponse.json(); assert.match(customer.code,/^\d+$/);
    const customerRow=page.locator("#results tbody tr").filter({hasText:customerPhone});
    await customerRow.waitFor();
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await page.locator("#tableSearch").fill(customerPhone);
    await page.waitForResponse(response=>new URL(response.url()).pathname==="/api/customers"&&new URL(response.url()).searchParams.get("search")===customerPhone);
    await customerRow.waitFor();
    await customerRow.locator("button[data-record]").click();
    await page.locator("#editRecord").click();
    await page.locator("#recordDrawer.show").waitFor();
    assert.equal(await page.locator("#field_phone").inputValue(),customerPhone);
    assert.equal(await page.locator("#field_contact").isVisible(),false,"Optional contact stays folded");
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await page.locator("#field_contact").fill("Updated billing contact");
    await page.locator("#field_city").fill("Kanpur");
    const customerRefresh=page.waitForResponse(r=>new URL(r.url()).pathname==="/api/customers"&&r.request().method()==="GET");
    await page.locator('#recordForm button[type="submit"]').click();
    await customerRefresh;
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await customerRow.waitFor();
    assert.equal(await customerRow.getByText("Updated billing contact",{exact:true}).count(),0,"Optional contacts stay out of the compact list");
    await customerRow.locator("button[data-record]").click();
    await page.locator("#detailModalBody").getByText("Updated billing contact",{exact:true}).waitFor();
    await page.locator("#detailModalBody").getByText("Kanpur",{exact:true}).waitFor();
    await page.locator('#detailModal [data-bs-dismiss="modal"]').last().click();
    await page.locator("#detailModal").waitFor({state:"hidden"});
    await page.locator("#resetFilters").click();
    await page.locator("#createButton").click();
    assert.equal(await page.locator("#field_code").count(),0);
    await page.locator("#field_phone").fill(customerPhone);
    await page.locator("#field_name").fill("Duplicate customer");
    await page.locator('#recordForm button[type="submit"]').click();
    await page.locator("#recordFormError").getByText("This mobile number is already used by a customer or supplier.",{exact:true}).waitFor();
    assert.equal(await page.locator("#field_phone").getAttribute("aria-invalid"),"true");
    assert.equal(await page.locator("#field_name").inputValue(),"Duplicate customer");
    page.once("dialog",dialog=>dialog.accept());
    await page.locator('#recordDrawer [data-bs-dismiss="offcanvas"]').last().click();
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await openPage(page,"projects","Projects");

    await page.locator("#createButton").click();
    await page.locator("#recordDrawer").waitFor({ state: "visible" });
    assert.equal(await page.locator('#recordForm [name="code"]').count(),0);
    await page.locator('#recordForm [name="name"]').fill(projectName);
    await page.locator('#projectClient option[value="'+customer.id+'"]').waitFor({state:"attached"});
    assert.equal(await page.locator("#projectClient").evaluate(el=>el.tagName),"SELECT");
    assert.equal(await page.locator("#projectClient").evaluate(el=>el.checkValidity()),false);
    await page.locator("#projectClient").selectOption(String(customer.id));
    assert.equal(await page.locator("#projectClient").inputValue(),String(customer.id));
    assert.equal(await page.locator("#projectClient").evaluate(el=>el.checkValidity()),true);
    assert.equal(await page.locator('#recordForm [name="location"]').isVisible(),false);
    assert.match(await page.locator("#recordFormFields details.optional-fields summary").innerText(),/optional/i);
    await page.locator("#recordFormFields details.optional-fields summary").click();
    for(const field of ["location","manager","budget","progress"]){
      assert.match(await page.locator('label[for="field_'+field+'"]').innerText(),/optional/i);
      assert.equal(await page.locator('#field_'+field).evaluate(el=>el.required),false);
    }
    await page.locator("#recordFormFields details.optional-fields summary").click();
    assert.equal(await page.locator('#recordForm [name="location"]').evaluate(el=>el.required),false);
    assert.equal(await page.locator('#recordForm [name="manager"]').isVisible(),false);
    assert.equal(await page.locator('#recordForm [name="budget"]').isVisible(),false);
    assert.equal(await page.locator('#recordForm [name="progress"]').inputValue(),"0");
    const projectPost=page.waitForResponse(r=>new URL(r.url()).pathname==="/api/projects"&&r.request().method()==="POST");
    await page.locator('#recordForm button[type="submit"]').click();
    const projectResponse=await projectPost; assert.equal(projectResponse.status(),201);
    const project=await projectResponse.json(); assert.match(project.code,/^\d+$/); assert.equal(project.location,"");
    await page.locator("#results tbody tr").filter({ hasText: projectName }).waitFor();
    assert.equal(await page.locator("#results tbody tr").filter({ hasText: projectName }).count(), 1);
    assert.equal(await page.locator("#exportButton").count(),0,"CSV export is intentionally hidden");

    // Record details have distinct fields, money and status sections.
    await page.locator("#results tbody tr").filter({ hasText: projectName })
      .locator("button[data-record]").click();
    await page.locator("#detailModal .record-detail-section")
      .filter({ hasText: "Financial amounts" }).waitFor();
    await page.locator("#detailModal .record-detail-section")
      .filter({ hasText: "Status" }).waitFor();
    await page.locator('#detailModal [data-bs-dismiss="modal"]').last().click();
    await page.locator("#detailModal").waitFor({ state: "hidden" });

    // Search empty states distinguish a filtered miss and offer recovery.
    await page.locator("#tableSearch").fill("NO-MATCH-" + code);
    await page.locator("#clearListFilters").waitFor({ state: "visible" });
    await page.locator("#results").getByText("No records match the selected filters.").waitFor();
    await page.locator("#clearListFilters").click();
    await page.locator("#results tbody tr").filter({ hasText: projectName }).waitFor();

    await page.locator("#results tbody tr").filter({hasText:projectName}).locator("button[data-record]").click();
    await page.locator("#projectSitesLink").click();
    await page.locator(".page-title").getByText("Construction Sites",{exact:true}).waitFor();
    assert.equal(await page.locator("#activeProject option:checked").innerText(),projectName);
    await page.locator("#createButton").click();
    assert.equal(await page.locator('#recordForm [name="projectId"] option:checked').innerText(),projectName);
    await page.locator('#recordDrawer.show').waitFor();
    assert.equal(await page.locator("#field_code").count(),0);
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await page.locator("#field_site").fill("Browser Site");
    await page.locator("#field_site").press("Enter");
    assert.equal(await page.locator("#field_location").evaluate(el=>el===document.activeElement),true);
    await page.locator("#field_location").press("ArrowUp");
    assert.equal(await page.locator("#field_site").evaluate(el=>el===document.activeElement),true);
    await page.locator("#field_site").press("ArrowDown");
    assert.equal(await page.locator("#field_location").evaluate(el=>el===document.activeElement),true);
    await page.locator('#recordForm [name="site"]').fill("Browser Site");
    await page.locator('#recordForm [name="location"]').fill("Kanpur");
    await page.locator('#recordForm [name="supervisor"]').fill("Site Lead");
    await page.locator('#recordForm [name="stage"]').fill("Foundation");
    const sitePost=page.waitForResponse(r=>new URL(r.url()).pathname==="/api/sites"&&r.request().method()==="POST");
    await page.locator('#recordForm button[type="submit"]').click();
    const siteResponse=await sitePost; assert.equal(siteResponse.status(),201);
    const site=await siteResponse.json(); assert.match(site.code,/^\d+$/);
    await page.locator("#results tbody tr").filter({ hasText: "Browser Site" }).waitFor();
    await page.locator("#results tbody tr").filter({ hasText: "Browser Site" })
      .locator("button[data-record]").click();
    await page.locator("#detailModalBody").getByText("Project: " + projectName).waitFor();
    // Editing retains project and code, and persists site-specific fields.
    await page.locator("#editRecord").click();
    await page.locator("#recordDrawer.show").waitFor();
    assert.equal(await page.locator("#field_projectId option:checked").innerText(),projectName);
    assert.equal(await page.locator("#field_code").count(),0);
    await page.locator("#field_supervisor").fill("Updated Site Lead");
    await page.locator("#field_stage").fill("Structure");
    const siteRefresh=page.waitForResponse(r=>new URL(r.url()).pathname==="/api/sites"&&r.request().method()==="GET");
    await page.locator('#recordForm button[type="submit"]').click();
    await siteRefresh;
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    const siteRow=page.locator("#results tbody tr").filter({hasText:"Browser Site"});
    await siteRow.waitFor();
    assert.equal(await siteRow.getByText("Updated Site Lead",{exact:true}).count(),0,"Optional site details stay out of the list");
    await siteRow.locator("button[data-record]").click();
    await page.locator("#detailModalBody").getByText("Updated Site Lead",{exact:true}).waitFor();
    await page.locator("#detailModalBody").getByText("Structure",{exact:true}).waitFor();
    await page.locator('#detailModal [data-bs-dismiss="modal"]').last().click();
    await page.locator("#detailModal").waitFor({state:"hidden"});

    // A second site gets the next number without user entry.
    await page.locator("#createButton").click();
    await page.locator("#field_site").fill("Second site");
    assert.equal(await page.locator("#field_location").isVisible(),false);
    const nextSitePost=page.waitForResponse(r=>new URL(r.url()).pathname==="/api/sites"&&r.request().method()==="POST");
    await page.locator('#recordForm button[type="submit"]').click();
    const nextSiteResponse=await nextSitePost; assert.equal(nextSiteResponse.status(),201);
    const nextSite=await nextSiteResponse.json();
    assert.equal(Number(nextSite.code),Number(site.code)+1);
    assert.equal(nextSite.location,"");
    assert.equal(nextSite.supervisorName,"");
    assert.equal(nextSite.workStage,"");
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await siteRow.locator("button[data-record]").click();
    // The construction-site detail carries its project and opens its own stock scope.
    await page.locator("#siteStockLink").click();
    await page.locator(".page-title").getByText("Location Stock", { exact: true }).waitFor();
    await page.waitForFunction(() => Boolean(document.querySelector("#stockSite")?.value));
    assert.match(await page.locator("#stockSite option:checked").innerText(), /Browser Site/);
    await page.waitForFunction(() => document.querySelector("#stockMaterial")?.disabled === false);
    assert.equal(await page.locator("#activeProject").inputValue() !== "", true);

    await page.locator("#logoutButton").click();
    await page.locator("#loginForm").waitFor({ state: "visible" });
    assert.equal(await page.locator("#appShell").isHidden(), true);

    await signIn(page);
    await openPage(page, "projects", "Projects");
    await page.locator("#results tbody tr").filter({ hasText: projectName }).waitFor();

    // Server validation stays inside the drawer, preserving the draft.
    await page.locator("#createButton").click();
    assert.equal(await page.locator('#recordForm [name="code"]').count(),0);
    await page.locator('#recordForm [name="name"]').fill("Conflicting project");
    await page.locator('#projectClient option[value="'+customer.id+'"]').waitFor({state:"attached"});
    await page.locator("#projectClient").selectOption(String(customer.id));
    await page.locator("#recordFormFields details.optional-fields summary").click();
    await page.locator('#recordForm [name="location"]').fill("Kanpur");
    await page.locator('#recordForm [name="manager"]').fill("Tester");
    await page.locator('#recordForm [name="budget"]').fill("100");
    await page.locator('#recordForm [name="progress"]').fill("0");
    await page.evaluate(id=>window.SR_API.setStatus("customers",id,false),customer.id);
    const duplicate = page.waitForResponse(response =>
      new URL(response.url()).pathname === "/api/projects" &&
      response.request().method() === "POST");
    await page.locator('#recordForm button[type="submit"]').click();
    assert.equal((await duplicate).status(), 409);
    await page.locator("#recordFormError").getByText("Select an existing active client.").waitFor();
    assert.equal(await page.locator('#recordForm [name="name"]').inputValue(), "Conflicting project");
    page.once("dialog", async dialog => {
      assert.match(dialog.message(), /Discard unsaved changes/);
      await dialog.dismiss();
    });
    await page.locator('#recordDrawer [data-bs-dismiss="offcanvas"]').last().click();
    await page.locator("#recordDrawer").waitFor({ state: "visible" });
    assert.equal(await page.locator('#recordForm [name="name"]').inputValue(), "Conflicting project");
    page.once("dialog", dialog => dialog.accept());
    await page.locator('#recordDrawer [data-bs-dismiss="offcanvas"]').last().click();
    await page.locator("#recordDrawer").waitFor({ state: "hidden" });

    await page.evaluate(id=>window.SR_API.setStatus("customers",id,true),customer.id);
    await page.setViewportSize({ width: 390, height: 844 });
    await page.locator("#openMenu").click();
    await page.locator("#sidebar.open").waitFor();
    await page.keyboard.press("Shift+Tab");
    assert.equal(await page.locator("#sidebar").evaluate(sidebar => {
      const focusable=[...sidebar.querySelectorAll('a[href],summary,button:not([disabled]),[tabindex]:not([tabindex="-1"])')]
        .filter(node=>node.getClientRects().length>0 &&
          (!node.closest("details:not([open])")||node.matches("summary")));
      return document.activeElement === focusable[focusable.length-1];
    }), true, "Shift+Tab should wrap to the last mobile navigation control");
    await page.keyboard.press("Tab");
    assert.equal(await page.locator("#closeMenu").evaluate(node => node === document.activeElement),
      true, "Tab should wrap to the first mobile navigation control");
    await navigate(page, "sites");
    await page.locator(".page-title").getByText("Construction Sites", { exact: true }).waitFor();
    await page.locator("#results tbody tr").filter({ hasText: "Browser Site" }).waitFor();
    assert.equal(await page.locator("#sidebar").evaluate(node => node.classList.contains("open")), false);

    await page.locator("#openMenu").click();
    await page.locator("#sidebar.open").waitFor();
    assert.equal(await page.locator("#openMenu").getAttribute("aria-expanded"), "true");
    await page.keyboard.press("Escape");
    await page.locator("#sidebar.open").waitFor({ state: "detached" });
    assert.equal(await page.locator("#openMenu").getAttribute("aria-expanded"), "false");
    assert.equal(await page.locator("#sidebar").evaluate(node => node.inert), true);
    assert.equal(await page.locator("#openMenu").evaluate(node => node===document.activeElement), true);
    await page.locator("#createButton").click();
    await page.locator("#recordDrawer.show").waitFor();
    assert.equal(await page.locator("#recordDrawer .drawer-body").evaluate(el=>el.scrollWidth<=el.clientWidth+1),true,
      "Site form must not overflow horizontally at 390px");
    await page.locator('#recordDrawer [data-bs-dismiss="offcanvas"]').last().click();
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await page.setViewportSize({ width: 320, height: 720 });
    await page.locator("#createButton").click();
    await page.locator("#recordDrawer.show").waitFor();
    assert.equal(await page.locator("#recordDrawer .drawer-body").evaluate(el=>el.scrollWidth<=el.clientWidth+1),true,
      "Site form must not overflow horizontally at 320px");
    await page.locator('#recordDrawer [data-bs-dismiss="offcanvas"]').last().click();
    await page.locator("#recordDrawer").waitFor({state:"hidden"});
    await page.setViewportSize({ width: 1366, height: 900 });
    await page.waitForFunction(() => !document.querySelector("#sidebar").inert);

    // Create a real Storekeeper in the disposable CI database and verify the
    // rendered shortcuts. Read-only bookmarked routes still respect existing API permissions.
    const adminSession=await page.request.post(new URL("/api/auth/login",frontUrl).toString(),{data:{email:adminEmail,password:adminPassword}});
    assert.equal(adminSession.status(),200);
    const adminToken=(await adminSession.json()).accessToken;
    const storeEmail="store-nav-"+Date.now()+"@srconstruction.test",storePassword="StrongStoreNavPassword#42";
    const storeCreated=await page.request.post(new URL("/api/users",frontUrl).toString(),{headers:{Authorization:"Bearer "+adminToken},data:{email:storeEmail,password:storePassword,fullName:"Storekeeper navigation",role:"StoreKeeper"}});
    assert.equal(storeCreated.status(),201);
    const storePage=await browser.newPage({viewport:{width:1366,height:900}});
    try{
      storePage.on("pageerror",err=>errors.push(err.message));
      await storePage.goto(frontUrl,{waitUntil:"domcontentloaded"});
      await storePage.locator("#loginEmail").fill(storeEmail);
      await storePage.locator("#loginPassword").fill(storePassword);
      await storePage.locator("#loginButton").click();
      await storePage.getByRole("heading",{name:"Dashboard",exact:true}).waitFor();
      for(const id of ["cash","customerLedger","supplierLedger","dayBook","outstanding","purchasePayments"])
        assert.equal(await storePage.locator('#primaryNav a[href="#'+id+'"]').count(),0);
      assert.equal(await storePage.locator('#primaryNav a[href="#opening"]').count(),1);
      assert.equal(await storePage.locator('#primaryNav a[href="#materialTransfers"]').count(),1);
      await navigate(storePage,"valuation");
      await storePage.locator(".page-title").getByText("Location Stock",{exact:true}).waitFor();
      assert.equal(await storePage.locator(".topbar-project").isVisible(),true);
      await storePage.evaluate(()=>location.hash="#cash");
      await storePage.locator(".page-title").getByText("Cash Accounts",{exact:true}).waitFor();
      assert.equal(await storePage.locator(".topbar-project").isVisible(),false);
      assert.equal(await storePage.locator("#createButton").count(),0);
    }finally{await storePage.close();}

    assert.deepEqual(errors, []);
    process.stdout.write("Browser E2E PASS: login, project/site posting, persistence, mobile navigation.\n");
  } catch (error) {
    await page.screenshot({ path: "browser-e2e-failure.png", fullPage: true })
      .catch(() => {});
    throw error;
  } finally {
    await browser.close();
  }
}

run().catch(error => {
  process.stderr.write(String(error.stack || error) + "\n");
  process.exitCode = 1;
});
