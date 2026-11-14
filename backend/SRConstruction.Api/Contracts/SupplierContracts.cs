using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class SupplierRequest
{
    [Required, MaxLength(30)]
    public string Code { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(120)]
    public string ContactName { get; set; } = "";

    [MaxLength(20)]
    public string Phone { get; set; } = "";

    [MaxLength(100)]
    public string City { get; set; } = "";
}

public sealed record SupplierResponse(
    int Id, string Code, string Name, string ContactName,
    string Phone, string City, bool IsActive,
    decimal? OutstandingBalance);
