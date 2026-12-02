using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

public static class InitialAdminSetup
{
    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var posting = scope.ServiceProvider.GetRequiredService<StockPostingService>();
        await posting.LockAsync("SRStaffAdministration", CancellationToken.None);

        if (await db.Users.AnyAsync())
            throw new InvalidOperationException(
                "Initial admin setup is disabled because user accounts already exist.");

        var email = Environment.GetEnvironmentVariable("SR_ADMIN_EMAIL");
        var password = Environment.GetEnvironmentVariable("SR_ADMIN_PASSWORD");
        var fullName = Environment.GetEnvironmentVariable("SR_ADMIN_NAME");

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(fullName))
            throw new InvalidOperationException(
                "Set SR_ADMIN_EMAIL, SR_ADMIN_PASSWORD and SR_ADMIN_NAME before --init-admin.");

        var user = new AppUser
        {
            UserName = email.Trim(),
            Email = email.Trim(),
            FullName = fullName.Trim(),
            Role = UserRoles.Admin,
            IsActive = true
        };

        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                string.Join("; ", result.Errors.Select(x => x.Description)));

        await transaction.CommitAsync();
        Console.WriteLine("Initial administrator created successfully.");
    }
}
