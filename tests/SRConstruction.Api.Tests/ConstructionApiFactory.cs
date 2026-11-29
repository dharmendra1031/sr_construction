using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Tests;

public sealed class ConstructionApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@srconstruction.test";
    public const string TestPassword = "StrongTestPassword#42";

    private static int _sequence;
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ConstructionApiFactory() => _connection.Open();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Auth:SigningKey"] = "SRConstructionAuthenticationTestingSecretKey2026__"
            }));

        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedTimeProvider(
                new DateTimeOffset(2026, 11, 26, 11, 44, 59, TimeSpan.Zero))));
            services.RemoveAll<DbContextOptions<ConstructionDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ConstructionDbContext>>();
            services.AddDbContext<ConstructionDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }

    public void Initialize()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
        db.Database.EnsureCreated();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        if (users.FindByEmailAsync(AdminEmail).GetAwaiter().GetResult() is not null)
            return;

        var admin = new AppUser
        {
            UserName = AdminEmail,
            Email = AdminEmail,
            FullName = "Test Administrator",
            Role = UserRoles.Admin
        };
        var created = users.CreateAsync(admin, TestPassword).GetAwaiter().GetResult();
        if (!created.Succeeded)
            throw new InvalidOperationException(
                string.Join("; ", created.Errors.Select(x => x.Description)));
    }

    public HttpClient CreateAuthenticatedClient(string role = UserRoles.Admin)
    {
        Initialize();
        var email = role == UserRoles.Admin
            ? AdminEmail
            : $"staff{Interlocked.Increment(ref _sequence)}@srconstruction.test";

        if (role != UserRoles.Admin)
        {
            using var scope = Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email, Email = email, FullName = "Test Staff", Role = role
            };
            var created = users.CreateAsync(user, TestPassword).GetAwaiter().GetResult();
            if (!created.Succeeded)
                throw new InvalidOperationException(
                    string.Join("; ", created.Errors.Select(x => x.Description)));
        }

        var client = CreateClient();
        var response = client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = TestPassword })
            .GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();

        var login = response.Content.ReadFromJsonAsync<LoginResponse>()
            .GetAwaiter().GetResult()
            ?? throw new InvalidOperationException("Login did not return an access token.");

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}
