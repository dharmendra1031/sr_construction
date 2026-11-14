namespace SRConstruction.Api.Entities;

public sealed class SalesCreditNote
{
    public int Id { get; set; }
    public int RaBillIssueId { get; set; }
    public string CreditNumber { get; set; } = "";
    public DateOnly CreditDate { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public RaBillIssue Issue { get; set; } = null!;
}
