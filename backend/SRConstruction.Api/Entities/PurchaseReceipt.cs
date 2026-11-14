namespace SRConstruction.Api.Entities;

public sealed class PurchaseReceipt
{
    public int Id { get; set; }
    public int PurchaseInvoiceId { get; set; }
    public DateTime ReceivedUtc { get; set; } = DateTime.UtcNow;
    public int ReceivedByUserId { get; set; }

    public PurchaseInvoice Invoice { get; set; } = null!;
}
