const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const root = path.resolve(__dirname, "..");
const context = vm.createContext({ window: {} });
vm.runInContext(fs.readFileSync(path.join(root, "assets/data.js"), "utf8"), context);
vm.runInContext(fs.readFileSync(path.join(root, "assets/api-contract.js"), "utf8"), context);
const { SR_DATA, SR_API_CONTRACT: contract } = context.window;
function dataWithFlag(flag) {
  const config = fs.readFileSync(path.join(root, "assets/data.js"), "utf8");
  const disabled = "const " + flag + " = false;";
  assert.ok(config.includes(disabled));
  const enabledContext = vm.createContext({ window: {} });
  vm.runInContext(config.replace(disabled, "const " + flag + " = true;"), enabledContext);
  return enabledContext;
}

test("cash and bank screens map real balances without invented transactions", () => {
  const response = {
    items: [{
      id: 10, code: "CASH-01", name: "Office Cash",
      type: "Cash", bankName: "", accountLast4: "",
      openingDate: "2026-11-01", openingBalance: 1200,
      balance: 950, isActive: true, createdUtc: "2026-11-14T10:00:00Z"
    }], total: 1, page: 1, pageSize: 20
  };
  const cash = contract.mapList("cash", response).items[0];
  assert.equal(cash.balance, 950);
  assert.equal(cash.opening, 1200);
  assert.equal(cash.type, "Cash");
  for (const column of SR_DATA.screens.cash.columns)
    assert.ok(Object.hasOwn(cash, column.key), column.key);

  const bank = contract.mapList("bank", {
    ...response,
    items: [{
      ...response.items[0],
      id: 11, type: "Bank", bankName: "Test Bank",
      accountLast4: "1234", openingBalance: 3000, balance: 3250
    }]
  }).items[0];
  assert.equal(bank.maskedAccount, "••••1234");
  assert.equal(bank.balance, 3250);
  assert.ok(!Object.hasOwn(bank, "accountNumber"));
  for (const column of SR_DATA.screens.bank.columns)
    assert.ok(Object.hasOwn(bank, column.key), column.key);
});

test("account requests use numeric account type and avoid storing full bank details", () => {
  const cash = contract.createRequest("cash", {
    code: " CASH-01 ", name: " Office Cash ",
    openingDate: "2026-11-01", openingBalance: "1200"
  });
  assert.equal(cash.type, 1);
  assert.equal(cash.bankName, "");
  assert.equal(cash.openingBalance, 1200);

  const bank = contract.createRequest("bank", {
    code: " BANK-01 ", name: " Main Bank ",
    bankName: " Test Bank ", accountLast4: "1234",
    openingDate: "2026-11-01", openingBalance: "3000"
  });
  assert.equal(bank.type, 2);
  assert.equal(bank.bankName, "Test Bank");
  assert.equal(bank.accountLast4, "1234");
  assert.ok(!Object.hasOwn(bank, "accountNumber"));
  assert.equal(contract.routes.cash, "/api/money-accounts");
  assert.equal(contract.routes.bank, "/api/money-accounts");
});

test("transfer voucher is one request, not two separate debits and credits", () => {
  const req = contract.createRequest("moneyTransfers", {
    fromAccountId: "10", toAccountId: "11",
    reference: " TR-100 ", transferDate: "2026-11-14",
    amount: "250.50", notes: " Office transfer "
  });
  assert.equal(req.fromAccountId, 10);
  assert.equal(req.toAccountId, 11);
  assert.equal(req.amount, 250.5);
  assert.equal(req.reference, "TR-100");
  assert.equal(req.notes, "Office transfer");

  const row = contract.mapList("moneyTransfers", {
    items: [{
      id: 5, reference: "TR-100", transferDate: "2026-11-14",
      fromAccountId: 10, fromAccountName: "Office Cash",
      toAccountId: 11, toAccountName: "Main Bank",
      amount: 250.5, notes: "Office transfer"
    }], total: 1, page: 1, pageSize: 20
  }).items[0];
  assert.equal(row.from, "Office Cash");
  assert.equal(row.to, "Main Bank");
  assert.equal(row.amount, 250.5);
  for (const column of SR_DATA.screens.moneyTransfers.columns)
    assert.ok(Object.hasOwn(row, column.key), column.key);
  assert.equal(contract.routes.moneyTransfers, "/api/money-transfers");
});

