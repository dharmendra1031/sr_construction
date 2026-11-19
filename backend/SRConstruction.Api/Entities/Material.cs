namespace SRConstruction.Api.Entities;

public sealed class Material
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Unit { get; set; } = "";
    public int? ClassificationId { get; set; }
    public int? UnitId { get; set; }
    public decimal StandardRate { get; set; }
    public decimal ReorderLevel { get; set; }
    public bool IsActive { get; set; } = true;
}
