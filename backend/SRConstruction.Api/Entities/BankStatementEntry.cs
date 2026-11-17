namespace SRConstruction.Api.Entities;

public sealed class BankStatementEntry
{
    public int Id { get; set; }
    public int BankAccountId { get; set; }
    public DateOnly TransactionDate { get; set; }
    public string Reference { get; set; } = "";
    public string Description { get; set; } = "";
    public string Direction { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int CreatedByUserId { get; set; }
    public string? MatchedSourceKind { get; set; }
    public int? MatchedSourceId { get; set; }
    public DateTime? MatchedUtc { get; set; }
    public int? MatchedByUserId { get; set; }

    public MoneyAccount Account { get; set; } = null!;
}
