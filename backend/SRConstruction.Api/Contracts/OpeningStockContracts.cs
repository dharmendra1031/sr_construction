using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class OpeningStockRequest
{
    // Optional for legacy callers; supply the same ID when retrying a posting.
    public Guid? RequestId { get; set; }

    [Range(1, int.MaxValue)]
    public int? SiteId { get; set; }

    [Range(1, int.MaxValue)]
    public int? WarehouseId { get; set; }

    [Range(1, int.MaxValue)]
    public int MaterialId { get; set; }

    [Range(typeof(decimal), "0.001", "1000000")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal UnitCost { get; set; }
}

public sealed record OpeningStockResponse(
    int Id, int? SiteId, string? SiteName, int? ProjectId, string? ProjectName,
    int MaterialId, string MaterialName, string Unit,
    decimal Quantity, decimal UnitCost, decimal Value, DateTime PostedUtc,
    int? WarehouseId = null, string? WarehouseName = null);

public sealed record SiteStockBalanceResponse(
    int Id, int? SiteId, string? SiteName, int? ProjectId, string? ProjectName,
    int MaterialId, string MaterialCode, string MaterialName, string Unit,
    decimal Quantity, decimal AverageCost, decimal Value, decimal ReorderLevel,
    int? WarehouseId = null, string? WarehouseName = null);

public sealed record CompanyInventoryValueResponse(decimal SiteStockValue, decimal WarehouseStockValue,
    decimal InTransitValue, decimal TotalInventoryValue, decimal ResolvedTransferLossValue,
    int PendingTransferCount, DateTime CalculatedUtc);

public sealed class OpeningStockVoucherRequest
{
    [Range(1, int.MaxValue)] public int? SiteId { get; set; }
    [Range(1, int.MaxValue)] public int? WarehouseId { get; set; }
    public Guid RequestId { get; set; }
    [Required, MinLength(1), MaxLength(100)] public List<OpeningStockLineRequest> Lines { get; set; } = [];
}
public sealed class OpeningStockLineRequest
{
    [Range(1, int.MaxValue)] public int MaterialId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
    [Range(typeof(decimal), "0", "1000000")] public decimal UnitCost { get; set; }
}
public sealed record OpeningStockVoucherResponse(int Id, IReadOnlyList<OpeningStockResponse> Lines)
{
    public decimal Value => Lines.Sum(x => x.Value);
    public int LineCount => Lines.Count;
}
