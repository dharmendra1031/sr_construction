(function (root) {
  "use strict";
  if (!root.SR_DATA?.taxEnabled) return;

  const api = root.SR_API;
  const money = new Intl.NumberFormat("en-IN", {
    style: "currency", currency: "INR", minimumFractionDigits: 2
  });
  const escape = value => String(value ?? "").replace(/[&<>"']/g, c =>
    ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

  async function render(panel, tax, refresh) {
    const host = panel.querySelector("#taxActions");
    if (!host || !tax.id) return;
    const purchase = tax.documentType === "Purchase";
    const sourceType = purchase ? "PurchaseReturn" : "SalesCreditNote";
    host.innerHTML =
      '<section class="border rounded p-3 mb-3">' +
      '<h3 class="h6">GST corrections and supplier TDS</h3>' +
      '<p class="small text-secondary">Tax reductions are separate from the original invoice. ' +
      'Recorded withholding reduces supplier payable, not bank cash. Government deposit is pending.</p>' +
      '<p class="small" id="taxActionStatus">Loading adjustments…</p>' +
      '<div id="taxActionHistory"></div>' +
      '<div class="d-flex flex-wrap gap-2 mb-2">' +
      '<button type="button" class="btn btn-outline-primary btn-sm" id="taxAdjustButton" hidden>Record credit/return GST</button>' +
      (purchase && tax.tdsRate > 0
        ? '<button type="button" class="btn btn-outline-secondary btn-sm" id="tdsButton" hidden>Withhold supplier TDS</button>'
        : "") + '</div>' +
      '<form id="taxAdjustForm" hidden>' +
      '<label class="form-label d-block">Credit / return<select name="sourceId" class="form-select" required></select></label>' +
      (purchase
        ? '<label class="form-label d-block">Supplier-issued credit note number' +
          '<input name="supplierCreditNoteNumber" class="form-control" maxlength="60" required></label>'
        : '<p class="small">Allocate the full pre-tax credit across the original tax lines:</p>' +
          '<div id="taxCreditAllocations"></div>' +
          '<label class="d-block small mb-2"><input type="checkbox" class="form-check-input me-2" ' +
          'name="recipientItcChecked" required>Recipient ITC was not taken or has been reversed.</label>') +
      '<label class="d-block small mb-3"><input type="checkbox" class="form-check-input me-2" ' +
      'name="complianceConfirmed" required>Original invoice, credit evidence and GST conditions verified.</label>' +
      '<button type="submit" class="btn btn-primary btn-sm me-2">Post tax adjustment</button>' +
      '<button type="button" class="btn btn-outline-secondary btn-sm" data-tax-cancel>Cancel</button>' +
      '</form>' +
      (purchase && tax.tdsRate > 0 ?
        '<form id="taxTdsForm" hidden>' +
        '<p class="small text-secondary">Confirm statutory threshold and deduction timing. ' +
        'This records withholding due to Government but does not submit a challan.</p>' +
        '<label class="form-label d-block">Deduction date<input name="deductionDate" type="date" class="form-control" required></label>' +
        '<label class="form-label d-block">Internal withholding reference<input name="reference" class="form-control" maxlength="100" required></label>' +
        '<label class="d-block small mb-3"><input type="checkbox" class="form-check-input me-2" ' +
        'name="complianceConfirmed" required>Rate, provision, triggering event and threshold verified.</label>' +
        '<button type="submit" class="btn btn-primary btn-sm me-2">Record TDS withholding</button>' +
        '<button type="button" class="btn btn-outline-secondary btn-sm" data-tax-cancel>Cancel</button>' +
        '</form>' : "") +
      '</section>';

    const status = host.querySelector("#taxActionStatus");
    const form = host.querySelector("#taxAdjustForm");
    const tdsForm = host.querySelector("#taxTdsForm");
    const selector = form.elements.namedItem("sourceId");
    let available = [];

    const load = async () => {
      try {
        const [adjustments, withholding, candidates] = await Promise.all([
          api.taxAdjustments(tax.id),
          purchase ? api.tdsWithholdings(tax.documentId) : Promise.resolve({ items: [] }),
          api.taxCreditSources(tax.documentType, tax.documentId)
        ]);
        if (!host.isConnected) return;
        const posted = new Set(adjustments.items.map(x => x.sourceId));
        available = candidates.items.filter(x => !posted.has(x.id));
        selector.innerHTML = '<option value="">Select credit or return</option>' +
          available.map(x => '<option value="' + x.id + '">' +
            escape((x.creditNumber || "RET-" + x.id) + " · " +
              money.format(x.amount)) + '</option>').join("");
        const existing = adjustments.items;
        host.querySelector("#taxActionHistory").innerHTML =
          '<p class="small mb-2">Recorded GST reductions: ' +
          existing.map(x => escape(x.sourceNumber) + " (" +
            money.format(x.cgst + x.sgst + x.igst) + ")").join(", ") +
          (existing.length ? "" : "None") + '</p>' +
          (withholding.items.length
            ? '<p class="small">TDS withheld: ' +
              money.format(withholding.items[0].amount) +
              ' (Government deposit not recorded)</p>' : "");
        host.querySelector("#taxAdjustButton").hidden = !available.length;
        if (tdsForm) {
          host.querySelector("#tdsButton").hidden = !!withholding.items.length;
        }
        status.textContent = "";
      } catch (error) {
        status.textContent = error.message;
      }
    };

    const hideForms = () => {
      form.hidden = true;
      if (tdsForm) tdsForm.hidden = true;
    };
    host.querySelectorAll("[data-tax-cancel]").forEach(button =>
      button.addEventListener("click", hideForms));
    host.querySelector("#taxAdjustButton").addEventListener("click", () => {
      hideForms();
      form.reset();
      form.hidden = false;
    });
    host.querySelector("#tdsButton")?.addEventListener("click", () => {
      hideForms();
      tdsForm.reset();
      tdsForm.elements.namedItem("deductionDate").value =
        new Date().toISOString().slice(0, 10);
      tdsForm.hidden = false;
    });

    if (!purchase) {
      host.querySelector("#taxCreditAllocations").innerHTML =
        tax.lines.map(x =>
          '<label class="form-label d-block small">' + escape(x.hsnSac) +
          ' · Base ' + money.format(x.taxableAmount) + ' · GST ' +
          x.gstRate + '%<input type="number" name="creditAmount" ' +
          'class="form-control" min="0" max="' + x.taxableAmount +
          '" step="0.01" data-source-line-id="' + x.sourceLineId +
          '" value="0" required></label>').join("");
    }
    form.addEventListener("submit", async event => {
      event.preventDefault();
      if (!form.reportValidity()) return;
      const sourceId = Number(selector.value);
      if (!sourceId) return;
      const lines = purchase ? [] :
        [...form.querySelectorAll("[data-source-line-id]")]
          .map(x => ({
            sourceLineId: Number(x.dataset.sourceLineId),
            taxableAmount: Number(x.value)
          }))
          .filter(x => x.taxableAmount > 0);
      const payload = {
        sourceType, sourceId, lines,
        supplierCreditNoteNumber: purchase
          ? form.elements.namedItem("supplierCreditNoteNumber").value.trim() : "",
        complianceConfirmed: form.elements.namedItem("complianceConfirmed").checked,
        recipientItcChecked: !purchase &&
          form.elements.namedItem("recipientItcChecked").checked
      };
      try {
        if (!root.confirm("Record verified GST credit adjustment? This does not file a GST return."))
          return;
        await api.postTaxAdjustment(payload);
        status.textContent = "GST adjustment posted and original tax snapshot preserved.";
        hideForms();
        await load();
        await refresh();
      } catch (error) {
        status.textContent = error.message;
      }
    });

    tdsForm?.addEventListener("submit", async event => {
      event.preventDefault();
      if (!tdsForm.reportValidity()) return;
      try {
        if (!root.confirm("Record supplier TDS liability? No cash is transferred."))
          return;
        await api.postSupplierTds({
          purchaseInvoiceId: tax.documentId,
          deductionDate: tdsForm.elements.namedItem("deductionDate").value,
          reference: tdsForm.elements.namedItem("reference").value.trim(),
          complianceConfirmed: tdsForm.elements.namedItem("complianceConfirmed").checked
        });
        status.textContent = "TDS withheld; government deposit remains pending.";
        hideForms();
        await load();
        await refresh();
      } catch (error) {
        status.textContent = error.message;
      }
    });
    await load();
  }

  root.SR_TAX_ACTIONS = { render };
})(window);
