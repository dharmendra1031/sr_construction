namespace SRConstruction.Api.Entities;

public sealed class SupplierPaymentReversal
{
    public int Id { get; set; }
    public int PurchasePaymentId { get; set; }
    public DateOnly ReversalDate { get; set; }
    public string Reason { get; set; } = "";
    public bool FundsRestoredConfirmed { get; set; }
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public PurchasePayment Payment { get; set; } = null!;
}
