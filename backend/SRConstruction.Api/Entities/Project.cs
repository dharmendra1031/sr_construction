namespace SRConstruction.Api.Entities;

public sealed class Project
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string ClientName { get; set; } = "";
    public string Location { get; set; } = "";
    public string ManagerName { get; set; } = "";
    public decimal ContractValue { get; set; }
    public decimal ProgressPercentage { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Site> Sites { get; set; } = new List<Site>();
}
