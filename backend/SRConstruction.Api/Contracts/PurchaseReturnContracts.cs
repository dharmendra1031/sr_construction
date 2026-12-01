using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class PurchaseReturnRequest
{
    // Optional for legacy callers; supply the same ID when retrying a posting.
    public Guid? RequestId { get; set; }

    [Range(1, int.MaxValue)]
    public int PurchaseInvoiceLineId { get; set; }

    [Range(typeof(decimal), "0.001", "1000000")]
    public decimal Quantity { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed record PurchaseReturnResponse(
    int Id, int PurchaseInvoiceId, int PurchaseInvoiceLineId,
    int SupplierId, string SupplierName, string InvoiceNumber,
    int? SiteId, string? SiteName, int MaterialId, string MaterialName,
    string Unit, decimal Quantity, decimal Amount, string Reason, DateTime PostedUtc, int? WarehouseId = null, string? WarehouseName = null);

public sealed class PurchaseReturnVoucherRequest
{
    [Range(1, int.MaxValue)] public int PurchaseInvoiceId { get; set; }
    public Guid RequestId { get; set; }
    [Required, MaxLength(200)] public string Reason { get; set; } = "";
    [Required, MinLength(1), MaxLength(50)]
    public List<PurchaseReturnLineRequest> Lines { get; set; } = [];
}

public sealed class PurchaseReturnLineRequest
{
    [Range(1, int.MaxValue)] public int PurchaseInvoiceLineId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
}

public sealed record PurchaseReturnVoucherResponse(
    int Id, int PurchaseInvoiceId, int SupplierId, string SupplierName, string InvoiceNumber,
    int? SiteId, string? SiteName, int? WarehouseId, string? WarehouseName,
    string Reason, DateTime PostedUtc, decimal Amount, IReadOnlyList<PurchaseReturnResponse> Lines);
