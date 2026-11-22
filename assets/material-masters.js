/* The four supporting Material Master catalogs share one hierarchy and one UOM table. */
(function (root) {
  "use strict";
  const api = root.SR_API;
  const escape = value => String(value ?? "").replace(/[&<>"']/g, ch =>
    ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[ch]);
  const types = ["Group", "Subgroup", "Category", "Unit"];
  const typeNames = { Group: "Groups", Subgroup: "Subgroups", Category: "Categories", Unit: "Units" };
  let panel = null, writable = false, currentType = "Group", search = "";
  let classes = [], units = [], requestToken = 0;

  async function readAll(screen) {
    let page = 1, rows = [], total = 0;
    do {
      const result = await api.list(screen, { page, pageSize: 100 });
      if (!Array.isArray(result.items) || !Number.isInteger(result.total))
        throw new Error("Invalid material master response.");
      rows.push(...result.items);
      total = result.total;
      if (total > rows.length && result.items.length === 0)
        throw new Error("Incomplete material master response.");
      page++;
    } while (rows.length < total);
    return rows;
  }

  async function reload() {
    [classes, units] = await Promise.all([
      readAll("classifications"), readAll("units")
    ]);
  }

  function find(id) { return classes.find(row => row.id === Number(id)); }
  function active(level, parentId = null) {
    return classes.filter(row => row.level === level && row.isActive &&
      (parentId === null || row.parentId === Number(parentId)));
  }
  function options(rows, placeholder, selected = null) {
    return '<option value="">' + escape(placeholder) + '</option>' +
      rows.map(row => '<option value="' + row.id + '"' +
        (Number(selected) === row.id ? " selected" : "") + '>' +
        escape(row.code + " · " + row.name) + '</option>').join("");
  }
  function status(message, isError = false) {
    const node = panel?.querySelector("#catalogNotice");
    if (!node) return;
    node.className = isError ? "small text-danger mt-2" : "small text-success mt-2";
    node.textContent = message;
  }

  function currentRows() {
    return currentType === "Unit" ? units : classes.filter(row => row.level === currentType);
  }
  function renderRows() {
    const target = panel?.querySelector("#catalogRows");
    if (!target) return;
    const q = search.trim().toLowerCase();
    const rows = currentRows().filter(row => !q ||
      [row.code, row.name, row.symbol, find(row.parentId)?.name]
        .some(value => String(value ?? "").toLowerCase().includes(q)));
    target.innerHTML =
      '<div class="table-responsive"><table class="table table-sm align-middle mb-0">' +
      '<thead><tr><th>Code</th><th>Name</th><th>' +
      (currentType === "Unit" ? "Symbol / type" : "Parent") +
      '</th><th>Status</th>' + (writable ? '<th>Actions</th>' : "") +
      '</tr></thead><tbody>' + (rows.length ? rows.map(row =>
        '<tr><td>' + escape(row.code) + '</td><td>' + escape(row.name) +
        '</td><td>' + escape(currentType === "Unit" ?
          row.symbol + " · " + row.unitType : (find(row.parentId)?.name || "—")) +
        '</td><td>' + (row.isActive ? "Active" : "Inactive") + '</td>' +
        (writable ? '<td class="text-nowrap"><button type="button" class="btn btn-sm btn-outline-primary me-1" data-catalog-edit="' +
          row.id + '">Edit</button><button type="button" class="btn btn-sm btn-outline-secondary" data-catalog-status="' +
          row.id + '">' + (row.isActive ? "Deactivate" : "Activate") + '</button></td>' : "") +
        '</tr>').join("") : '<tr><td colspan="5" class="text-secondary py-3">No ' +
        escape(typeNames[currentType].toLowerCase()) + ' found.</td></tr>') +
      '</tbody></table></div>';
  }

  function render() {
    if (!panel?.isConnected || location.hash !== "#items") return;
    panel.innerHTML =
      '<div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">' +
      '<div><h2 class="h6 mb-1">Material classification & unit masters</h2>' +
      '<p class="small text-secondary mb-0">Group → Subgroup → Category → Material. Units are independent.</p></div>' +
      (writable ? '<button type="button" class="btn btn-sm btn-primary" id="catalogAdd">Add ' +
        escape(currentType.toLowerCase()) + '</button>' : "") + '</div>' +
      '<div class="d-flex flex-wrap gap-2 mb-3" role="group" aria-label="Material master type">' +
      types.map(type => '<button type="button" class="btn btn-sm ' +
        (type === currentType ? "btn-primary" : "btn-outline-secondary") +
        '" data-catalog-tab="' + type + '">' + typeNames[type] + '</button>').join("") +
      '</div><label class="form-label" for="catalogSearch">Search this master</label>' +
      '<input class="form-control form-control-sm mb-2" id="catalogSearch" type="search" placeholder="Code or name" value="' +
      escape(search) + '"><div id="catalogEditor"></div><div id="catalogNotice" role="status"></div>' +
      '<div id="catalogRows" class="mt-2"></div>';
    panel.querySelector("#catalogSearch").addEventListener("input", event => {
      search = event.target.value;
      renderRows();
    });
    renderRows();
  }

  function editor(id = null) {
    if (!writable) return;
    const row = currentRows().find(x => x.id === Number(id)) || null;
    const target = panel.querySelector("#catalogEditor");
    const parentLevel = currentType === "Subgroup" ? "Group" :
      currentType === "Category" ? "Subgroup" : null;
    const parents = parentLevel ? classes.filter(item =>
      item.level === parentLevel &&
      (item.isActive || item.id === row?.parentId)) : [];
    if (parentLevel && !parents.length) {
      status("Create an active " + parentLevel.toLowerCase() + " first.", true);
      return;
    }
    const parent = parentLevel ?
      '<label class="form-label" for="catalogParent">Parent ' + parentLevel +
      '</label><select class="form-select" name="parentId" id="catalogParent" required' +
      (row ? " disabled" : "") + '>' +
      options(parents, "Select " + parentLevel.toLowerCase(), row?.parentId) +
      '</select>' : "";
    const extra = currentType === "Unit" ?
      '<div class="col-sm-6"><label class="form-label" for="catalogSymbol">Symbol</label>' +
      '<input class="form-control" id="catalogSymbol" name="symbol" maxlength="20" required value="' +
      escape(row?.symbol || "") + '"></div><div class="col-sm-6"><label class="form-label" for="catalogUnitType">Unit type</label>' +
      '<select class="form-select" id="catalogUnitType" name="unitType" required>' +
      '<option value="">Select type</option>' +
      ["Weight", "Length", "Area", "Volume", "Count", "Other"].map(t =>
        '<option value="' + t + '"' + (t === row?.unitType ? " selected" : "") +
        '>' + t + '</option>').join("") + '</select></div>' : "";
    target.innerHTML =
      '<form id="catalogForm" class="border rounded p-3 mb-3">' +
      '<h3 class="h6 mb-3">' + (row ? "Edit " : "New ") + escape(currentType) + '</h3>' +
      '<div class="row g-2"><div class="col-sm-6"><label class="form-label" for="catalogCode">Code</label>' +
      '<input class="form-control" name="code" id="catalogCode" maxlength="30" required value="' +
      escape(row?.code || "") + '"></div><div class="col-sm-6">' +
      '<label class="form-label" for="catalogName">Name</label>' +
      '<input class="form-control" name="name" id="catalogName" maxlength="' +
      "80" + '" required value="' +
      escape(row?.name || "") + '"></div>' +
      (parent ? '<div class="col-12">' + parent + '</div>' : "") + extra +
      '</div><div class="d-flex gap-2 mt-3">' +
      '<button class="btn btn-primary btn-sm" type="submit">Save</button>' +
      '<button class="btn btn-outline-secondary btn-sm" type="button" id="catalogCancel">Cancel</button>' +
      '</div></form>';
    const form = target.querySelector("#catalogForm");
    target.querySelector("#catalogCancel").addEventListener("click", () => target.replaceChildren());
    form.addEventListener("submit", async event => {
      event.preventDefault();
      const submit = form.querySelector('[type="submit"]');
      submit.disabled = true;
      const editingType = currentType;
      try {
        const values = Object.fromEntries(new FormData(form));
        const unit = editingType === "Unit";
        const body = unit ?
          { code: values.code, name: values.name, symbol: values.symbol, unitType: values.unitType } :
          { code: values.code, name: values.name, level: editingType,
            parentId: row ? row.parentId : (parentLevel ? Number(values.parentId) : null) };
        await api.save(unit ? "units" : "classifications", body, row?.id);
        await reload();
        render();
        status(typeNames[editingType] + " saved.");
      } catch (error) {
        status(error.message, true);
        submit.disabled = false;
      }
    });
    form.querySelector("#catalogCode").focus();
  }

  async function mount(target, user) {
    panel = target;
    writable = ["Admin", "ProjectManager"].includes(user?.role);
    currentType = "Group";
    search = "";
    const token = ++requestToken;
    target.innerHTML = '<p class="text-secondary mb-0">Loading material masters…</p>';
    target.addEventListener("click", async event => {
      const tab = event.target.closest("[data-catalog-tab]");
      if (tab) {
        currentType = tab.dataset.catalogTab;
        search = "";
        render();
        return;
      }
      if (event.target.closest("#catalogAdd")) { editor(); return; }
      const edit = event.target.closest("[data-catalog-edit]");
      if (edit) { editor(edit.dataset.catalogEdit); return; }
      const change = event.target.closest("[data-catalog-status]");
      if (!change || !writable) return;
      const row = currentRows().find(x => x.id === Number(change.dataset.catalogStatus));
      if (!row) return;
      change.disabled = true;
      try {
        await api.setStatus(currentType === "Unit" ? "units" : "classifications",
          row.id, !row.isActive);
        await reload();
        render();
        status("Status updated.");
      } catch (error) {
        status(error.message, true);
        change.disabled = false;
      }
    });
    try {
      await reload();
      if (token === requestToken && panel === target && target.isConnected) render();
    } catch (error) {
      if (token === requestToken && panel === target) target.textContent = error.message;
    }
  }

  async function prepareForm(form, row) {
    const fields = form.querySelector("#recordFormFields");
    const originalGroup = fields.querySelector("#field_group");
    const submit = form.querySelector('[type="submit"]');
    const [allClasses, allUnits] = await Promise.all([
      readAll("classifications"), readAll("units")
    ]);
    if (fields.querySelector("#field_group") !== originalGroup ||
        !originalGroup?.isConnected ||
        !["show","showing"].some(cls=>document.getElementById("recordDrawer").classList.contains(cls)) ||
        location.hash !== "#items") return;
    const byId = id => allClasses.find(item => item.id === Number(id));
    const activeClass = (level, parent) => allClasses.filter(item => item.isActive &&
      item.level === level && (parent === null || item.parentId === Number(parent)));
    const cat = byId(row?.categoryId);
    const subgroup = byId(cat?.parentId);
    const group = byId(subgroup?.parentId);
    const g = form.elements.namedItem("group");
    const sg = form.elements.namedItem("subgroup");
    const c = form.elements.namedItem("categoryId");
    const u = form.elements.namedItem("unitId");
    const assign = (select, rows, placeholder, selected) => {
      select.innerHTML = options(rows, placeholder, selected);
      select.disabled = false;
    };
    fields.insertAdjacentHTML("beforeend",
      '<input type="hidden" name="category"><input type="hidden" name="unit">');
    const sync = () => {
      form.elements.namedItem("category").value = byId(c.value)?.name || "";
      form.elements.namedItem("unit").value =
        allUnits.find(item => item.id === Number(u.value))?.code || "";
    };
    const updateCategories = selected => {
      assign(c, activeClass("Category", Number(sg.value) || -1),
        "Select category", selected);
      sync();
    };
    const updateSubgroups = (selectedSub, selectedCat) => {
      assign(sg, activeClass("Subgroup", Number(g.value) || -1),
        "Select subgroup", selectedSub);
      updateCategories(selectedCat);
    };
    assign(g, activeClass("Group", null), "Select group", group?.id);
    updateSubgroups(subgroup?.id, cat?.id);
    assign(u, allUnits.filter(item => item.isActive), "Select unit", row?.unitId);
    sync();
    g.addEventListener("change", () => updateSubgroups(null, null));
    sg.addEventListener("change", () => updateCategories(null));
    c.addEventListener("change", sync);
    u.addEventListener("change", sync);
    const availableCategories = allClasses.some(category => {
      if (!category.isActive || category.level !== "Category") return false;
      const parent = byId(category.parentId);
      const ancestor = byId(parent?.parentId);
      return parent?.isActive && parent.level === "Subgroup" &&
        ancestor?.isActive && ancestor.level === "Group";
    });
    const missing = !availableCategories || !allUnits.some(item => item.isActive);
    if (row && (!row.categoryId || !row.unitId))
      fields.insertAdjacentHTML("beforeend",
        '<p class="small text-secondary mb-0">Legacy material: ' +
        escape(row.category) + ' / ' + escape(row.unit) +
        '. Select matching managed category and unit before saving; posted stock quantities are not converted.</p>');
    if (row)
      fields.insertAdjacentHTML("beforeend",
        '<p class="small text-secondary mb-0">Base unit cannot be changed after stock has been posted. Unit selection does not convert quantities.</p>');
    if (missing)
      fields.insertAdjacentHTML("beforeend",
        '<p class="small text-danger mb-0">Create an active Group, Subgroup, Category and Unit above first.</p>');
    submit.disabled = missing;
  }

  root.SR_MATERIAL_MASTERS = { mount, prepareForm };
})(window);
