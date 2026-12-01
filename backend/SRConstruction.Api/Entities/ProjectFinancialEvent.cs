namespace SRConstruction.Api.Entities;

public sealed class ProjectFinancialEvent
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string Action { get; set; } = "";
    public string Reason { get; set; } = "";
    public int PerformedByUserId { get; set; }
    public DateTime PerformedUtc { get; set; }
}
