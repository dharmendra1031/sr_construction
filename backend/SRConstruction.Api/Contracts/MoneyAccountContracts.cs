using System.ComponentModel.DataAnnotations;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Contracts;

public sealed class MoneyAccountRequest
{
    [Required, MaxLength(30)]
    public string Code { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    public MoneyAccountType Type { get; set; }

    [MaxLength(120)]
    public string BankName { get; set; } = "";

    [RegularExpression(@"^$|^[0-9]{4}$")]
    public string AccountLast4 { get; set; } = "";

    public DateOnly OpeningDate { get; set; }

    [Range(typeof(decimal), "0", "1000000000000")]
    public decimal OpeningBalance { get; set; }
}

public sealed record MoneyAccountResponse(
    int Id, string Code, string Name, string Type, string BankName,
    string AccountLast4, DateOnly OpeningDate, decimal OpeningBalance,
    decimal Balance, bool IsActive, DateTime CreatedUtc);

public sealed class MoneyTransferRequest
{
    [Range(1, int.MaxValue)]
    public int FromAccountId { get; set; }

    [Range(1, int.MaxValue)]
    public int ToAccountId { get; set; }

    [Required, MaxLength(80)]
    public string Reference { get; set; } = "";

    public DateOnly TransferDate { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal Amount { get; set; }

    [MaxLength(300)]
    public string Notes { get; set; } = "";
}

public sealed record MoneyTransferResponse(
    int Id, string Reference, DateOnly TransferDate,
    int FromAccountId, string FromAccountName,
    int ToAccountId, string ToAccountName,
    decimal Amount, string Notes, DateTime PostedUtc);
