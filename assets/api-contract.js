/* Canonical API responses -> approved table columns. No mock-data fallback. */
(function (root) {
  "use strict";

  const routes = Object.freeze({
    projects: "/api/projects",
    sites: "/api/sites",
    warehouses: "/api/warehouses",
    stockLocations: "/api/stock/locations",
    materialTransfers: "/api/material-transfers",
    items: "/api/materials",
    classifications: "/api/material-catalog/classifications",
    units: "/api/material-catalog/units",
    suppliers: "/api/suppliers",
    customers: "/api/customers",
    purchaseHistory: "/api/purchase-history",
    opening: "/api/opening-stock",
    valuation: "/api/stock/balances",
    adjustment: "/api/stock-adjustments",
    siteIssues: "/api/site-material-issues",
    purchase: "/api/purchase-invoices",
    purchaseReturns: "/api/purchase-returns",
    purchasePayments: "/api/purchase-payments",
    supplierOutstanding: "/api/supplier-outstanding",
    outstanding: "/api/outstanding-report",
    sales: "/api/ra-bills",
    salesHistory: "/api/sales-history",
    salesReturns: "/api/sales-credit-notes",
    customerLedger: "/api/customer-ledger",
    customerReceipts: "/api/customer-receipts",
    supplierPaymentAllocations: "/api/supplier-payment-allocations",
    supplierLedger: "/api/supplier-ledger",
    dayBook: "/api/day-book",
    bankReconciliation: "/api/bank-statement-entries",
    taxRegister: "/api/invoice-tax-postings",
    cash: "/api/money-accounts",
    bank: "/api/money-accounts",
    moneyTransfers: "/api/money-transfers"
  });

  const status = active => active ? "Active" : "Inactive";

  function transferLine(item){
    return {
      id: item.id, voucherId: item.voucherId ?? null, number: item.voucherId ? "MV-" + String(item.voucherId).padStart(6,"0") : "MT-" + String(item.id).padStart(6,"0"),
      date: new Date(item.dispatchedUtc).toLocaleDateString("en-IN"),
      from: item.fromLocation, to: item.toLocation,
      material: item.materialName + " (" + item.unit + ")", unit: item.unit,
      qty: item.quantity, received: item.receivedQuantity, lost: item.lostQuantity,
      remaining: item.remainingQuantity, remainingValue: item.remainingValue,
      value: item.value, status: item.status, remarks: item.remarks, events: item.events || [],
      lineCount:1, pendingLineCount:item.remainingQuantity>0?1:0
    };
  }
  const display = {
    materialTransfers: item => {
      if(!item.lines?.length)return transferLine(item);
      const lines=item.lines.map(transferLine), first=lines[0];
      return {...first,id:item.id,voucherId:item.voucherId??null,
        number:(item.voucherId?"MV-":"MT-")+String(item.id).padStart(6,"0"),
        lines, lineCount:item.lineCount,pendingLineCount:item.pendingLineCount,
        value:item.value,remainingValue:item.remainingValue,receivedValue:item.receivedValue,lossValue:item.lossValue,
        status:item.status,material:lines.length===1?first.material:lines.length+" materials",
        qty:lines.length===1?first.qty:null,received:lines.length===1?first.received:null,
        lost:lines.length===1?first.lost:null,remaining:lines.length===1?first.remaining:null,
        unit:lines.length===1?first.unit:null};
    },
    projects: item => ({
      id: item.id,
      code: item.code,
      name: item.name,
      client: item.clientName,
      customerId: item.customerId,
      location: item.location,
      manager: item.managerName,
      progress: item.progressPercentage,
      budget: item.contractValue,
      financiallyClosedUtc: item.financiallyClosedUtc ?? null,
      status: item.financiallyClosedUtc ? "Closed" : item.isActive ? "Active" : "Completed"
    }),
    warehouses: item => ({
      id: item.id, code: item.code, name: item.name, location: item.location,
      supervisor: item.supervisorName, status: status(item.isActive)
    }),
    sites: item => ({
      id: item.id,
      code: item.code,
      site: item.name,
      project: item.projectName,
      projectId: item.projectId,
      location: item.location,
      supervisor: item.supervisorName,
      stage: item.workStage,
      status: status(item.isActive)
    }),
    suppliers: item => ({
      id: item.id,
      code: item.code,
      name: item.name,
      contact: item.contactName,
      phone: item.phone,
      city: item.city,
      balance: item.outstandingBalance,
      status: status(item.isActive)
    }),
    customers: item => ({
      id: item.id,
      code: item.code,
      name: item.name,
      contact: item.contactName,
      phone: item.phone,
      city: item.city,
      balance: item.receivableBalance,
      status: status(item.isActive)
    }),
    purchaseHistory: item => {
      const lines=item.lines??[], first=lines[0]??item;
      return {
      id: item.id,
      invoiceId: first.purchaseInvoiceId,
      number: first.invoiceNumber,
      date: first.invoiceDate,
      supplier: first.supplierName,
      material: lines.length>1?lines.length+" materials":first.materialName+" ("+first.unit+")",
      project: first.warehouseId ? "Warehouse / " + first.warehouseName : first.projectName + " / " + first.siteName,
      qty: lines.length>1?null:first.netQuantity,
      returned: lines.length>1?null:first.returnedQuantity,
      rate: lines.length>1?null:first.unitPrice,
      lineCount:item.lineCount??1, lines,
      gross: item.grossAmount,
      returnedAmount: item.returnedAmount,
      amount: item.netAmount,
      status: "Received"
      };
    },
    opening: item => {
      const lines=item.lines??[],first=lines[0]??item;
      return {
      id: item.id,
      number: "OS-" + String(item.id).padStart(6, "0"),
      date: new Date(first.postedUtc).toLocaleDateString("en-IN"),
      project: first.warehouseId ? "Warehouse / " + first.warehouseName : first.projectName + " / " + first.siteName,
      material: lines.length>1?lines.length+" materials":first.materialName,
      lineCount:item.lineCount??1,lines,
      qty: lines.length>1?null:first.quantity,
      unit: lines.length>1?null:first.unit,
      rate: lines.length>1?null:first.unitCost,
      value: item.value,
      status: "Posted"
      };
    },
    adjustment: item => {
      const lines=item.lines??[],first=lines[0]??item;
      return {
        id:item.id,number:"ADJ-"+String(item.id).padStart(6,"0"),
        date:new Date(first.postedUtc).toLocaleDateString("en-IN"),
        project:first.warehouseId?"Warehouse / "+first.warehouseName:first.projectName+" / "+first.siteName,
        material:lines.length>1?lines.length+" materials":first.materialName,
        lineCount:item.lineCount??1,lines,
        system:lines.length>1?null:first.bookQuantity,
        physical:lines.length>1?null:first.physicalQuantity,
        difference:lines.length>1?null:first.difference,
        reason:first.reason,status:"Posted"
      };
    },
    siteIssues: item => ({
      id: item.id,
      number: "ISS-" + String(item.id).padStart(6, "0"),
      date: new Date(item.postedUtc).toLocaleDateString("en-IN"),
      project: item.projectName + " / " + item.siteName,
      workFront: item.workFront,
      material: item.lines?.length > 1 ? item.lines.map(x=>x.materialName).join(", ") : (item.lines?.[0]?.materialName ?? item.materialName),
      qty: item.lines?.length > 1 ? null : (item.lines?.[0]?.quantity ?? item.quantity),
      unit: item.lines?.length > 1 ? null : (item.lines?.[0]?.unit ?? item.unit),
      lineCount: item.lines?.length ?? 1,
      lines: item.lines ?? [],
      issuedTo: item.issuedTo,
      issueCost: item.issueCost ?? null,
      status: "Issued"
    }),
    purchase: item => ({
      id: item.id,
      supplierId: item.supplierId,
      number: item.invoiceNumber,
      date: item.invoiceDate,
      supplier: item.supplierName,
      project: item.warehouseId ? "Warehouse / " + item.warehouseName : item.projectName + " / " + item.siteName,
      material: item.lines.map(line => line.materialName).join(", "),
      amount: item.amount,
      balance: item.outstanding ?? null,
      status: item.status,
      lines: item.lines,
      notes: item.notes,
      siteId: item.siteId,
      warehouseId: item.warehouseId,
      returnedAmount: item.returnedAmount ?? 0,
      draftVersion: item.draftVersion ?? null,
      cancelledUtc: item.cancelledUtc ?? null,
      cancelledByUserId: item.cancelledByUserId ?? null,
      cancellationReason: item.cancellationReason ?? null
    }),
    sales: item => ({
      id: item.id,
      number: item.billNumber,
      date: item.billDate,
      customer: item.issuedCustomerName || item.clientName,
      customerId: item.customerId ?? null,
      projectCustomerId: item.projectCustomerId,
      project: item.projectName,
      description: item.lines.map(line => line.description).join(", "),
      amount: item.amount,
      balance: item.openAmount ?? null,
      creditedAmount: item.creditedAmount ?? 0,
      status: item.status,
      issuedUtc: item.issuedUtc ?? null,
      lines: item.lines,
      periodStart: item.periodStart,
      periodEnd: item.periodEnd,
      notes: item.notes
    }),
    salesReturns: item => ({
      id: item.id,
      number: item.creditNumber,
      date: item.creditDate,
      customer: item.customerName,
      project: item.projectName,
      reference: item.raBillNumber,
      reason: item.reason,
      amount: item.amount,
      status: "Posted"
    }),
    cash: item => ({
      id: item.id,
      code: item.code,
      name: item.name,
      openingDate: item.openingDate,
      opening: item.openingBalance,
      balance: item.balance,
      status: status(item.isActive),
      type: item.type
    }),
    bank: item => ({
      id: item.id,
      code: item.code,
      name: item.name,
      bankName: item.bankName,
      maskedAccount: item.accountLast4 ? "••••" + item.accountLast4 : "—",
      openingDate: item.openingDate,
      opening: item.openingBalance,
      balance: item.balance,
      status: status(item.isActive),
      type: item.type
    }),
    moneyTransfers: item => ({
      id: item.id,
      reference: item.reference,
      date: item.transferDate,
      from: item.fromAccountName,
      to: item.toAccountName,
      amount: item.amount,
      status: "Posted"
    }),
    supplierLedger: item => ({
      id: item.id,
      date: item.date,
      number: item.number,
      supplier: item.supplierName,
      invoice: item.invoiceNumber,
      invoiceId: item.purchaseInvoiceId,
      description: item.type + ": " + item.description,
      debit: item.debit,
      credit: item.credit,
      cashIn: item.cashIn || null,
      cashOut: item.cashOut || null,
      balance: item.balance
    }),
    taxRegister: item => ({
      id: item.id,
      date: item.invoiceDate,
      number: item.invoiceNumber,
      type: item.documentType,
      base: item.taxableAmount,
      cgst: item.cgst, sgst: item.sgst, igst: item.igst,
      gst: item.gstTotal, gross: item.invoiceTotal,
      tds: item.estimatedTds
    }),
    bankReconciliation: item => ({
      id: item.id,
      accountId: item.bankAccountId,
      date: item.transactionDate,
      reference: item.reference,
      description: item.description,
      direction: item.direction,
      amount: item.amount,
      matchedSourceKind: item.matchedSourceKind,
      matchedSourceId: item.matchedSourceId,
      status: item.isMatched ? "Matched" : "Unmatched"
    }),
    dayBook: item => ({
      id: item.id,
      date: item.date,
      number: item.number,
      type: item.type,
      party: item.party + " / " + item.accountName,
      project: item.accountType,
      description: item.description,
      debit: item.debit,
      credit: item.credit
    }),
    customerReceipts: item => {
      const lines=item.lines??[],first=lines[0]??item;
      return {
        id:item.id,reference:first.reference,date:first.receiptDate,customer:first.customerName,
        number:lines.length>1?lines.length+" RA bills":first.raBillNumber,
        account:first.moneyAccountName,amount:item.amount,
        lineCount:item.lineCount??1,lines,reversalDate:first.reversalDate,reversalReason:first.reversalReason,
        status:first.isReversed?"Reversed":"Recorded"
      };
    },
    customerLedger: item => ({
      id: item.type + "-" + item.id,
      date: item.date,
      number: item.number,
      customer: item.customerName,
      project: item.projectName,
      raBillNumber: item.raBillNumber,
      description: item.description,
      debit: item.debit,
      credit: item.credit,
      cashIn: item.cashIn || null,
      cashOut: item.cashOut || null,
      balance: item.balance
    }),
    salesHistory: item => ({
      ...display.sales(item),
      credits: item.creditedAmount ?? 0,
      // Issued RA amount less credit and outstanding is the receipts already allocated.
      // Keep the original billed amount unchanged.
      received: item.openAmount == null ? null :
        Math.max(0,Math.round(((item.amount??0)-(item.creditedAmount??0)-item.openAmount)*100)/100)
    }),
    purchaseReturns: item => ({
      id: item.id,
      number: "RET-" + String(item.id).padStart(6, "0"),
      date: new Date(item.postedUtc).toLocaleDateString("en-IN"),
      supplier: item.supplierName,
      site: item.warehouseId ? "Warehouse / " + item.warehouseName : item.siteName,
      reference: item.invoiceNumber,
      material: item.lines?.length>1 ? item.lines.length+" materials" : (item.lines?.[0]?.materialName??item.materialName),
      qty: item.lines?.length>1 ? null : (item.lines?.[0]?.quantity??item.quantity),
      lineCount: item.lines?.length??1, lines:item.lines??[], reason:item.reason,
      invoiceId:item.purchaseInvoiceId,
      amount: item.amount,
      status: "Posted"
    }),
    purchasePayments: item => {
      const lines=item.lines??[],first=lines[0]??item;
      return {
        id:item.id,number:"PAY-"+String(item.id).padStart(6,"0"),date:first.paymentDate,supplier:first.supplierName,
        reference:lines.length>1?lines.length+" invoices":first.invoiceNumber,mode:first.method,
        amount:item.amount,moneyAccountId:first.moneyAccountId??null,referenceNumber:first.reference,
        reversalDate:first.reversalDate,reversalReason:first.reversalReason,lines,lineCount:item.lineCount??1,
        status:first.isReversed?"Reversed":first.moneyAccountId?"Funded":"Unallocated"
      };
    },
    outstanding: item => ({
      id: item.partyId,
      partyId: item.partyId,
      party: item.partyName,
      code: item.partyCode,
      type: item.type,
      invoices: item.openDocuments,
      lastDate: item.lastActivity,
      billed: item.billed,
      adjustments: item.adjustments,
      paid: item.paid,
      directCashIn: item.type==="Customer" ? (item.directCashIn ?? 0) : (item.directCashIn ?? null),
      directCashOut: item.type==="Customer" ? (item.directCashOut ?? 0) : (item.directCashOut ?? null),
      tds: item.withheldTds ?? 0,
      amount: item.outstanding,
      status: item.outstanding > 0 ? "Outstanding"
        : item.outstanding < 0 ? "Credit"
        : item.billed > 0 || item.directCashIn > 0 || item.directCashOut > 0 ? "Settled" : "No activity"
    }),
    supplierOutstanding: item => ({
      id: item.supplierId,
      code: item.supplierCode,
      name: item.supplierName,
      invoiced: item.invoiced,
      paid: item.paid,
      directCashIn: item.directCashIn ?? 0,
      directCashOut: item.directCashOut ?? 0,
      tds: item.withheldTds ?? 0,
      balance: item.outstanding
    }),
    valuation: item => ({
      id: item.id,
      siteId: item.siteId,
      materialId: item.materialId,
      code: item.materialCode,
      name: item.materialName,
      project: item.warehouseId ? "Warehouse / " + item.warehouseName : item.projectName + " / " + item.siteName,
      qty: item.quantity,
      unit: item.unit,
      minimum: item.reorderLevel ?? 0,
      stockState: (item.reorderLevel ?? 0) > 0 && item.quantity <= item.reorderLevel ? "Low" : "OK",
      rate: item.averageCost,
      value: item.value
    }),
    items: item => ({
      id: item.id,
      code: item.code,
      name: item.name,
      category: item.category,
      unit: item.unit,
      categoryId: item.classificationId ?? null,
      unitId: item.unitId ?? null,
      rate: item.standardRate,
      min: item.reorderLevel,
      status: status(item.isActive)
    })
  };

  const request = {
    bankReconciliation: fields => ({
      bankAccountId: Number(fields.bankAccountId),
      transactionDate: fields.transactionDate,
      reference: fields.reference.trim(),
      description: (fields.description || "").trim(),
      direction: fields.direction,
      amount: Number(fields.amount)
    }),
    projects: fields => ({
      code: fields.code,
      name: fields.name,
      customerId: Number(fields.customerId),
      location: fields.location,
      managerName: fields.manager,
      contractValue: fields.budget == null || String(fields.budget).trim() === "" ? null : Number(fields.budget),
      progressPercentage: Number(fields.progress)
    }),
    warehouses: fields => ({
      code: fields.code, name: fields.name, location: fields.location,
      supervisorName: fields.supervisor || ""
    }),
    sites: fields => ({
      projectId: Number(fields.projectId),
      code: fields.code,
      name: fields.site,
      location: fields.location,
      supervisorName: fields.supervisor,
      workStage: fields.stage
    }),
    customers: fields => ({
      code: fields.code,
      name: fields.name,
      contactName: fields.contact || "",
      phone: fields.phone || "",
      city: fields.city || ""
    }),
    suppliers: fields => ({
      code: fields.code,
      name: fields.name,
      contactName: fields.contact || "",
      phone: fields.phone || "",
      city: fields.city || ""
    }),
    cash: fields => ({
      code: fields.code?.trim(),
      name: fields.name.trim(),
      type: 1,
      bankName: "",
      accountLast4: "",
      openingDate: fields.openingDate,
      openingBalance: Number(fields.openingBalance)
    }),
    bank: fields => ({
      code: fields.code?.trim(),
      name: fields.name.trim(),
      type: 2,
      bankName: fields.bankName.trim(),
      accountLast4: (fields.accountLast4 || "").trim(),
      openingDate: fields.openingDate,
      openingBalance: Number(fields.openingBalance)
    }),
    moneyTransfers: fields => ({
      fromAccountId: Number(fields.fromAccountId),
      toAccountId: Number(fields.toAccountId),
      reference: fields.reference.trim(),
      transferDate: fields.transferDate,
      amount: Number(fields.amount),
      notes: (fields.notes || "").trim()
    }),
    customerReceipts: fields => ({
      moneyAccountId: Number(fields.moneyAccountId),
      reference: fields.reference.trim(),
      receiptDate: fields.receiptDate,
      notes: (fields.notes || "").trim(),
      ...(fields.lines?{lines:fields.lines.map(x=>({raBillId:Number(x.raBillId),amount:Number(x.amount)}))}:
        {raBillId:Number(fields.raBillId),amount:Number(fields.amount)})
    }),
    supplierPaymentAllocations: fields => ({
      purchasePaymentId: Number(fields.purchasePaymentId),
      moneyAccountId: Number(fields.moneyAccountId)
    }),
    salesReturns: fields => ({
      raBillId: Number(fields.raBillId),
      creditNumber: fields.creditNumber.trim(),
      creditDate: fields.creditDate,
      amount: Number(fields.amount),
      reason: fields.reason.trim()
    }),
    sales: fields => ({
      projectId: Number(fields.projectId),
      billNumber: fields.billNumber.trim(),
      billDate: fields.billDate,
      periodStart: fields.periodStart,
      periodEnd: fields.periodEnd,
      notes: (fields.notes || "").trim(),
      ...(fields.issueNow==="on"?{issueNow:true,measurementVerified:true,expectedCustomerId:Number(fields.expectedCustomerId)}:{}),
      lines: fields.lines.map(line => ({
        description: (line.description ?? "").trim(),
        unit: line.unit.trim(),
        quantity: Number(line.quantity),
        rate: Number(line.rate)
      }))
    }),
    purchaseReturns: fields => fields.lines ? ({
      purchaseInvoiceId:Number(fields.purchaseInvoiceId),requestId:fields.requestId,reason:fields.reason.trim(),
      lines:fields.lines.map(x=>({purchaseInvoiceLineId:Number(x.purchaseInvoiceLineId),quantity:Number(x.quantity)}))
    }) : ({
      purchaseInvoiceLineId: Number(fields.purchaseInvoiceLineId),
      quantity: Number(fields.quantity),
      reason: fields.reason.trim()
    }),
    purchasePayments: fields => ({
      paymentDate:fields.paymentDate,method:fields.method,reference:fields.reference.trim(),notes:(fields.notes||"").trim(),
      ...(fields.moneyAccountId?{moneyAccountId:Number(fields.moneyAccountId)}:{}),
      ...(fields.lines?{lines:fields.lines.map(x=>({purchaseInvoiceId:Number(x.purchaseInvoiceId),amount:Number(x.amount)}))}:
        {purchaseInvoiceId:Number(fields.purchaseInvoiceId),amount:Number(fields.amount)})
    }),
    materialTransfers: fields => ({
      requestId: fields.requestId,
      ...(String(fields.fromLocation).startsWith("warehouse:") ? {fromWarehouseId: Number(fields.fromLocation.split(":")[1])} : {fromSiteId: Number(fields.fromLocation)}),
      ...(String(fields.toLocation).startsWith("warehouse:") ? {toWarehouseId: Number(fields.toLocation.split(":")[1])} : {toSiteId: Number(fields.toLocation)}),
      ...(fields.lines ? {lines: fields.lines.map(x=>({materialId:Number(x.materialId),quantity:Number(x.quantity)}))} : {materialId: Number(fields.materialId), quantity: Number(fields.quantity)}), remarks: (fields.remarks || "").trim()
    }),
    purchase: fields => ({
      supplierId: Number(fields.supplierId),
      ...(String(fields.siteId).startsWith("warehouse:") ? { warehouseId: Number(fields.siteId.split(":")[1]) } : { siteId: Number(fields.siteId) }),
      invoiceNumber: fields.invoiceNumber.trim(),
      invoiceDate: fields.invoiceDate,
      notes: fields.notes.trim(),
      ...(fields.receiveNow==="yes"?{receiveNow:true}:{}),
      lines: fields.lines.map(line => ({
        materialId: Number(line.materialId),
        quantity: Number(line.quantity),
        unitPrice: Number(line.unitPrice)
      }))
    }),
    adjustment: fields => ({
      ...(String(fields.siteId).startsWith("warehouse:")?{warehouseId:Number(fields.siteId.split(":")[1])}:{siteId:Number(fields.siteId)}),
      reason:fields.reason.trim(),
      ...(fields.lines?{requestId:fields.requestId,lines:fields.lines.map(x=>({
        materialId:Number(x.materialId),physicalQuantity:Number(x.physicalQuantity),bookQuantity:Number(x.bookQuantity)
      }))}:{materialId:Number(fields.materialId),physicalQuantity:Number(fields.physicalQuantity)})
    }),
    siteIssues: fields => fields.lines ? ({
      siteId: Number(fields.siteId), requestId: fields.requestId,
      workFront: (fields.workFront || "").trim(), issuedTo: fields.issuedTo.trim(),
      lines: fields.lines.map(x=>({materialId:Number(x.materialId),quantity:Number(x.quantity)}))
    }) : ({
      siteId: Number(fields.siteId),
      materialId: Number(fields.materialId),
      quantity: Number(fields.quantity),
      workFront: (fields.workFront || "").trim(),
      issuedTo: fields.issuedTo.trim()
    }),
    opening: fields => ({
      ...(String(fields.siteId).startsWith("warehouse:") ? { warehouseId: Number(fields.siteId.split(":")[1]) } : { siteId: Number(fields.siteId) }),
      ...(fields.lines ? {requestId:fields.requestId,lines:fields.lines.map(x=>({
        materialId:Number(x.materialId),quantity:Number(x.quantity),unitCost:Number(x.unitCost)
      }))} : {materialId:Number(fields.materialId),quantity:Number(fields.quantity),unitCost:Number(fields.unitCost)})
    }),
    items: fields => ({
      code: fields.code,
      name: fields.name,
      category: fields.category,
      unit: fields.unit,
      ...(fields.categoryId ? { classificationId: Number(fields.categoryId) } : {}),
      ...(fields.unitId ? { unitId: Number(fields.unitId) } : {}),
      standardRate: Number(fields.rate),
      reorderLevel: Number(fields.min)
    })
  };

  function mapList(screen, response) {
    if (!display[screen]) throw new Error("Unknown master screen.");
    if (!response || !Array.isArray(response.items) ||
        !Number.isInteger(response.total) ||
        !Number.isInteger(response.page) ||
        !Number.isInteger(response.pageSize)) {
      throw new Error("Invalid API list response.");
    }

    return {
      ...response,
      items: response.items.map(display[screen])
    };
  }

  // Quantities have three decimal places and rates have two. Round each
  // positive line half-up to paise, identically to the server decimal rules.
  function lineAmount(quantity, rate) {
    const qtyMillis = Math.round(Number(quantity) * 1000);
    const ratePaise = Math.round(Number(rate) * 100);
    if (!Number.isSafeInteger(qtyMillis) || !Number.isSafeInteger(ratePaise) ||
        qtyMillis < 0 || ratePaise < 0) return 0;
    return Number((BigInt(qtyMillis) * BigInt(ratePaise) + 500n) / 1000n) / 100;
  }

  function createRequest(screen, fields) {
    if (!request[screen]) throw new Error("Unknown master screen.");
    return request[screen](fields);
  }

  root.SR_API_CONTRACT = Object.freeze({
    routes,
    mapList,
    lineAmount,
    createRequest
  });
})(typeof window !== "undefined" ? window : globalThis);
