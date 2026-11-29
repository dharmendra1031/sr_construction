using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class WarehouseRequest
{
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    [Required, MaxLength(200)] public string Location { get; set; } = "";
    [MaxLength(120)] public string? SupervisorName { get; set; }
}

public sealed record WarehouseResponse(int Id, string Code, string Name,
    string Location, string SupervisorName, bool IsActive);

// IDs from different location types may overlap. Always use type and ID together.
public sealed record StockLocationResponse(string LocationType, int Id,
    string Code, string Name, int? ProjectId, string? ProjectName, bool IsActive);
