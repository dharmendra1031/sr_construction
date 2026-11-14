namespace SRConstruction.Api.Entities;

public sealed class MoneyTransfer
{
    public int Id { get; set; }
    public int FromAccountId { get; set; }
    public int ToAccountId { get; set; }
    public string Reference { get; set; } = "";
    public DateOnly TransferDate { get; set; }
    public decimal Amount { get; set; }
    public string Notes { get; set; } = "";
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public MoneyAccount FromAccount { get; set; } = null!;
    public MoneyAccount ToAccount { get; set; } = null!;
}
