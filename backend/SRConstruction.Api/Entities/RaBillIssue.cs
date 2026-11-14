namespace SRConstruction.Api.Entities;

public sealed class RaBillIssue
{
    public int Id { get; set; }
    public int RaBillId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime IssuedUtc { get; set; } = DateTime.UtcNow;
    public int IssuedByUserId { get; set; }

    public RaBill RaBill { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public List<SalesCreditNote> CreditNotes { get; set; } = [];
    public List<CustomerReceipt> Receipts { get; set; } = [];
}
