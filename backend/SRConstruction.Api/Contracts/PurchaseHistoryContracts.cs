namespace SRConstruction.Api.Contracts;

public sealed record PurchaseHistoryResponse(
    int Id, int PurchaseInvoiceId, string InvoiceNumber, DateOnly InvoiceDate,
    DateTime ReceivedUtc, int SupplierId, string SupplierName, int? SiteId,
    string? SiteName, int? ProjectId, string? ProjectName, int MaterialId,
    string MaterialCode, string MaterialName, string Unit, decimal Quantity,
    decimal ReturnedQuantity, decimal NetQuantity, decimal UnitPrice,
    decimal GrossAmount, decimal ReturnedAmount, decimal NetAmount, int? WarehouseId = null, string? WarehouseName = null);

public sealed record PurchaseHistoryInvoiceResponse(int Id, IReadOnlyList<PurchaseHistoryResponse> Lines)
{
    public int LineCount => Lines.Count;
    public decimal GrossAmount => Lines.Sum(x => x.GrossAmount);
    public decimal ReturnedAmount => Lines.Sum(x => x.ReturnedAmount);
    public decimal NetAmount => Lines.Sum(x => x.NetAmount);
}
