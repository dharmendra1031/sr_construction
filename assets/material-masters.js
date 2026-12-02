/* The four supporting Material Master catalogs share one hierarchy and one UOM table. */
(function (root) {
  "use strict";
  const api = root.SR_API;
  const escape = value => String(value ?? "").replace(/[&<>"']/g, ch =>
    ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[ch]);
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

  function options(rows, placeholder, selected = null, label = row => row.code + " · " + row.name) {
    return '<option value="">' + escape(placeholder) + '</option>' +
      rows.map(row => '<option value="' + row.id + '"' +
        (Number(selected) === row.id ? " selected" : "") + '>' +
        escape(label(row)) + '</option>').join("");
  }
  async function mount(container, user, screen) {
    const currentType = screen.catalogType;
    const writable = ["Admin", "ProjectManager"].includes(user?.role);
    const endpoint = currentType === "Unit" ? "units" : "classifications";
    const detailLabel = { Unit: "Symbol / type", Subgroup: "Group", Category: "Subgroup" }[currentType];
    let search = "", groupFilter = "", classes = [], units = [], saving = false, editorDirty = false;
    const filterLevel = currentType === "Subgroup" ? "Group" : currentType === "Category" ? "Subgroup" : null;

    container.innerHTML =
      '<div class="page-head"><div><div class="section-eyebrow">Inventory</div>' +
      '<h1 class="page-title">' + escape(screen.title) + '</h1>' +
      '<p class="page-subtitle">' + escape(screen.subtitle) + '</p></div>' +
      (writable ? '<div class="page-actions"><button type="button" class="btn btn-primary" id="catalogAdd" disabled>' +
        escape(screen.action) + '</button></div>' : "") +
      '</div><section class="panel p-3" id="materialMasterPanel">' +
      '<div id="catalogNotice" role="status">Loading records&hellip;</div></section>';
    const panel = container.querySelector("#materialMasterPanel");

    async function reload() {
      const rows = await readAll(endpoint);
      if (currentType === "Unit") units = rows;
      else classes = rows;
    }

    function find(id) { return classes.find(row => row.id === Number(id)); }
    function parentLabel(row) {
      const group = row.level === "Subgroup" ? find(row.parentId) : null;
      return (group ? group.name + " / " : "") + row.code + " · " + row.name;
    }
    function discardEditor() {
      return !editorDirty || root.confirm("Discard unsaved material master changes?");
    }

    function status(message, isError = false) {
      const node = panel?.querySelector("#catalogNotice");
      if (!panel.isConnected || !node) return;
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
      const rows = currentRows().filter(row => (!groupFilter || row.parentId === Number(groupFilter)) && (!q ||
        [row.code, row.name, row.symbol, find(row.parentId)?.name, find(find(row.parentId)?.parentId)?.name]
          .some(value => String(value ?? "").toLowerCase().includes(q))));
      target.innerHTML =
        '<div class="table-responsive" tabindex="0" role="region" aria-label="' + escape(screen.title) + ' table"><table class="table table-sm align-middle mb-0">' +
        '<thead><tr><th>Code</th><th>Name</th>' +
        (detailLabel ? '<th>' + detailLabel + '</th>' : '') + '<th>Status</th>' + (writable ? '<th>Actions</th>' : "") +
        '</tr></thead><tbody>' + (rows.length ? rows.map(row =>
          '<tr><td>' + escape(row.code) + '</td><td>' + escape(row.name) +
          '</td>' + (detailLabel ? '<td>' + escape(currentType === "Unit" ?
            row.symbol + " · " + row.unitType : (find(row.parentId) ? parentLabel(find(row.parentId)) : "—")) +
          '</td>' : '') + '<td><span class="status ' + (row.isActive ? 'active">Active' : 'inactive">Inactive') + '</span></td>' +
          (writable ? '<td class="text-nowrap"><button type="button" class="btn btn-sm btn-outline-primary me-1" data-catalog-edit="' +
            row.id + '">Edit</button><button type="button" class="btn btn-sm btn-outline-secondary" data-catalog-status="' +
            row.id + '">' + (row.isActive ? "Deactivate" : "Activate") + '</button></td>' : "") +
          '</tr>').join("") : '<tr><td colspan="' + (3 + Number(Boolean(detailLabel)) + Number(writable)) +
          '" class="text-secondary py-3">' +
          (q || groupFilter ? "No matching records." : "No records yet.") + '</td></tr>') +
        '</tbody></table></div>';
    }

    function render() {
      if (!panel.isConnected) return;
      container.querySelector("#catalogAdd")?.removeAttribute("disabled");
      const groupControl = filterLevel ?
        '<div class="col-sm-5"><label class="form-label" for="catalogGroupFilter">' + filterLevel + '</label>' +
        '<select class="form-select form-select-sm" id="catalogGroupFilter">' +
        options(classes.filter(row => row.level === filterLevel), "All " + filterLevel.toLowerCase() + "s", groupFilter, parentLabel) +
        '</select></div>' : "";
      panel.innerHTML =
        '<div class="row g-2 mb-3"><div class="col-sm-5">' +
        '<label class="form-label" for="catalogSearch">Search</label>' +
        '<input class="form-control form-control-sm" id="catalogSearch" type="search" placeholder="Code or name" value="' +
        escape(search) + '"></div>' + groupControl +
        '</div><div id="catalogEditor"></div><div id="catalogNotice" role="status"></div>' +
        '<div id="catalogRows"></div>';
      panel.querySelector("#catalogGroupFilter")?.addEventListener("change", event => {
        groupFilter = event.target.value;
        renderRows();
      });
      panel.querySelector("#catalogSearch").addEventListener("input", event => {
        search = event.target.value;
        renderRows();
      });
      renderRows();
    }

    function editor(id = null) {
      if (!writable || saving || !discardEditor()) return;
      editorDirty = false;
      const row = currentRows().find(x => x.id === Number(id)) || null;
      const target = panel.querySelector("#catalogEditor");
      const parentLevel = currentType === "Subgroup" ? "Group" :
        currentType === "Category" ? "Subgroup" : null;
      const parents = parentLevel ? classes.filter(item =>
        item.level === parentLevel &&
        (item.isActive || item.id === row?.parentId)) : [];
      if (parentLevel && !parents.length) {
        target.replaceChildren();
        status("Create an active " + parentLevel.toLowerCase() + " first.", true);
        const link = document.createElement("a");
        link.href = parentLevel === "Group" ? "#materialGroups" : "#materialSubgroups";
        link.textContent = "Open " + parentLevel.toLowerCase() + " master";
        link.className = "ms-2";
        panel.querySelector("#catalogNotice").append(link);
        return;
      }
      const parent = parentLevel ?
        '<label class="form-label" for="catalogParent">Parent ' + parentLevel +
        '</label><select class="form-select" name="parentId" id="catalogParent" required' +
        (row ? " disabled" : "") + '>' +
        options(parents, "Select " + parentLevel.toLowerCase(), row?.parentId ?? groupFilter, parentLabel) +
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
        '<h2 class="h6 mb-3">' + (row ? "Edit " : "New ") + escape(currentType) + '</h2>' +
        '<div class="row g-2"><div class="col-sm-6"><label class="form-label" for="catalogCode">Code</label>' +
        '<input class="form-control" name="code" id="catalogCode" maxlength="30" required value="' +
        escape(row?.code || "") + '"></div><div class="col-sm-6">' +
        '<label class="form-label" for="catalogName">Name</label>' +
        '<input class="form-control" name="name" id="catalogName" maxlength="80" required value="' +
        escape(row?.name || "") + '"></div>' +
        (parent ? '<div class="col-12">' + parent + '</div>' : "") + extra +
        '</div><div class="d-flex gap-2 mt-3">' +
        '<button class="btn btn-primary btn-sm" type="submit">Save</button>' +
        '<button class="btn btn-outline-secondary btn-sm" type="button" id="catalogCancel">Cancel</button>' +
        '</div></form>';
      const form = target.querySelector("#catalogForm");
      form.addEventListener("input", () => { editorDirty = true; });
      form.addEventListener("change", () => { editorDirty = true; });
      target.querySelector("#catalogCancel").addEventListener("click", () => {
        if (!discardEditor()) return;
        editorDirty = false;
        target.replaceChildren();
      });
      form.addEventListener("submit", async event => {
        event.preventDefault();
        if (saving) return;
        saving = true;
        const submit = form.querySelector('[type="submit"]');
        submit.disabled = true;
        const cancel=target.querySelector("#catalogCancel");
        cancel.disabled=true;
        const editingType = currentType;
        try {
          const values = Object.fromEntries(new FormData(form));
          const unit = editingType === "Unit";
          const body = unit ?
            { code: values.code, name: values.name, symbol: values.symbol, unitType: values.unitType } :
            { code: values.code, name: values.name, level: editingType,
              parentId: row ? row.parentId : (parentLevel ? Number(values.parentId) : null) };
          await api.save(endpoint, body, row?.id);
          editorDirty = false;
          target.replaceChildren();
          try {await reload();render();status(editingType + " saved.");}
          catch {status(editingType + " saved. List refresh failed. Reopen this tab to refresh.",true);}
        } catch (error) {
          status(error.message, true);
          submit.disabled = false;
        } finally {saving=false;cancel.disabled=false;}
      });
      form.querySelector("#catalogCode").focus();
    }

    container.querySelector("#catalogAdd")?.addEventListener("click", () => editor());
    panel.addEventListener("click", async event => {
      const edit = event.target.closest("[data-catalog-edit]");
      if (edit) { editor(edit.dataset.catalogEdit); return; }
      const change = event.target.closest("[data-catalog-status]");
      if (!change || !writable || saving) return;
      const row = currentRows().find(x => x.id === Number(change.dataset.catalogStatus));
      if (!row || !discardEditor()) return;
      editorDirty = false;
      panel.querySelector("#catalogEditor").replaceChildren();
      saving = true;
      change.disabled = true;
      try {
        await api.setStatus(endpoint, row.id, !row.isActive);
        await reload();
        render();
        status("Status updated.");
      } catch (error) {
        status(error.message, true);
        change.disabled = false;
      } finally { saving = false; }
    });
    try {
      await reload();
      render();
    } catch (error) {
      status(error.message, true);
    }
  }

  async function prepareForm(form, row, canManageCatalog = false) {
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
    const usableSubgroups = parent => activeClass("Subgroup", parent)
      .filter(item => activeClass("Category", item.id).length > 0);
    const usableGroups = activeClass("Group", null)
      .filter(item => usableSubgroups(item.id).length > 0);
    const updateCategories = selected => {
      assign(c, activeClass("Category", Number(sg.value) || -1),
        "Select category", selected);
      sync();
    };
    const updateSubgroups = (selectedSub, selectedCat) => {
      assign(sg, usableSubgroups(Number(g.value) || -1),
        "Select subgroup", selectedSub);
      updateCategories(selectedCat);
    };
    assign(g, usableGroups, "Select group", group?.id);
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
    if (availableCategories && allClasses.some(item => item.level === "Group" && item.isActive && !usableGroups.includes(item)))
      fields.insertAdjacentHTML("beforeend", '<p class="small text-secondary mb-0">Only groups with an active subgroup and category are available for material selection.</p>');
    if (row && (!row.categoryId || !row.unitId))
      fields.insertAdjacentHTML("beforeend",
        '<p class="small text-secondary mb-0">Legacy material: ' +
        escape(row.category) + ' / ' + escape(row.unit) +
        '. Select matching managed category and unit before saving; posted stock quantities are not converted.</p>');
    if (row)
      fields.insertAdjacentHTML("beforeend",
        '<p class="small text-secondary mb-0">Base unit cannot be changed after stock has been posted. Unit selection does not convert quantities.</p>');
    if (missing) {
      const missingSteps = [];
      const groups = activeClass("Group", null);
      const subgroups = allClasses.filter(item => item.level === "Subgroup" && item.isActive &&
        groups.some(group => group.id === item.parentId));
      if (!groups.length) missingSteps.push(["materialGroups", "Group"]);
      else if (!subgroups.length) missingSteps.push(["materialSubgroups", "Subgroup"]);
      else if (!availableCategories) missingSteps.push(["materialCategories", "Category"]);
      if (!allUnits.some(item => item.isActive)) missingSteps.push(["materialUnits", "Unit"]);
      fields.insertAdjacentHTML("beforeend",
        '<div class="col-12 small" id="materialPrerequisites"><p class="text-danger mb-1">Required material masters are missing.</p>' +
        (canManageCatalog ? '<div class="d-flex flex-wrap gap-2">' + missingSteps.map(([page, label]) =>
          '<a class="btn btn-sm btn-outline-primary" href="#' + page + '">Open ' + label + ' master</a>').join("") + '</div>' :
          '<p class="mb-0">Ask an Admin or Project Manager to set up: ' +
          missingSteps.map(([, label]) => escape(label)).join(", ") + '.</p>') + '</div>');
    }
    submit.disabled = missing;
  }

  root.SR_MATERIAL_MASTERS = { mount, prepareForm };
})(window);
