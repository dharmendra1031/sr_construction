namespace SRConstruction.Api.Entities;

public sealed class PurchasePayment
{
    public int Id { get; set; }
    public int PurchaseInvoiceId { get; set; }
    public int? VoucherId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaymentDate { get; set; }
    public string Method { get; set; } = "";
    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime RecordedUtc { get; set; } = DateTime.UtcNow;
    public int RecordedByUserId { get; set; }

    public PurchaseInvoice Invoice { get; set; } = null!;
    public SupplierPaymentAllocation? Allocation { get; set; }
    public SupplierPaymentReversal? Reversal { get; set; }
}
