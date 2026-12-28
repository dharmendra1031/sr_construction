using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class PurchaseInvoiceDraftRequest
{
    [Range(1, int.MaxValue)]
    public int SupplierId { get; set; }

    [Range(1, int.MaxValue)]
    public int? SiteId { get; set; }

    [Range(1, int.MaxValue)]
    public int? WarehouseId { get; set; }

    [Required, MaxLength(60)]
    public string InvoiceNumber { get; set; } = "";

    public DateOnly InvoiceDate { get; set; }

    // Optional on the existing draft endpoints. Omitted means save draft only.
    public bool ReceiveNow { get; set; }

    [MaxLength(500)]
    public string Notes { get; set; } = "";

    [Required, MinLength(1), MaxLength(50)]
    public List<PurchaseInvoiceLineRequest> Lines { get; set; } = [];
}

public sealed class PurchaseInvoiceLineRequest
{
    [Range(1, int.MaxValue)]
    public int MaterialId { get; set; }

    [Range(typeof(decimal), "0.001", "1000000")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal UnitPrice { get; set; }
}

public sealed record PurchaseInvoiceLineResponse(
    int Id, int MaterialId, string MaterialCode, string MaterialName,
    string Unit, decimal Quantity, decimal UnitPrice, decimal Amount,
    decimal ReturnedQuantity, decimal ReturnableQuantity);

public sealed record PurchaseInvoiceResponse(
    int Id, int SupplierId, string SupplierName,
    int? SiteId, string? SiteName, int? ProjectId, string? ProjectName,
    string InvoiceNumber, DateOnly InvoiceDate, string Notes,
    string Status, decimal Amount, DateTime CreatedUtc,
    IReadOnlyList<PurchaseInvoiceLineResponse> Lines, decimal? Outstanding,
    decimal ReturnedAmount, int? WarehouseId = null, string? WarehouseName = null,
    string? DraftVersion = null, DateTime? CancelledUtc = null,
    int? CancelledByUserId = null, string? CancellationReason = null);

public sealed class PurchaseDraftCancellationRequest
{
    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed record PurchaseReceiptResponse(
    int Id, int PurchaseInvoiceId, int? SiteId, string InvoiceNumber,
    DateTime ReceivedUtc, decimal Amount, int? WarehouseId = null);
