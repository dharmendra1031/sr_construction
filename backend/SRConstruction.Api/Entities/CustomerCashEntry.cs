namespace SRConstruction.Api.Entities;

// Direct customer money movements, independent of any invoice.
public sealed class CustomerCashEntry
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int? ProjectId { get; set; }
    public int MoneyAccountId { get; set; }
    public string Direction { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly EntryDate { get; set; }
    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";
    public Guid RequestId { get; set; }
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }
    public Customer Customer { get; set; } = null!;
    public Project? Project { get; set; }
    public MoneyAccount Account { get; set; } = null!;
}
