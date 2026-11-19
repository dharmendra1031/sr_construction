namespace SRConstruction.Api.Entities;

public sealed class MaterialUnit
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Symbol { get; set; } = "";
    public string UnitType { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
