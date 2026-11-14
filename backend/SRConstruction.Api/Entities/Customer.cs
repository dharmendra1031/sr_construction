namespace SRConstruction.Api.Entities;

public sealed class Customer
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string City { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
