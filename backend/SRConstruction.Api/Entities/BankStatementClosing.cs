namespace SRConstruction.Api.Entities;

public sealed class BankStatementClosing
{
    public int Id { get; set; }
    public int BankAccountId { get; set; }
    public DateOnly ClosingDate { get; set; }
    public decimal ClosingBalance { get; set; }
    public DateTime RecordedUtc { get; set; } = DateTime.UtcNow;
    public int RecordedByUserId { get; set; }

    public MoneyAccount Account { get; set; } = null!;
}
