using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class CustomerReceiptReversalRequest
{
    public DateOnly ReversalDate { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed record CustomerReceiptReversalResponse(
    int Id, int CustomerReceiptId, int RaBillId,
    int MoneyAccountId, string Reference, decimal Amount,
    DateOnly ReversalDate, string Reason, DateTime PostedUtc);
