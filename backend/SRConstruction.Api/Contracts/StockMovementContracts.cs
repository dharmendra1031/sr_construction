using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class StockAdjustmentRequest
{
    // Optional for legacy callers; supply the same ID when retrying a posting.
    public Guid? RequestId { get; set; }
    public decimal? BookQuantity { get; set; }

    [Range(1, int.MaxValue)]
    public int SiteId { get; set; }

    [Range(1, int.MaxValue)]
    public int MaterialId { get; set; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal PhysicalQuantity { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed class SiteMaterialIssueRequest
{
    // Optional for legacy callers; supply the same ID when retrying a posting.
    public Guid? RequestId { get; set; }

    [Range(1, int.MaxValue)]
    public int SiteId { get; set; }

    [Range(1, int.MaxValue)]
    public int MaterialId { get; set; }

    [Range(typeof(decimal), "0.001", "1000000")]
    public decimal Quantity { get; set; }

    [Required, MaxLength(150)]
    public string WorkFront { get; set; } = "";

    [Required, MaxLength(120)]
    public string IssuedTo { get; set; } = "";
}

public sealed record StockAdjustmentResponse(
    int Id, int? SiteId, int? ProjectId, string? ProjectName, string? SiteName,
    int MaterialId, string MaterialName, string Unit,
    decimal BookQuantity, decimal PhysicalQuantity, decimal Difference,
    string Reason, DateTime PostedUtc, int? WarehouseId = null, string? WarehouseName = null);

public sealed record SiteMaterialIssueResponse(
    int Id, int SiteId, int ProjectId, string ProjectName, string SiteName,
    int MaterialId, string MaterialName, string Unit,
    decimal Quantity, decimal BalanceAfter, string WorkFront,
    string IssuedTo, DateTime PostedUtc, decimal? IssueCost = null);

public sealed record SiteIssueCostSummary(decimal PostedIssueCost, int ValuedIssueCount, int UnvaluedIssueCount,
    int VoucherCount = 0, int FullyValuedVoucherCount = 0, int IncompleteVoucherCount = 0);

public sealed class SiteMaterialIssueVoucherRequest
{
    [Range(1, int.MaxValue)] public int SiteId { get; set; }
    [Required, MaxLength(150)] public string WorkFront { get; set; } = "";
    [Required, MaxLength(120)] public string IssuedTo { get; set; } = "";
    public Guid RequestId { get; set; }
    [Required, MinLength(1), MaxLength(50)]
    public List<SiteMaterialIssueLineRequest> Lines { get; set; } = [];
}

public sealed class SiteMaterialIssueLineRequest
{
    [Range(1, int.MaxValue)] public int MaterialId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
}

public sealed record SiteMaterialIssueVoucherResponse(
    int Id, int SiteId, int ProjectId, string ProjectName, string SiteName,
    string WorkFront, string IssuedTo, DateTime PostedUtc,
    IReadOnlyList<SiteMaterialIssueResponse> Lines, decimal? IssueCost);

public sealed class StockAdjustmentVoucherRequest
{
    [Range(1, int.MaxValue)] public int? SiteId { get; set; }
    [Range(1, int.MaxValue)] public int? WarehouseId { get; set; }
    public Guid RequestId { get; set; }
    [Required, MaxLength(200)] public string Reason { get; set; } = "";
    [Required, MinLength(1), MaxLength(50)] public List<StockAdjustmentLineRequest> Lines { get; set; } = [];
}
public sealed class StockAdjustmentLineRequest
{
    [Range(1, int.MaxValue)] public int MaterialId { get; set; }
    [Range(typeof(decimal), "0", "1000000")] public decimal PhysicalQuantity { get; set; }
    // The stock shown when the count was entered. Reject a stale physical count.
    [Range(typeof(decimal), "0", "1000000000000000")] public decimal BookQuantity { get; set; }
}
public sealed record StockAdjustmentVoucherResponse(int Id, IReadOnlyList<StockAdjustmentResponse> Lines)
{
    public int LineCount => Lines.Count;
}