test("Bootstrap forms use shared API and display unreconciled transfer warning", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /showMoneyAccountForm/);
  assert.match(app, /showMoneyTransferForm/);
  assert.doesNotMatch(app, /transferSourceNext|showTransferSourcePicker/);
  assert.match(app, /name="fromAccountId" id="transferSource"/);
  assert.match(app, /name="toAccountId" id="transferDestination"/);
  assert.match(app, /api\.save\("moneyTransfers",payload\)/);
  assert.match(app, /params\.type=page==="cash"\?"Cash":"Bank"/);
  assert.match(app, /The software does not send money/);
  assert.match(app, /cash:\["Admin","Accountant"\]/);
});

test("bank reconciliation maps statement lines and uses matching without posting cash", () => {
  const row = contract.mapList("bankReconciliation", {
    items: [{
      id: 41, bankAccountId: 3, transactionDate: "2026-11-14",
      reference: "BANK-41", description: "Bank deposit",
      direction: "In", amount: 200, isMatched: true,
      matchedSourceKind: "CustomerReceipt", matchedSourceId: 5
    }], page: 1, pageSize: 20, total: 1
  }).items[0];
  assert.equal(row.status, "Matched");
  assert.equal(row.accountId, 3);
  const payload = contract.createRequest("bankReconciliation", {
    bankAccountId: "3", transactionDate: "2026-11-14",
    reference: " BANK-99 ", direction: "Out",
    description: " Payment ", amount: "250.50"
  });
  assert.equal(payload.bankAccountId, 3);
  assert.equal(payload.amount, 250.5);
  assert.equal(payload.reference, "BANK-99");
  assert.equal(contract.routes.bankReconciliation, "/api/bank-statement-entries");
  assert.equal(SR_DATA.bankReconciliationEnabled, false);
  assert.equal(SR_DATA.screens.bankReconciliation, undefined);
  assert.ok(!SR_DATA.groups.some(g => g.items.some(([id]) => id === "bankReconciliation")));
  const enabledContext = dataWithFlag("bankReconciliationEnabled");
  const enabled = enabledContext.window.SR_DATA;
  assert.ok(enabled.groups.find(g => g.label === "Accounts")
    .items.some(([id]) => id === "bankReconciliation"));
  assert.equal(enabled.taxEnabled, false);
  for (const col of enabled.screens.bankReconciliation.columns)
    assert.ok(Object.hasOwn(row, col.key), col.key);
  const module = fs.readFileSync(path.join(root, "assets/bank-reconciliation.js"), "utf8");
  const client = fs.readFileSync(path.join(root, "assets/api-client.js"), "utf8");
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(module));
  assert.match(module, /bankCandidates/);
  assert.match(module, /bankMatch/);
  assert.match(module, /bankClosing/);
  assert.match(client, /bank-reconciliation\/summary/);
  assert.match(app, /SR_BANK_RECONCILIATION\.mount/);
});

test("CSV parser handles BOM, quoted descriptions and rejects bad rows", () => {
  const csvContext = vm.createContext({ window: {} });
  vm.runInContext(fs.readFileSync(
    path.join(root, "assets/bank-statement-csv.js"), "utf8"), csvContext);
  const parse = csvContext.window.SR_BANK_CSV.parse;
  const header = "Date,Reference,Direction,Amount,Description\n";
  const rows = parse("\uFEFF" + header +
    '2026-11-14,utr-101,In,125.50,"Supplier, ACME"\r\n' +
    '2026-11-15,UTR-102,Out,50.00,"Bank ""service"" charge"\r\n');
  assert.equal(rows.length, 2);
  assert.equal(rows[0].reference, "UTR-101");
  assert.equal(rows[0].amount, 125.5);
  assert.equal(rows[0].description, "Supplier, ACME");
  assert.equal(rows[1].description, 'Bank "service" charge');
  assert.throws(() => parse(header +
    "2026-11-14,UTR-1,In,50.00,Payment\n" +
    "2026-11-14,utr-1,In,50.00,Duplicate\n"), /Duplicate bank reference/);
  assert.throws(() => parse(header +
    "2026-11-14,UTR-1,Out,50.001,Invalid\n"), /Invalid statement data/);
  assert.throws(() => parse(header +
    "2026-02-30,UTR-1,In,50.00,Bad date\n"), /Invalid statement data/);
  assert.throws(() => parse(header +
    '2026-11-14,UTR-1,In,50.00,"Unclosed\n'), /Unclosed quoted CSV/);
  assert.throws(() => parse("Date,Reference,Amount\n"), /CSV headers/);
});

