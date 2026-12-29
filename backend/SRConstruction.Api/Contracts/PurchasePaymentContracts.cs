using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class PurchasePaymentRequest
{
    [Range(1, int.MaxValue)]
    public int PurchaseInvoiceId { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal Amount { get; set; }

    public DateOnly PaymentDate { get; set; }

    // A selected paying account posts payable and Cash/Bank together.
    [Range(1, int.MaxValue)] public int? MoneyAccountId { get; set; }

    [Required, RegularExpression("Cash|BankTransfer")]
    public string Method { get; set; } = "";

    [Required, MaxLength(100)]
    public string Reference { get; set; } = "";

    [MaxLength(300)]
    public string Notes { get; set; } = "";
}

public sealed record PurchasePaymentResponse(
    int Id, int PurchaseInvoiceId, int SupplierId, string SupplierName,
    string InvoiceNumber,
    decimal Amount, DateOnly PaymentDate, string Method, string Reference,
    string Notes, DateTime RecordedUtc, int? MoneyAccountId,
    bool IsReversed, DateOnly? ReversalDate, string? ReversalReason);

public sealed record SupplierOutstandingResponse(
    int SupplierId, string SupplierCode, string SupplierName,
    decimal Invoiced, decimal Paid, decimal Outstanding,
    decimal WithheldTds = 0m, decimal DirectCashIn = 0m, decimal DirectCashOut = 0m);

public sealed class PurchasePaymentVoucherRequest
{
    public DateOnly PaymentDate { get; set; }
    [Range(1, int.MaxValue)] public int? MoneyAccountId { get; set; }
    [Required, RegularExpression("Cash|BankTransfer")] public string Method { get; set; } = "";
    [Required, MaxLength(100)] public string Reference { get; set; } = "";
    [MaxLength(300)] public string Notes { get; set; } = "";
    [Required, MinLength(1), MaxLength(50)] public List<PurchasePaymentLineRequest> Lines { get; set; } = [];
}
public sealed class PurchasePaymentLineRequest
{
    [Range(1, int.MaxValue)] public int PurchaseInvoiceId { get; set; }
    [Range(typeof(decimal), "0.01", "1000000000000")] public decimal Amount { get; set; }
}
public sealed record PurchasePaymentVoucherResponse(int Id, IReadOnlyList<PurchasePaymentResponse> Lines)
{
    public decimal Amount => Lines.Sum(x => x.Amount);
    public int LineCount => Lines.Count;
}
