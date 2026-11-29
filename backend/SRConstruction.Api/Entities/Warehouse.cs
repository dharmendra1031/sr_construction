namespace SRConstruction.Api.Entities;

public sealed class Warehouse
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string SupervisorName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
