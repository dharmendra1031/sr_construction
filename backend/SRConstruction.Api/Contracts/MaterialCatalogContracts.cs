using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class MaterialClassificationRequest
{
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [Required, RegularExpression("Group|Subgroup|Category")]
    public string Level { get; set; } = "";
    public int? ParentId { get; set; }
}

public sealed record MaterialClassificationResponse(
    int Id, string Code, string Name, string Level, int? ParentId, bool IsActive);

public sealed class MaterialUnitRequest
{
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(80)] public string Name { get; set; } = "";
    [Required, MaxLength(20)] public string Symbol { get; set; } = "";
    [Required, RegularExpression("Weight|Length|Area|Volume|Count|Other")]
    public string UnitType { get; set; } = "";
}

public sealed record MaterialUnitResponse(
    int Id, string Code, string Name, string Symbol, string UnitType, bool IsActive);
