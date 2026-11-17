using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class SupplierPaymentReversalRequest
{
    public DateOnly ReversalDate { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";

    public bool FundsRestoredConfirmed { get; set; }
}

public sealed record SupplierPaymentReversalResponse(
    int Id, int PurchasePaymentId, int PurchaseInvoiceId,
    int? MoneyAccountId, string Reference, decimal Amount,
    DateOnly ReversalDate, string Reason, bool FundsRestoredConfirmed,
    DateTime PostedUtc);
