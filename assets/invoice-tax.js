(function (root) {
  "use strict";
  if (!root.SR_DATA?.taxEnabled) return;

  const api = root.SR_API;
  const contract = root.SR_API_CONTRACT;
  const currency = new Intl.NumberFormat("en-IN", {
    style: "currency", currency: "INR", minimumFractionDigits: 2
  });
  const escape = value => String(value ?? "").replace(/[&<>"']/g, c =>
    ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

  let panel, user, page = 1, source = null, preview = null, version = 0;
  let pendingDocument = null;
  const isAdmin = () => user?.role === "Admin";
  const canPreview = () => ["Admin", "Accountant"].includes(user?.role);

  function message(value, error = false) {
    const target = panel.querySelector("#taxMessage");
    target.className = error ? "alert alert-danger my-3" : "alert alert-info my-3";
    target.textContent = value || "";
    target.hidden = !value;
  }

  async function loadRegister() {
    const token = ++version;
    const type = panel.querySelector("#taxType").value;
    const fromDate = panel.querySelector("#taxFrom").value;
    const toDate = panel.querySelector("#taxTo").value;
    const filters = { documentType: type, fromDate, toDate };
    const result = panel.querySelector("#taxRows");
    result.textContent = "Loading tax register…";
    try {
      const [summary, listing, adjustments, withholding] = await Promise.all([
        api.taxSummary(filters),
        api.list("taxRegister", { ...filters, page, pageSize: 20 }),
        api.taxAdjustmentSummary(), api.tdsSummary()
      ]);
      if (token !== version || location.hash !== "#taxRegister") return;
      const rows = contract.mapList("taxRegister", listing).items;
      panel.querySelector("#taxTotals").innerHTML =
        '<section class="border rounded p-3 mb-2" aria-label="Filtered invoice tax figures">' +
        '<h2 class="h6 mb-1">Filtered invoice totals</h2>' +
        '<p class="small text-secondary mb-2">Document: '+escape(type||"All")+
        ' · From: '+escape(fromDate||"Any")+' · To: '+escape(toDate||"Any")+
        '. Amounts below reflect only these invoice filters, before all-time adjustments.</p>' +
        '<div class="d-flex flex-wrap gap-3 small">' +
        '<span>Invoices <strong>' + summary.documents + '</strong></span>' +
        '<span>Taxable <strong>' + currency.format(summary.taxableAmount) + '</strong></span>' +
        '<span>CGST <strong>' + currency.format(summary.cgst) + '</strong></span>' +
        '<span>SGST <strong>' + currency.format(summary.sgst) + '</strong></span>' +
        '<span>IGST <strong>' + currency.format(summary.igst) + '</strong></span>' +
        '<span>Purchase GST (ITC unverified) <strong>' + currency.format(summary.purchaseGst) + '</strong></span>' +
        '<span>RA output GST <strong>' + currency.format(summary.outputGst) + '</strong></span>' +
        '<span>Gross GST (not net payable) <strong>' + currency.format(summary.gstTotal) + '</strong></span>' +
        '<span>Estimated TDS <strong>' + currency.format(summary.estimatedTds) + '</strong></span>' +
        '</div></section>' +
        '<section class="border rounded p-3" aria-label="All-time adjustments and withholding">' +
        '<h2 class="h6 mb-1">All-time adjustments and TDS withholding</h2>' +
        '<p class="small text-secondary mb-2">These figures are not restricted by the document/date filters above; do not subtract them from filtered invoice totals.</p>' +
        '<div class="d-flex flex-wrap gap-3 small">' +
        '<span>All-time Purchase GST reductions <strong>' +
        currency.format(adjustments.purchaseCgstReductions +
          adjustments.purchaseSgstReductions + adjustments.purchaseIgstReductions) + '</strong></span>' +
        '<span>All-time Output GST reductions <strong>' +
        currency.format(adjustments.outputCgstReductions +
          adjustments.outputSgstReductions + adjustments.outputIgstReductions) + '</strong></span>' +
        '<span>TDS withheld, government deposit pending <strong>' +
        currency.format(withholding.pendingGovernmentDeposit) + '</strong></span></div></section>';
      result.innerHTML =
        '<div class="table-responsive"><table class="table table-striped table-sm">' +
        '<thead><tr><th>Date</th><th>Invoice</th><th>Type</th><th class="text-end">Base</th>' +
        '<th class="text-end">CGST</th><th class="text-end">SGST</th><th class="text-end">IGST</th>' +
        '<th class="text-end">Gross</th><th class="text-end">Est. TDS</th><th></th></tr></thead><tbody>' +
        (rows.length ? rows.map(row =>
          '<tr><td>' + escape(row.date) + '</td><td>' + escape(row.number) +
          '</td><td>' + escape(row.type) + '</td><td class="text-end">' +
          currency.format(row.base) + '</td><td class="text-end">' +
          currency.format(row.cgst) + '</td><td class="text-end">' +
          currency.format(row.sgst) + '</td><td class="text-end">' +
          currency.format(row.igst) + '</td><td class="text-end">' +
          currency.format(row.gross) + '</td><td class="text-end">' +
          currency.format(row.tds) + '</td><td><button class="btn btn-outline-primary btn-sm" data-tax-id="' +
          row.id + '">View</button></td></tr>').join("") :
          '<tr><td colspan="10" class="text-center py-4">No tax postings.</td></tr>') +
        '</tbody></table></div><div class="d-flex gap-2 justify-content-end align-items-center">' +
        '<span>' + listing.total + ' records · Page ' + page + '</span>' +
        '<button class="btn btn-outline-secondary btn-sm" id="taxPrev" ' +
        (page <= 1 ? "disabled" : "") + '>Previous</button>' +
        '<button class="btn btn-outline-secondary btn-sm" id="taxNext" ' +
        (page * 20 >= listing.total ? "disabled" : "") + '>Next</button></div>';
      result.querySelector("#taxPrev").addEventListener("click", () => {
        page--; loadRegister();
      });
      result.querySelector("#taxNext").addEventListener("click", () => {
        page++; loadRegister();
      });
      result.querySelectorAll("[data-tax-id]").forEach(button =>
        button.addEventListener("click", async () => {
          try {
            const detail = await api.taxDetail(Number(button.dataset.taxId));
            showTaxResult(detail, "Posted tax details");
          } catch (error) {
            message(error.message, true);
          }
        }));
    } catch (error) {
      if (token === version) result.textContent = error.message;
    }
  }

  async function newPosting(prefill = null) {
    const form = panel.querySelector("#taxForm");
    form.hidden = false;
    form.reset();
    source = null;
    resetPreview();
    panel.querySelector("#taxInvoice").innerHTML =
      '<option value="">Search for an invoice first</option>';
    panel.querySelector("#taxLines").textContent = "";
    if (prefill) {
      form.elements.namedItem("documentType").value = prefill.type;
      form.elements.namedItem("search").value = prefill.number;
    }
    await findInvoices();
    if (prefill && panel.querySelector("#taxForm") === form) {
      const selector = form.elements.namedItem("documentId");
      if ([...selector.options].some(option => option.value === String(prefill.id))) {
        selector.value = String(prefill.id);
        selectInvoice();
      }
    }
    form.scrollIntoView({ block: "nearest", behavior: "smooth" });
  }

  function resetPreview() {
    preview = null;
    panel.querySelector("#taxPreviewResult").textContent = "";
    panel.querySelector("#taxActions").textContent = "";
    const postButton = panel.querySelector("#taxPost");
    if (postButton) postButton.disabled = true;
  }

  async function findInvoices() {
    const form = panel.querySelector("#taxForm");
    const type = form.elements.namedItem("documentType").value;
    const screen = type === "Purchase" ? "purchase" : "sales";
    const search = form.elements.namedItem("search").value.trim();
    const selector = form.elements.namedItem("documentId");
    selector.innerHTML = '<option value="">Loading…</option>';
    source = null;
    panel.querySelector("#taxLines").textContent = "";
    resetPreview();
    try {
      const result = await api.list(screen, { search, page: 1, pageSize: 100 });
      if (panel.querySelector("#taxForm") !== form ||
          form.elements.namedItem("documentType").value !== type) return;
      const items = result.items.filter(x =>
        x.status === (type === "Purchase" ? "Received" : "Issued"));
      selector.innerHTML = '<option value="">Select a posted invoice</option>' +
        items.map(x => '<option value="' + x.id + '">' +
          escape((x.invoiceNumber || x.billNumber) + " · " +
          (x.supplierName || x.projectName) + " · " + currency.format(x.amount)) +
          '</option>').join("");
      if (!items.length) message("No eligible invoices found. Search by invoice number.", true);
      form.dataset.sourceList = JSON.stringify(items);
    } catch (error) {
      selector.innerHTML = '<option value="">Cannot load invoices</option>';
      message(error.message, true);
    }
  }

  function selectInvoice() {
    const form = panel.querySelector("#taxForm");
    const id = Number(form.elements.namedItem("documentId").value);
    const items = JSON.parse(form.dataset.sourceList || "[]");
    source = items.find(item => item.id === id) || null;
    resetPreview();
    const container = panel.querySelector("#taxLines");
    if (!source) {
      container.textContent = "";
      return;
    }
    container.innerHTML =
      '<h3 class="h6 mt-3">Verify tax on every invoice line</h3>' +
      '<div class="table-responsive"><table class="table table-sm"><thead>' +
      '<tr><th>Item / work</th><th class="text-end">Taxable base</th><th>HSN / SAC</th><th>GST %</th></tr>' +
      '</thead><tbody>' + source.lines.map(line =>
        '<tr data-tax-line="' + line.id + '"><td>' +
        escape(line.materialName || line.description || "Invoice line") +
        '</td><td class="text-end">' + currency.format(line.amount) +
        '</td><td><input class="form-control form-control-sm" name="hsnSac" ' +
        'inputmode="numeric" pattern="[0-9]{4,8}" maxlength="8" required></td>' +
        '<td><input class="form-control form-control-sm" name="gstRate" ' +
        'type="number" min="0" max="40" step="0.001" placeholder="Rate" required></td></tr>').join("") +
      '</tbody></table></div><p class="small text-secondary">' +
      'Taxable base is derived from saved invoice lines; it cannot be typed over.</p>';
  }

  function requestData() {
    const form = panel.querySelector("#taxForm");
    if (!source || !form.reportValidity())
      throw new Error("Select an issued/received invoice and complete all tax fields.");
    return {
      documentType: form.elements.namedItem("documentType").value,
      documentId: source.id,
      taxMode: form.elements.namedItem("taxMode").value,
      sellerGstin: form.elements.namedItem("sellerGstin").value.trim(),
      buyerGstin: form.elements.namedItem("buyerGstin").value.trim(),
      sellerStateCode: form.elements.namedItem("sellerStateCode").value.trim(),
      placeOfSupplyStateCode: form.elements.namedItem("placeOfSupplyStateCode").value.trim(),
      tdsSection: form.elements.namedItem("tdsSection").value.trim(),
      tdsRate: Number(form.elements.namedItem("tdsRate").value),
      complianceConfirmed: form.elements.namedItem("complianceConfirmed").checked,
      lines: [...panel.querySelectorAll("[data-tax-line]")].map(row => ({
        sourceLineId: Number(row.dataset.taxLine),
        hsnSac: row.querySelector('[name="hsnSac"]').value.trim(),
        gstRate: Number(row.querySelector('[name="gstRate"]').value)
      }))
    };
  }

  function showTaxResult(value, title) {
    panel.querySelector("#taxPreviewResult").innerHTML =
      '<div class="border rounded p-3 mt-3"><h3 class="h6">' + escape(title) + '</h3>' +
      '<p class="small">' + escape(value.invoiceNumber) + ' · ' +
      escape(value.taxMode) + ' · ' + escape(value.invoiceDate) + '</p>' +
      '<div class="d-flex flex-wrap gap-3">' +
      '<span>Taxable <strong>' + currency.format(value.taxableAmount) + '</strong></span>' +
      '<span>CGST <strong>' + currency.format(value.cgst) + '</strong></span>' +
      '<span>SGST <strong>' + currency.format(value.sgst) + '</strong></span>' +
      '<span>IGST <strong>' + currency.format(value.igst) + '</strong></span>' +
      '<span>GST <strong>' + currency.format(value.gstTotal) + '</strong></span>' +
      '<span>Gross <strong>' + currency.format(value.invoiceTotal) + '</strong></span>' +
      '<span>Est. TDS <strong>' + currency.format(value.estimatedTds) + '</strong></span>' +
      '</div><p class="small text-secondary mt-2 mb-0">' +
      'This is a separate immutable tax register snapshot. Customer/supplier outstanding, payment allocation and ' +
      'statutory GST/TDS filing are not changed by this action.</p></div>';
    panel.querySelector("#taxActions").textContent = "";
    if (value.id)
      root.SR_TAX_ACTIONS?.render(panel, value, loadRegister);
  }

  async function previewTax() {
    message("");
    try {
      const data = requestData();
      const tax = await api.previewTax(data);
      preview = JSON.stringify(data);
      showTaxResult(tax, "Tax calculation preview");
      const postButton = panel.querySelector("#taxPost");
      if (postButton) {
        postButton.disabled = !isAdmin();
        if (!postButton.disabled) postButton.focus();
      }
    } catch (error) {
      resetPreview();
      message(error.message, true);
    }
  }

  async function postTax() {
    if (!isAdmin()) return;
    try {
      const data = requestData();
      if (JSON.stringify(data) !== preview)
        throw new Error("Invoice details changed. Preview tax again before posting.");
      if (!root.confirm("Post this tax snapshot permanently? This does not update outstanding or deduct TDS."))
        return;
      const response = await api.postTax(data);
      panel.querySelector("#taxForm").hidden = true;
      resetPreview();
      showTaxResult(response, "Tax posting saved");
      message("Tax snapshot posted. TDS remains an estimate, not a deduction.");
      page = 1;
      await loadRegister();
    } catch (error) {
      message(error.message, true);
    }
  }

  async function mount(container, account) {
    panel = container;
    user = account;
    page = 1;
    version++;
    panel.innerHTML =
      '<div class="page-head"><div><div class="section-eyebrow">Accounts</div>' +
      '<h1 class="page-title">GST / TDS Tax Register</h1>' +
      '<p class="page-subtitle">Tax posting foundation for received purchases and issued RA bills. ' +
      'Book balances and statutory filing remain separate.</p></div></div>' +
      '<section class="panel p-4">' +
      '<div class="d-flex flex-wrap gap-2 align-items-end mb-3">' +
      '<label class="small">Document type<select id="taxType" class="form-select form-select-sm">' +
      '<option value="">All</option><option value="Purchase">Purchase</option>' +
      '<option value="RaBill">RA Bill</option></select></label>' +
      '<label class="small">From<input id="taxFrom" type="date" class="form-control form-control-sm"></label>' +
      '<label class="small">To<input id="taxTo" type="date" class="form-control form-control-sm"></label>' +
      (canPreview() ? '<button id="taxNew" class="btn btn-primary ms-auto">Review tax posting</button>' : "") +
      '</div><div id="taxMessage" hidden></div><div id="taxTotals" class="mb-3"></div>' +
      (canPreview() ?
        '<form id="taxForm" class="border rounded p-3 mb-3" hidden>' +
        '<h2 class="h6">Verify invoice tax details</h2>' +
        '<p class="small text-secondary">Enter legally verified rates and HSN/SAC. Tax must not be posted on a draft. ' +
        'A preview is required before posting; Admin approval only.</p>' +
        '<div class="row g-2">' +
        '<label class="col-md-3">Source<select name="documentType" class="form-select" required>' +
        '<option value="Purchase">Received purchase</option><option value="RaBill">Issued RA bill</option></select></label>' +
        '<label class="col-md-5">Invoice search<input class="form-control" name="search" placeholder="Invoice number"></label>' +
        '<div class="col-md-4 d-flex align-items-end"><button type="button" id="taxFind" class="btn btn-outline-primary">Find invoices</button></div>' +
        '<label class="col-12">Invoice<select name="documentId" id="taxInvoice" class="form-select" required>' +
        '<option value="">Select</option></select></label>' +
        '<label class="col-md-4">Seller state code<input name="sellerStateCode" class="form-control" ' +
        'placeholder="09" pattern="[0-9]{2}" maxlength="2" required></label>' +
        '<label class="col-md-4">Place of supply state<input name="placeOfSupplyStateCode" class="form-control" ' +
        'placeholder="09" pattern="[0-9]{2}" maxlength="2" required></label>' +
        '<label class="col-md-4">Supply tax mode<select name="taxMode" class="form-select" required>' +
        '<option value="">Verify mode</option><option value="IntraState">Intra-state CGST + SGST</option>' +
        '<option value="InterState">Inter-state IGST</option><option value="Exempt">Exempt / zero tax</option></select></label>' +
        '<label class="col-md-6">Seller GSTIN (required unless exempt)<input name="sellerGstin" maxlength="15" class="form-control"></label>' +
        '<label class="col-md-6">Buyer GSTIN (if registered)<input name="buyerGstin" maxlength="15" class="form-control"></label>' +
        '<label class="col-md-4">Estimated TDS rate (%)<input type="number" min="0" max="30" step="0.001" name="tdsRate" value="0" class="form-control" required></label>' +
        '<label class="col-md-8">Applicable TDS provision (if rate &gt; 0)<input name="tdsSection" ' +
        'maxlength="60" placeholder="e.g. section 393(1), correct table item" class="form-control"></label>' +
        '</div><div id="taxLines"></div>' +
        '<label class="small d-block my-3"><input type="checkbox" class="form-check-input me-2" name="complianceConfirmed" required>' +
        'I verified tax classification, rates, place of supply and TDS applicability.</label>' +
        '<div class="d-flex gap-2"><button type="submit" id="taxPreview" class="btn btn-outline-primary">Preview calculation</button>' +
        (isAdmin() ? '<button type="button" id="taxPost" class="btn btn-primary" disabled>Post approved tax</button>' : "") +
        '<button type="button" id="taxCancel" class="btn btn-outline-secondary">Cancel</button></div>' +
        '</form>' : "") +
      '<div id="taxPreviewResult" class="mb-3"></div><div id="taxActions"></div>' +
      '<div id="taxRows"></div></section>';
    for (const id of ["taxType", "taxFrom", "taxTo"])
      panel.querySelector("#" + id).addEventListener("change", () => {
        page = 1;
        loadRegister();
      });
    panel.querySelector("#taxNew")?.addEventListener("click", () => newPosting());
    panel.querySelector("#taxFind")?.addEventListener("click", findInvoices);
    panel.querySelector("#taxInvoice")?.addEventListener("change", selectInvoice);
    panel.querySelector('#taxForm [name="documentType"]')
      ?.addEventListener("change", findInvoices);
    panel.querySelector("#taxForm")?.addEventListener("input", event => {
      if (event.target.id !== "taxPreview") resetPreview();
    });
    panel.querySelector("#taxForm")?.addEventListener("submit", event => {
      event.preventDefault();
      previewTax();
    });
    panel.querySelector("#taxPost")?.addEventListener("click", postTax);
    panel.querySelector("#taxCancel")?.addEventListener("click", () => {
      panel.querySelector("#taxForm").hidden = true;
      resetPreview();
    });
    await loadRegister();
    if (pendingDocument && canPreview()) {
      const selected = pendingDocument;
      pendingDocument = null;
      await newPosting(selected);
    }
  }

  function openDocument(type, id, number) {
    pendingDocument = { type, id, number };
    if (location.hash === "#taxRegister" && panel)
      newPosting(pendingDocument).then(() => { pendingDocument = null; });
    else
      location.hash = "#taxRegister";
  }

  root.SR_INVOICE_TAX = { mount, openDocument };
})(window);
