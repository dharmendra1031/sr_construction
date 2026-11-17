(function (root) {
  "use strict";

  const api = root.SR_API;
  const contract = root.SR_API_CONTRACT;
  const money = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR" });
  const escape = value => String(value ?? "").replace(/[&<>"']/g, char =>
    ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[char]);

  let element, role, bankId = 0, banks = [], page = 1, version = 0;
  const today = () => {
    const date = new Date();
    return [date.getFullYear(), String(date.getMonth() + 1).padStart(2, "0"),
      String(date.getDate()).padStart(2, "0")].join("-");
  };
  const canPost = () => role === "Admin" || role === "Accountant";
  const selectedBank = () => banks.find(bank => bank.id === bankId);

  function notice(message, error = false) {
    const target = element.querySelector("#reconNotice");
    if (target) {
      target.className = error ? "alert alert-danger my-3" : "alert alert-info my-3";
      target.textContent = message;
      target.hidden = !message;
    }
  }

  async function loadBanks() {
    banks = [];
    let current = 1;
    let total;
    do {
      const response = await api.list("bank", {
        type: "Bank", active: true, page: current, pageSize: 100
      });
      banks.push(...response.items);
      total = response.total;
      current++;
    } while (banks.length < total);
    const selector = element.querySelector("#reconBank");
    selector.innerHTML = banks.length
      ? banks.map(bank => '<option value="' + bank.id + '">' +
          escape(bank.code + " · " + bank.name) + "</option>").join("")
      : '<option value="">No active bank account</option>';
    if (!banks.some(bank => bank.id === bankId))
      bankId = banks[0]?.id || 0;
    selector.value = bankId || "";
    element.querySelectorAll("[data-recon-write]").forEach(button => {
      button.disabled = !bankId;
    });
  }

  async function refresh() {
    const currentVersion = ++version;
    const result = element.querySelector("#reconResults");
    const summary = element.querySelector("#reconSummary");
    if (!bankId) {
      summary.textContent = "Select or create an active bank account.";
      result.textContent = "";
      return;
    }
    result.textContent = "Loading statement entries…";
    try {
      const [info, response] = await Promise.all([
        api.bankSummary(bankId),
        api.list("bankReconciliation", { bankAccountId: bankId, page, pageSize: 20 })
      ]);
      if (currentVersion !== version || location.hash !== "#bankReconciliation")
        return;
      const rows = contract.mapList("bankReconciliation", response).items;
      const statementBalance = info.statementBalance == null
        ? "Not recorded" : money.format(info.statementBalance);
      const difference = info.difference == null ? "—" : money.format(info.difference);
      summary.innerHTML =
        '<div class="d-flex flex-wrap gap-3">' +
        '<span>As of <strong>' + escape(info.closingDate || "latest posting") + '</strong></span>' +
        '<span>Bank closing: <strong>' + statementBalance + '</strong></span>' +
        '<span>Book balance: <strong>' + money.format(info.bookBalance) + '</strong></span>' +
        '<span>Difference: <strong>' + difference + '</strong></span>' +
        '<span>Unmatched bank: <strong>' + info.unmatchedStatementEntries + '</strong></span>' +
        '<span>Unmatched book: <strong>' + info.unmatchedBookEntries + '</strong></span>' +
        '<strong>' + (info.isReconciled ? "Reconciled" : "Not reconciled") + '</strong></div>' +
        '<p class="small text-secondary mt-2 mb-0">Matching does not move money or post a new bank transaction.</p>';
      result.innerHTML =
        '<div class="table-responsive"><table class="table table-hover align-middle small">' +
        '<thead><tr><th>Date</th><th>Bank reference</th><th>Direction</th>' +
        '<th class="text-end">Amount</th><th>Narration</th><th>Status</th><th>Action</th></tr></thead><tbody>' +
        (rows.length ? rows.map(item =>
          '<tr><td>' + escape(item.date) + '</td><td>' + escape(item.reference) +
          '</td><td>' + escape(item.direction) + '</td><td class="text-end">' +
          money.format(item.amount) + '</td><td>' + escape(item.description) +
          '</td><td>' + escape(item.status) + '</td><td>' +
          (item.status === "Unmatched" && canPost()
            ? '<button class="btn btn-outline-primary btn-sm" data-recon-match="' +
                item.id + '">Match</button>'
            : "—") + '</td></tr>').join("")
        : '<tr><td colspan="7" class="text-center py-4">No statement entries yet.</td></tr>') +
        '</tbody></table></div><div class="d-flex justify-content-end align-items-center gap-2">' +
        '<span class="small text-secondary">' + response.total + ' entries · Page ' + page + '</span>' +
        '<button class="btn btn-outline-secondary btn-sm" id="reconPrev" ' +
        (page <= 1 ? "disabled" : "") + '>Previous</button>' +
        '<button class="btn btn-outline-secondary btn-sm" id="reconNext" ' +
        (page * 20 >= response.total ? "disabled" : "") + '>Next</button></div>';
      result.querySelector("#reconPrev").addEventListener("click", () => {
        page--; refresh();
      });
      result.querySelector("#reconNext").addEventListener("click", () => {
        page++; refresh();
      });
      result.querySelectorAll("[data-recon-match]").forEach(button =>
        button.addEventListener("click", () => {
          const entry = rows.find(row => row.id === Number(button.dataset.reconMatch));
          if (entry) showMatchForm(entry);
        }));
    } catch (error) {
      if (currentVersion === version)
        result.textContent = error.message;
    }
  }

  function showForm(id) {
    element.querySelectorAll(".recon-form").forEach(form => form.hidden = true);
    const form = element.querySelector("#" + id);
    form.hidden = false;
    form.reset();
    const date = form.querySelector('input[type="date"]');
    if (date) {
      date.min = selectedBank()?.openingDate || "";
      date.value = today();
    }
    notice("");
    form.scrollIntoView({ block: "nearest", behavior: "smooth" });
  }

  async function showMatchForm(entry) {
    showForm("reconMatchForm");
    const form = element.querySelector("#reconMatchForm");
    form.dataset.entryId = entry.id;
    const choices = form.querySelector("#reconCandidates");
    const submit = form.querySelector('[type="submit"]');
    form.querySelector("#reconMatchInfo").textContent =
      entry.reference + " · " + money.format(entry.amount) + " · " + entry.direction;
    submit.disabled = true;
    choices.innerHTML = '<option value="">Loading book transactions…</option>';
    try {
      const candidates = await api.bankCandidates(entry.id);
      if (form.dataset.entryId !== String(entry.id) || form.hidden) return;
      choices.innerHTML = '<option value="">Select existing book transaction</option>' +
        candidates.map(item => '<option value="' +
          escape(item.sourceKind + ":" + item.sourceId) + '">' +
          escape(item.date + " · " + item.reference + " · " + item.sourceKind) +
          " · " + money.format(item.amount) + '</option>').join("");
      submit.disabled = !candidates.length;
      if (!candidates.length)
        notice("No book transaction has the same bank account, amount and direction.", true);
    } catch (error) {
      notice(error.message, true);
    }
  }

  async function save(form, operation) {
    const submit = form.querySelector('[type="submit"]');
    submit.disabled = true;
    notice("");
    try {
      const fields = Object.fromEntries(new FormData(form));
      if (operation === "entry") {
        await api.save("bankReconciliation", contract.createRequest("bankReconciliation",
          { ...fields, bankAccountId: bankId }));
      } else if (operation === "closing") {
        await api.bankClosing(bankId, fields.closingDate, Number(fields.closingBalance));
      } else if (operation === "match") {
        const parts = fields.source.split(":");
        if (parts.length !== 2) throw new Error("Select a book transaction.");
        await api.bankMatch(Number(form.dataset.entryId), parts[0], Number(parts[1]));
      }
      form.hidden = true;
      notice(operation === "entry" ? "Statement line added." :
        operation === "closing" ? "Bank closing balance recorded." :
          "Bank statement entry matched.");
      await refresh();
    } catch (error) {
      notice(error.message, true);
    } finally {
      submit.disabled = false;
    }
  }

  async function mount(container, user) {
    element = container;
    role = user.role;
    page = 1;
    version++;
    element.innerHTML =
      '<div class="page-head"><div><div class="section-eyebrow">Accounts</div>' +
      '<h1 class="page-title">Bank Reconciliation</h1><p class="page-subtitle">' +
      'Compare actual bank statements with posted transactions. Reconciliation never changes the ledger.' +
      '</p></div></div><section class="panel p-4">' +
      '<div class="d-flex flex-wrap align-items-end gap-2 mb-3">' +
      '<label class="small flex-grow-1" style="max-width:360px">Bank account' +
      '<select class="form-select mt-1" id="reconBank"><option>Loading…</option></select></label>' +
      (canPost() ? '<button type="button" class="btn btn-primary" id="reconAdd" data-recon-write>Add bank statement line</button>' : "") +
      (role === "Admin" ? '<button type="button" class="btn btn-outline-primary" id="reconClose" data-recon-write>Record closing balance</button>' : "") +
      '</div><div id="reconNotice" hidden></div><div id="reconSummary" class="mb-3 small"></div>' +
      (canPost() ?
        '<form class="recon-form border rounded p-3 mb-3" id="reconEntryForm" hidden>' +
        '<h2 class="h6">Add statement line</h2><p class="small text-secondary">Use a unique bank UTR/reference. This is not a cash movement.</p>' +
        '<div class="row g-2">' +
        '<label class="col-md-3">Date<input class="form-control" type="date" name="transactionDate" required></label>' +
        '<label class="col-md-3">Direction<select class="form-select" name="direction"><option value="In">Money in</option><option value="Out">Money out</option></select></label>' +
        '<label class="col-md-3">Amount<input class="form-control" name="amount" type="number" min="0.01" step="0.01" required></label>' +
        '<label class="col-md-3">Bank reference<input class="form-control" name="reference" maxlength="100" required></label>' +
        '<label class="col-12">Narration<textarea class="form-control" name="description" maxlength="300" rows="2"></textarea></label>' +
        '</div><div class="d-flex gap-2 mt-3"><button class="btn btn-primary" type="submit">Save statement line</button>' +
        '<button class="btn btn-outline-secondary" type="button" data-cancel>Cancel</button></div></form>' +
        '<form class="recon-form border rounded p-3 mb-3" id="reconMatchForm" hidden>' +
        '<h2 class="h6">Match with book transaction</h2><p class="small" id="reconMatchInfo"></p>' +
        '<label class="form-label">Eligible recorded transaction' +
        '<select id="reconCandidates" class="form-select" name="source" required></select></label>' +
        '<p class="small text-secondary mt-2">Check reference and date. One book posting can be matched only once.</p>' +
        '<div class="d-flex gap-2"><button class="btn btn-primary" type="submit">Confirm match</button>' +
        '<button class="btn btn-outline-secondary" type="button" data-cancel>Cancel</button></div></form>' : "") +
      (role === "Admin" ?
        '<form class="recon-form border rounded p-3 mb-3" id="reconClosingForm" hidden>' +
        '<h2 class="h6">Bank statement closing balance</h2>' +
        '<p class="small text-secondary">Enter the balance printed on the statement for this date. This cannot post money.</p>' +
        '<div class="row g-2"><label class="col-md-6">Statement closing date' +
        '<input class="form-control" type="date" name="closingDate" required></label>' +
        '<label class="col-md-6">Closing balance<input class="form-control" name="closingBalance" type="number" min="0" step="0.01" required></label></div>' +
        '<div class="d-flex gap-2 mt-3"><button class="btn btn-primary" type="submit">Record closing balance</button>' +
        '<button class="btn btn-outline-secondary" type="button" data-cancel>Cancel</button></div></form>' : "") +
      '<div id="reconResults"></div></section>';
    element.querySelector("#reconBank").addEventListener("change", event => {
      bankId = Number(event.target.value) || 0;
      page = 1;
      element.querySelectorAll(".recon-form").forEach(form => form.hidden = true);
      refresh();
    });
    element.querySelector("#reconAdd")?.addEventListener("click", () => showForm("reconEntryForm"));
    element.querySelector("#reconClose")?.addEventListener("click", () => showForm("reconClosingForm"));
    element.querySelectorAll("[data-cancel]").forEach(button =>
      button.addEventListener("click", () => button.closest("form").hidden = true));
    for (const [id, operation] of [
      ["reconEntryForm", "entry"], ["reconMatchForm", "match"], ["reconClosingForm", "closing"]
    ]) {
      element.querySelector("#" + id)?.addEventListener("submit", event => {
        event.preventDefault();
        save(event.currentTarget, operation);
      });
    }
    try {
      await loadBanks();
      if (location.hash === "#bankReconciliation") await refresh();
    } catch (error) {
      notice(error.message, true);
    }
  }

  root.SR_BANK_RECONCILIATION = { mount };
})(window);
