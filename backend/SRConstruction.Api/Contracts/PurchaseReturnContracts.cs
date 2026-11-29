using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class PurchaseReturnRequest
{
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
