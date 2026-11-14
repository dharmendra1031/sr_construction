using Microsoft.AspNetCore.Identity;

namespace SRConstruction.Api.Entities;

public sealed class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = "";
    public string Role { get; set; } = UserRoles.Viewer;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string ProjectManager = "ProjectManager";
    public const string StoreKeeper = "StoreKeeper";
    public const string Accountant = "Accountant";
    public const string Viewer = "Viewer";

    public const string ProjectEditors = Admin + "," + ProjectManager;
    public const string MaterialEditors = Admin + "," + ProjectManager + "," + StoreKeeper;
    public const string SupplierEditors = Admin + "," + Accountant;
    public const string CustomerEditors = Admin + "," + Accountant;
    public const string StockEditors = Admin + "," + StoreKeeper;

    public static readonly string[] All =
        [Admin, ProjectManager, StoreKeeper, Accountant, Viewer];

    public static bool IsValid(string role) => All.Contains(role, StringComparer.Ordinal);
}
