using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class ProjectRequest
{
    [Required, MaxLength(30)]
    public string Code { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int CustomerId { get; set; }

    [Required, MaxLength(200)]
    public string Location { get; set; } = "";

    [Required, MaxLength(120)]
    public string ManagerName { get; set; } = "";

    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal? ContractValue { get; set; }

    [Range(typeof(decimal), "0", "100")]
    public decimal ProgressPercentage { get; set; }
}

public sealed class SiteRequest
{
    [Range(1, int.MaxValue)]
    public int ProjectId { get; set; }

    [Required, MaxLength(30)]
    public string Code { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [Required, MaxLength(200)]
    public string Location { get; set; } = "";

    [Required, MaxLength(120)]
    public string SupervisorName { get; set; } = "";

    [Required, MaxLength(120)]
    public string WorkStage { get; set; } = "";
}

public sealed class MaterialRequest
{
    [Required, MaxLength(30)]
    public string Code { get; set; } = "";

    [MaxLength(150)]
    public string? Name { get; set; }

    [Required, MaxLength(80)]
    public string Category { get; set; } = "";

    // Nullable to retain already-posted materials and old API clients without rewriting stock.
    public int? ClassificationId { get; set; }
    public int? UnitId { get; set; }

    [Required, MaxLength(30)]
    public string Unit { get; set; } = "";

    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal StandardRate { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999")]
    public decimal ReorderLevel { get; set; }
}

public sealed class StatusRequest
{
    public bool IsActive { get; set; }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record ProjectResponse(
    int Id, string Code, string Name, string ClientName,
    string Location, string ManagerName, decimal ContractValue,
    decimal ProgressPercentage, bool IsActive, int CustomerId, DateTime? FinanciallyClosedUtc = null);

public sealed record SiteResponse(
    int Id, int ProjectId, string ProjectName, string Code, string Name,
    string Location, string SupervisorName, string WorkStage, bool IsActive);

public sealed record MaterialResponse(
    int Id, string Code, string Name, string Category, string Unit,
    decimal StandardRate, decimal ReorderLevel, bool IsActive,
    int? ClassificationId = null, int? UnitId = null);

public sealed record ProjectClosingCheckResponse(
    int ProjectId, bool IsOperationallyCompleted, int ActiveSiteCount,
    int SiteStockOrTransitCount, int PendingPurchaseCount, int PendingRaBillCount,
    decimal ClientOutstanding, int UnsettledRaBillCount,
    decimal SupplierOutstanding, int UnsettledPurchaseCount,
    decimal UnfundedPaymentAmount, int UnfundedPaymentCount,
    bool CanClose, IReadOnlyList<string> Blockers);

public sealed class ProjectFinancialTransitionRequest
{
    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed record ProjectFinancialEventResponse(
    int Id, string Action, string Reason, int PerformedByUserId, DateTime PerformedUtc);
