namespace SRConstruction.Api.Entities;

public sealed class CustomerReceiptReversal
{
    public int Id { get; set; }
    public int CustomerReceiptId { get; set; }
    public DateOnly ReversalDate { get; set; }
    public string Reason { get; set; } = "";
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public CustomerReceipt Receipt { get; set; } = null!;
}
