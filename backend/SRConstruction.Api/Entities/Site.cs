namespace SRConstruction.Api.Entities;

public sealed class Site
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string SupervisorName { get; set; } = "";
    public string WorkStage { get; set; } = "";
    public bool IsActive { get; set; } = true;

    public Project Project { get; set; } = null!;
}
