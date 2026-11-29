using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class StockAdjustmentRequest
{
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
    int Id, int SiteId, int ProjectId, string ProjectName, string SiteName,
    int MaterialId, string MaterialName, string Unit,
    decimal BookQuantity, decimal PhysicalQuantity, decimal Difference,
    string Reason, DateTime PostedUtc);

public sealed record SiteMaterialIssueResponse(
    int Id, int SiteId, int ProjectId, string ProjectName, string SiteName,
    int MaterialId, string MaterialName, string Unit,
    decimal Quantity, decimal BalanceAfter, string WorkFront,
    string IssuedTo, DateTime PostedUtc, decimal? IssueCost = null);

public sealed record SiteIssueCostSummary(decimal PostedIssueCost, int ValuedIssueCount, int UnvaluedIssueCount);
