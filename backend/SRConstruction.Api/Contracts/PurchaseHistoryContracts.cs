namespace SRConstruction.Api.Contracts;

public sealed record PurchaseHistoryResponse(
    int Id, int PurchaseInvoiceId, string InvoiceNumber, DateOnly InvoiceDate,
    DateTime ReceivedUtc, int SupplierId, string SupplierName, int? SiteId,
    string? SiteName, int? ProjectId, string? ProjectName, int MaterialId,
    string MaterialCode, string MaterialName, string Unit, decimal Quantity,
    decimal ReturnedQuantity, decimal NetQuantity, decimal UnitPrice,
    decimal GrossAmount, decimal ReturnedAmount, decimal NetAmount, int? WarehouseId = null, string? WarehouseName = null);
