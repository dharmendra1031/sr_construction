namespace SRConstruction.Api.Entities;

public sealed class RaBill
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string BillNumber { get; set; } = "";
    public DateOnly BillDate { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string Notes { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int CreatedByUserId { get; set; }

    public RaBillIssue? Issue { get; set; }
    public Project Project { get; set; } = null!;
    public List<RaBillLine> Lines { get; set; } = [];
}

public sealed class RaBillLine
{
    public int Id { get; set; }
    public int RaBillId { get; set; }
    public string Description { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }

    public RaBill RaBill { get; set; } = null!;
}
