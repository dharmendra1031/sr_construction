using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class SupplierCashEntryRequest
{
    [Range(1, int.MaxValue)] public int SupplierId { get; set; }
    [Range(1, int.MaxValue)] public int MoneyAccountId { get; set; }
    [Required, RegularExpression("In|Out")] public string Direction { get; set; } = "";
    [Range(typeof(decimal), "0.01", "1000000000000")] public decimal Amount { get; set; }
    public DateOnly EntryDate { get; set; }
    [MaxLength(100)] public string? Reference { get; set; }
    [MaxLength(300)] public string? Notes { get; set; }
    public Guid RequestId { get; set; }
}

public sealed record SupplierCashEntryResponse(int Id, int SupplierId, int MoneyAccountId,
    string Direction, decimal Amount, DateOnly EntryDate, string Reference, string Notes);
