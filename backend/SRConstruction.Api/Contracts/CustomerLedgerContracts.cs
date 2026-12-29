using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed record CustomerLedgerEntryResponse(
    int Id, string Type, int CustomerId, string CustomerName,
    int? RaBillId, string? RaBillNumber, int? ProjectId, string? ProjectName,
    string Number, DateOnly Date, DateTime PostedUtc,
    string Description, decimal Debit, decimal Credit, decimal Balance, decimal CashIn = 0m, decimal CashOut = 0m);

public sealed class CustomerCashEntryRequest
{
    [Range(1, int.MaxValue)] public int CustomerId { get; set; }
    [Range(1, int.MaxValue)] public int? ProjectId { get; set; }
    [Range(1, int.MaxValue)] public int MoneyAccountId { get; set; }
    [Required, RegularExpression("In|Out")] public string Direction { get; set; } = "";
    [Range(typeof(decimal), "0.01", "1000000000000")] public decimal Amount { get; set; }
    public DateOnly EntryDate { get; set; }
    [MaxLength(100)] public string? Reference { get; set; }
    [MaxLength(300)] public string? Notes { get; set; }
    public Guid RequestId { get; set; }
}

public sealed record CustomerCashEntryResponse(int Id, int CustomerId, int MoneyAccountId,
    string Direction, decimal Amount, DateOnly EntryDate, string Reference, string Notes, int? ProjectId = null);
