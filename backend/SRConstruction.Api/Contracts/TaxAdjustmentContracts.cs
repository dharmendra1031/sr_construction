using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class InvoiceTaxAdjustmentRequest
{
    [Required, RegularExpression("PurchaseReturn|SalesCreditNote")]
    public string SourceType { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int SourceId { get; set; }

    [MaxLength(60)]
    public string SupplierCreditNoteNumber { get; set; } = "";

    public bool ComplianceConfirmed { get; set; }
    public bool RecipientItcChecked { get; set; }

    public List<InvoiceTaxAdjustmentLineRequest> Lines { get; set; } = [];
}

public sealed class InvoiceTaxAdjustmentLineRequest
{
    [Range(1, int.MaxValue)]
    public int SourceLineId { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal TaxableAmount { get; set; }
}

public sealed record InvoiceTaxAdjustmentLineResponse(
    int SourceLineId, decimal TaxableAmount,
    decimal Cgst, decimal Sgst, decimal Igst);

public sealed record InvoiceTaxAdjustmentResponse(
    int Id, int InvoiceTaxPostingId, string SourceType, int SourceId,
    string SourceNumber, DateOnly AdjustmentDate, string Reason,
    decimal TaxableAmount, decimal Cgst, decimal Sgst, decimal Igst,
    DateTime PostedUtc, IReadOnlyList<InvoiceTaxAdjustmentLineResponse> Lines);

public sealed record TaxAdjustmentRegisterSummary(
    decimal PurchaseTaxableReductions, decimal PurchaseCgstReductions,
    decimal PurchaseSgstReductions, decimal PurchaseIgstReductions,
    decimal OutputTaxableReductions, decimal OutputCgstReductions,
    decimal OutputSgstReductions, decimal OutputIgstReductions);

public sealed class SupplierTdsWithholdingRequest
{
    [Range(1, int.MaxValue)]
    public int PurchaseInvoiceId { get; set; }

    public DateOnly DeductionDate { get; set; }

    [Required, MaxLength(100)]
    public string Reference { get; set; } = "";

    public bool ComplianceConfirmed { get; set; }
}

public sealed record SupplierTdsWithholdingResponse(
    int Id, int PurchaseInvoiceId, int InvoiceTaxPostingId,
    DateOnly DeductionDate, string Reference, string Section,
    decimal TaxableBase, decimal Rate, decimal Amount, DateTime PostedUtc);
