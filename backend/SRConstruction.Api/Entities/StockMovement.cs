namespace SRConstruction.Api.Entities;

public enum StockMovementKind
{
    Adjustment = 1,
    SiteIssue = 2
}

public sealed class StockMovement
{
    public int Id { get; set; }
    public int? SiteId { get; set; }
    public int? WarehouseId { get; set; }
    public int? AdjustmentVoucherId { get; set; }
    public Guid? AdjustmentRequestId { get; set; }
    public int MaterialId { get; set; }
    public int? IssueVoucherId { get; set; }
    public Guid? IssueRequestId { get; set; }
    public StockMovementKind Kind { get; set; }
    public decimal BookQuantity { get; set; }
    public decimal QuantityChange { get; set; }
    public decimal? IssueCost { get; set; }
    public string Reason { get; set; } = "";
    public string WorkFront { get; set; } = "";
    public string IssuedTo { get; set; } = "";
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public Site? Site { get; set; }
    public Warehouse? Warehouse { get; set; }
    public Material Material { get; set; } = null!;
}
