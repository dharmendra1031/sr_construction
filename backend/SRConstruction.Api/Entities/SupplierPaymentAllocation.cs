namespace SRConstruction.Api.Entities;

public sealed class SupplierPaymentAllocation
{
    public int Id { get; set; }
    public int PurchasePaymentId { get; set; }
    public int MoneyAccountId { get; set; }
    public DateTime AllocatedUtc { get; set; } = DateTime.UtcNow;
    public int AllocatedByUserId { get; set; }

    public PurchasePayment Payment { get; set; } = null!;
    public MoneyAccount Account { get; set; } = null!;
}
