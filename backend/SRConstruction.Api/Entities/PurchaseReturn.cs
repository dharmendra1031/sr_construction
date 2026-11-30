namespace SRConstruction.Api.Entities;

public sealed class PurchaseReturn
{
    public int Id { get; set; }
    public int PurchaseInvoiceLineId { get; set; }
    public int? VoucherId { get; set; }
    public Guid? RequestId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public PurchaseInvoiceLine Line { get; set; } = null!;
}
