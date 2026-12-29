(function (root) {
  "use strict";

  const baseUrl = location.port === "5500"
    ? location.protocol + "//" + location.hostname + ":5055"
    : "";
  let token = "";

  async function request(path, options = {}) {
    const headers = { Accept: "application/json" };
    if (options.body !== undefined) headers["Content-Type"] = "application/json";
    if (!options.anonymous && token) headers.Authorization = "Bearer " + token;
    if (options.draftVersion) headers["If-Match"] = '"' + options.draftVersion + '"';

    let response;
    try {
      response = await fetch(baseUrl + path, {
        method: options.method || "GET",
        headers,
        body: options.body === undefined ? undefined : JSON.stringify(options.body),
        cache: "no-store"
      });
    } catch {
      throw new Error("Cannot reach the API. Check that the backend is running.");
    }

    const data = response.status === 204 ? null :
      await response.json().catch(() => null);

    if (!response.ok) {
      if (response.status === 401 && !options.anonymous && token) {
        token = "";
        root.SR_API.onUnauthorized?.();
      }
      const validation = data?.errors &&
        Object.values(data.errors).flat().join(" ");
      const message = validation || data?.message || data?.title ||
        (typeof data === "string" ? data : null);
      const error = new Error(message || "Request failed (" + response.status + ").");
      error.status = response.status;
      error.validationErrors = data?.errors ?? null;
      throw error;
    }
    return data;
  }

  const routes = root.SR_API_CONTRACT.routes;
  root.SR_API = {
    onUnauthorized: null,
    async login(email, password) {
      const response = await request("/api/auth/login", {
        method: "POST", body: { email, password }, anonymous: true
      });
      if (!response?.accessToken || !response?.user)
        throw new Error("Invalid login response.");
      token = response.accessToken;
      return response.user;
    },
    async logout() {
      try {
        if (token) await request("/api/auth/logout", { method: "POST" });
      } finally {
        token = "";
      }
    },
    list(screen, params = {}) {
      const url = new URLSearchParams();
      for (const [key, value] of Object.entries(params))
        if (key !== "view" && value !== "" && value != null) url.set(key, String(value));
      return request(routes[screen] + (["opening","adjustment","siteIssues","purchaseReturns","customerReceipts","purchasePayments"].includes(screen) ? "/vouchers" : screen === "materialTransfers" ? "/register" : screen === "purchaseHistory" && params.view === "invoice" ? "/invoices" : "") + "?" + url.toString());
    },
    getCustomer(id) {
      return request(routes.customers + "/" + encodeURIComponent(id));
    },
    dashboardActivity() { return request("/api/dashboard/activity"); },
    financialSummary(screen, type) {
      return request(routes[screen] + "/summary?type=" + encodeURIComponent(type));
    },
    save(screen, body, id, draftVersion) {
      return request(routes[screen] + (id ? "/" + id : ""), {
        method: id ? "PUT" : "POST", body, draftVersion
      });
    },
    postAdjustmentVoucher(body) {
      return request(routes.adjustment + "/vouchers", { method: "POST", body });
    },
    postOpeningVoucher(body) {
      return request(routes.opening + "/vouchers", { method: "POST", body });
    },
    postPurchaseReturnVoucher(body) {
      return request(routes.purchaseReturns + "/vouchers", { method: "POST", body });
    },
    issueRaBill(billId, customerId) {
      return request(routes.sales + "/" + billId + "/issue", {
        method: "POST",
        body: { customerId, measurementVerified: true }
      });
    },
    bankImport(bankAccountId, entries) {
      return request("/api/bank-statement-entries/import", {
        method: "POST", body: { bankAccountId, entries }
      });
    },
    bankAudit(entryId, page = 1) {
      return request("/api/bank-statement-entries/" + entryId +
        "/audit?page=" + page + "&pageSize=20");
    },
    bankUnmatch(entryId, reason) {
      return request("/api/bank-statement-entries/" + entryId + "/unmatch", {
        method: "POST", body: { reason }
      });
    },
    previewTax(body) {
      return request("/api/invoice-tax-postings/preview", {
        method: "POST", body
      });
    },
    postTax(body) {
      return request("/api/invoice-tax-postings", {
        method: "POST", body
      });
    },
    taxSummary(params = {}) {
      const query = new URLSearchParams();
      for (const [key, value] of Object.entries(params))
        if (value !== "" && value != null) query.set(key, String(value));
      return request("/api/invoice-tax-postings/summary?" + query.toString());
    },
    taxDetail(id) {
      return request("/api/invoice-tax-postings/" + id);
    },
    taxAdjustmentSummary() {
      return request("/api/invoice-tax-adjustments/summary");
    },
    taxAdjustments(taxPostingId) {
      return request("/api/invoice-tax-adjustments?taxPostingId=" + taxPostingId);
    },
    postTaxAdjustment(body) {
      return request("/api/invoice-tax-adjustments", { method: "POST", body });
    },
    taxCreditSources(documentType, documentId) {
      const base = documentType === "Purchase"
        ? "/api/purchase-returns?purchaseInvoiceId="
        : "/api/sales-credit-notes?raBillId=";
      return request(base + documentId + "&pageSize=100");
    },
    tdsWithholdings(purchaseInvoiceId) {
      return request("/api/supplier-tds-withholdings?purchaseInvoiceId=" +
        purchaseInvoiceId);
    },
    tdsSummary() {
      return request("/api/supplier-tds-withholdings/summary");
    },
    postSupplierTds(body) {
      return request("/api/supplier-tds-withholdings",
        { method: "POST", body });
    },
    bankSummary(bankAccountId) {
      return request("/api/bank-reconciliation/summary?bankAccountId=" + bankAccountId);
    },
    bankCandidates(entryId) {
      return request("/api/bank-statement-entries/" + entryId + "/candidates");
    },
    bankMatch(entryId, sourceKind, sourceId) {
      return request("/api/bank-statement-entries/" + entryId + "/match", {
        method: "POST", body: { sourceKind, sourceId }
      });
    },
    bankClosing(bankAccountId, closingDate, closingBalance) {
      return request("/api/bank-reconciliation/closings", {
        method: "POST", body: { bankAccountId, closingDate, closingBalance }
      });
    },
    reverseSupplierPayment(paymentId, reversalDate, reason, fundsRestoredConfirmed) {
      return request("/api/supplier-payment-reversals/payment/" + paymentId, {
        method: "POST", body: { reversalDate, reason, fundsRestoredConfirmed }
      });
    },
    postSupplierPaymentVoucher(body) {
      return request(routes.purchasePayments + "/vouchers", { method: "POST", body });
    },
    postCustomerReceiptVoucher(body) {
      return request(routes.customerReceipts + "/vouchers", { method: "POST", body });
    },
    reverseCustomerReceipt(receiptId, reversalDate, reason) {
      return request("/api/customer-receipt-reversals/receipt/" + receiptId, {
        method: "POST", body: { reversalDate, reason }
      });
    },
    companyInventoryValue(materialId) {
      return request(routes.valuation + "/company-value" + (materialId ? "?materialId=" + encodeURIComponent(materialId) : ""));
    },
    postSiteIssueVoucher(body) {
      return request(routes.siteIssues + "/vouchers", { method: "POST", body });
    },
    siteIssueCostSummary(projectId) {
      return request(routes.siteIssues + "/summary" + (projectId ? "?projectId=" + encodeURIComponent(projectId) : ""));
    },
    dispatchMaterialVoucher(body) {
      return request(routes.materialTransfers + "/vouchers", { method: "POST", body });
    },
    getMaterialVoucher(id) {
      return request(routes.materialTransfers + "/vouchers/" + id);
    },
    receiveMaterialVoucher(id, body) {
      return request(routes.materialTransfers + "/vouchers/" + id + "/receive", { method: "POST", body });
    },
    receiveMaterialTransfer(id, body) {
      return request(routes.materialTransfers + "/" + id + "/receive", { method: "POST", body });
    },
    resolveMaterialTransferLoss(id, body) {
      return request(routes.materialTransfers + "/" + id + "/resolve-loss", { method: "POST", body });
    },
    cancelPurchase(invoiceId, reason, draftVersion) {
      return request(routes.purchase + "/" + invoiceId + "/cancel", { method: "POST", body: { reason }, draftVersion });
    },
    receivePurchase(invoiceId, draftVersion) {
      return request(routes.purchase + "/" + invoiceId + "/receive", {
        method: "POST", draftVersion
      });
    },
    listLegacyProjectClients() {
      return request(routes.projects + "/legacy-clients");
    },
    linkLegacyProjectClient(id, customerId) {
      return request(routes.projects + "/legacy-clients/" + id, { method: "PUT", body: { customerId } });
    },
    projectClosingCheck(id) {
      return request(routes.projects + "/" + id + "/closing-check");
    },
    projectFinancialHistory(id) {
      return request(routes.projects + "/" + id + "/financial-history");
    },
    changeProjectFinancialStatus(id, close, reason) {
      return request(routes.projects + "/" + id + (close ? "/financial-close" : "/financial-reopen"),
        { method: "POST", body: { reason } });
    },
    setStatus(screen, id, isActive) {
      return request(routes[screen] + "/" + id + "/status", {
        method: "PATCH", body: { isActive }
      });
    }
  };
})(window);
