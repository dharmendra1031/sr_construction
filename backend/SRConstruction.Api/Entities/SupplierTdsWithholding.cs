namespace SRConstruction.Api.Entities;

public sealed class SupplierTdsWithholding
{
    public int Id { get; set; }
    public int PurchaseInvoiceId { get; set; }
    public int InvoiceTaxPostingId { get; set; }
    public DateOnly DeductionDate { get; set; }
    public string Section { get; set; } = "";
    public string Reference { get; set; } = "";
    public decimal TaxableBase { get; set; }
    public decimal Rate { get; set; }
    public decimal Amount { get; set; }
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public PurchaseInvoice Invoice { get; set; } = null!;
    public InvoiceTaxPosting TaxPosting { get; set; } = null!;
}