test("bank correction and CSV upload UI keep money posting separate", () => {
  const module = fs.readFileSync(
    path.join(root, "assets/bank-reconciliation.js"), "utf8");
  const client = fs.readFileSync(
    path.join(root, "assets/api-client.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(module));
  assert.match(module, /id="reconImport"/);
  assert.match(module, /id="reconUnmatchForm"/);
  assert.match(module, /role === "Admin"/);
  assert.match(module, /api\.bankUnmatch/);
  assert.match(module, /api\.bankAudit/);
  assert.match(module, /api\.bankImport/);
  assert.match(client, /bank-statement-entries\/import/);
  assert.match(client, /bank-statement-entries\/.*\/unmatch/);
});

test("GST/TDS tax register only uses real records and explicit preview", () => {
  const source = { items: [{
    id: 101, documentType: "RaBill", documentId: 10,
    invoiceDate: "2026-11-14", invoiceNumber: "RA-101",
    taxableAmount: 1000, cgst: 0, sgst: 0, igst: 180,
    gstTotal: 180, invoiceTotal: 1180, estimatedTds: 20
  }], total: 1, page: 1, pageSize: 20 };
  const row = contract.mapList("taxRegister", source).items[0];
  assert.equal(row.type, "RaBill");
  assert.equal(row.gross, 1180);
  assert.equal(row.tds, 20);
  assert.equal(SR_DATA.taxEnabled, false);
  assert.equal(SR_DATA.screens.taxRegister, undefined);
  assert.ok(!SR_DATA.groups.some(g => g.items.some(([id]) => id === "taxRegister")));
  const enabledContext = dataWithFlag("taxEnabled");
  const enabled = enabledContext.window.SR_DATA;
  assert.ok(enabled.groups.find(g => g.label === "Accounts")
    .items.some(([id]) => id === "taxRegister"));
  assert.equal(enabled.bankReconciliationEnabled, false);
  for (const col of enabled.screens.taxRegister.columns)
    assert.ok(Object.hasOwn(row, col.key), col.key);
  const script = fs.readFileSync(path.join(root, "assets/invoice-tax.js"), "utf8");
  const client = fs.readFileSync(path.join(root, "assets/api-client.js"), "utf8");
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(script));
  assert.match(script, /source\.lines\.map/);
  assert.match(script, /previewTax/);
  assert.match(script, /isAdmin/);
  assert.match(script, /complianceConfirmed/);
  assert.match(script, /separate immutable tax register snapshot/);
  assert.match(client, /invoice-tax-postings\/preview/);
  assert.match(app, /SR_INVOICE_TAX\.mount/);
  assert.match(app, /SR_INVOICE_TAX\.openDocument/);
  assert.match(script, /openDocument\(type, id, number\)/);
  assert.match(script, /newPosting\(selected\)/);
  assert.equal(contract.routes.taxRegister, "/api/invoice-tax-postings");
});

test("GST credit note and supplier TDS use distinct verified posting forms", () => {
  const script = fs.readFileSync(path.join(root, "assets/tax-actions.js"), "utf8");
  const client = fs.readFileSync(path.join(root, "assets/api-client.js"), "utf8");
  const invoice = fs.readFileSync(path.join(root, "assets/invoice-tax.js"), "utf8");
  assert.doesNotThrow(() => new vm.Script(script));
  assert.match(script, /recipientItcChecked/);
  assert.match(script, /supplierCreditNoteNumber/);
  assert.match(script, /postSupplierTds/);
  assert.match(script, /postTaxAdjustment/);
  assert.match(script, /government deposit remains pending/i);
  assert.match(invoice, /SR_TAX_ACTIONS/);
  assert.match(client, /invoice-tax-adjustments/);
  assert.match(client, /supplier-tds-withholdings/);
  assert.match(SR_DATA.screens.outstanding.columns.map(x => x.key).join(","), /tds/);
  assert.match(SR_DATA.screens.supplierOutstanding.columns.map(x => x.key).join(","), /tds/);
});

test("approved P0 fixes keep precision and return creation in existing screens", () => {
  const app = fs.readFileSync(path.join(root, "assets/app.js"), "utf8");
  const css = fs.readFileSync(path.join(root, "assets/app.css"), "utf8");
  assert.doesNotThrow(() => new vm.Script(app));
  assert.match(app, /minimumFractionDigits:2,maximumFractionDigits:2/);
  assert.match(app, /showReturnSourcePicker/);
  assert.match(app, /returnSourceInvoice/);
  assert.match(app, /purchaseDraftTotals/);
  assert.match(app, /raDraftTotals/);
  assert.match(app, /Supplier outstanding/);
  assert.match(app, /Still due/);
  assert.equal(SR_DATA.screens.purchaseReturns.action, "Return material");
  assert.equal(SR_DATA.screens.salesReturns.action, "New credit note");
  assert.equal(SR_DATA.screens.sales.title, "Previous Billing");
  assert.equal(SR_DATA.screens.sales.action, null);
  assert.match(css, /cursor:default;user-select:text/);
});
