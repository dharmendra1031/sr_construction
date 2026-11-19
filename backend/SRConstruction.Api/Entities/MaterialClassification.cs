namespace SRConstruction.Api.Entities;

public sealed class MaterialClassification
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Level { get; set; } = "";
    public int? ParentId { get; set; }
    public bool IsActive { get; set; } = true;
}
