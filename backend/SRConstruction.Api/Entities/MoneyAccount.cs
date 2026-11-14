namespace SRConstruction.Api.Entities;

public enum MoneyAccountType
{
    Cash = 1,
    Bank = 2
}

public sealed class MoneyAccount
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public MoneyAccountType Type { get; set; }
    public string BankName { get; set; } = "";
    public string AccountLast4 { get; set; } = "";
    public DateOnly OpeningDate { get; set; }
    public decimal OpeningBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int CreatedByUserId { get; set; }
}
