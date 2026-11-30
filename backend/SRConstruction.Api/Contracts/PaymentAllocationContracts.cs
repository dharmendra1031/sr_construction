using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class CustomerReceiptRequest
{
    [Range(1, int.MaxValue)]
    public int RaBillId { get; set; }

    [Range(1, int.MaxValue)]
    public int MoneyAccountId { get; set; }

    [Required, MaxLength(100)]
    public string Reference { get; set; } = "";

    public DateOnly ReceiptDate { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal Amount { get; set; }

    [MaxLength(300)]
    public string Notes { get; set; } = "";
}

public sealed record CustomerReceiptResponse(
    int Id, int RaBillId, string RaBillNumber,
    int CustomerId, string CustomerName,
    int MoneyAccountId, string MoneyAccountName,
    string Reference, DateOnly ReceiptDate, decimal Amount,
    string Notes, DateTime PostedUtc, bool IsReversed,
    DateOnly? ReversalDate, string? ReversalReason);

public sealed class SupplierPaymentAllocationRequest
{
    [Range(1, int.MaxValue)]
    public int PurchasePaymentId { get; set; }

    [Range(1, int.MaxValue)]
    public int MoneyAccountId { get; set; }
}

public sealed record SupplierPaymentAllocationResponse(
    int Id, int PurchasePaymentId, int PurchaseInvoiceId,
    int SupplierId, string SupplierName,
    int MoneyAccountId, string MoneyAccountName,
    string Reference, DateOnly PaymentDate, decimal Amount,
    DateTime AllocatedUtc);

public sealed class CustomerReceiptVoucherRequest
{
    [Range(1, int.MaxValue)] public int MoneyAccountId { get; set; }
    [Required, MaxLength(100)] public string Reference { get; set; } = "";
    public DateOnly ReceiptDate { get; set; }
    [MaxLength(300)] public string Notes { get; set; } = "";
    [Required, MinLength(1), MaxLength(50)] public List<CustomerReceiptLineRequest> Lines { get; set; } = [];
}
public sealed class CustomerReceiptLineRequest
{
    [Range(1, int.MaxValue)] public int RaBillId { get; set; }
    [Range(typeof(decimal), "0.01", "1000000000000")] public decimal Amount { get; set; }
}
public sealed record CustomerReceiptVoucherResponse(int Id, IReadOnlyList<CustomerReceiptResponse> Lines)
{
    public decimal Amount => Lines.Sum(x => x.Amount);
    public int LineCount => Lines.Count;
}
