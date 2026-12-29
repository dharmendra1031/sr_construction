using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class AuthenticationApiTests : IClassFixture<ConstructionApiFactory>
{
    private readonly ConstructionApiFactory _factory;

    public AuthenticationApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task AnonymousRequests_CannotReadMasters()
    {
        using var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/sites")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/materials")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task InvalidLogin_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = ConstructionApiFactory.AdminEmail,
            Password = "IncorrectPassword#42"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ValidLogin_ReturnsNumericUserIdentity()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = ConstructionApiFactory.AdminEmail,
            Password = ConstructionApiFactory.TestPassword
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        Assert.True(login.User.Id > 0);
        Assert.Equal(UserRoles.Admin, login.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
    }

    [Fact]
    public async Task AutomaticSigningKey_IsPrivateToEachServerProcess()
    {
        using var client = _factory.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        // A second host has its own random key, so a session from an old host
        // cannot be accepted after restart. New logins still work without configuration.
        using var restarted = new ConstructionApiFactory();
        using var restartedClient = restarted.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.OK, (await restartedClient.GetAsync("/api/auth/me")).StatusCode);
        restartedClient.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        Assert.Equal(HttpStatusCode.Unauthorized, (await restartedClient.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Login_AtLicenceExpiry_ReturnsForbidden()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedTimeProvider(
                new DateTimeOffset(2026, 12, 30, 12, 30, 0, TimeSpan.Zero))))));
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = ConstructionApiFactory.AdminEmail,
            Password = ConstructionApiFactory.TestPassword
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.NotNull(body);
        Assert.Equal("Licence expired.", body["message"]);
    }

    [Fact]
    public async Task ExistingSession_CannotAccessApiAtLicenceExpiry()
    {
        var expiry = new DateTimeOffset(2026, 12, 30, 12, 30, 0, TimeSpan.Zero);
        var clock = new AdjustableTimeProvider(expiry.AddSeconds(-1));
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock))));
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = ConstructionApiFactory.AdminEmail,
            Password = ConstructionApiFactory.TestPassword
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/projects")).StatusCode);
        clock.Now = expiry;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/money-transfers", new { })).StatusCode);
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Viewer_CanReadButCannotWriteProjects()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.Viewer);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync("/api/projects", await NewProject())).StatusCode);
    }

    [Fact]
    public async Task StoreKeeper_CanCreateMaterialButNotProject()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);

        var material = new MaterialRequest
        {
            Code = $"MAT-AUTH-{Interlocked.Increment(ref _counter)}",
            Name = "OPC Cement 53 Grade",
            Category = "Cement",
            Unit = "Bag",
            StandardRate = 420,
            ReorderLevel = 30
        };

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/materials", material)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync("/api/projects", await NewProject())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task OnlyAdmin_CanCreateStaff()
    {
        var request = new CreateUserRequest
        {
            FullName = "Construction Accountant",
            Email = $"accountant{Interlocked.Increment(ref _counter)}@srconstruction.test",
            Password = ConstructionApiFactory.TestPassword,
            Role = UserRoles.Accountant
        };

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        var denied = await viewer.PostAsJsonAsync("/api/users", request);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var admin = _factory.CreateAuthenticatedClient();
        var created = await admin.PostAsJsonAsync("/api/users", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var user = await created.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(user);
        Assert.True(user.Id > 0);
        Assert.Equal(UserRoles.Accountant, user.Role);
    }

    [Fact]
    public async Task Logout_InvalidatesAccessToken()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.Viewer);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task AdminCannotDeactivateOwnAccount()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var me = await admin.GetFromJsonAsync<UserResponse>("/api/auth/me");
        Assert.NotNull(me);

        var response = await admin.PatchAsJsonAsync(
            $"/api/users/{me.Id}/status", new StatusRequest { IsActive = false });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task StaffStatusChange_RevokesExistingToken()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        using var staff = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        var target = await staff.GetFromJsonAsync<UserResponse>("/api/auth/me");
        Assert.NotNull(target);

        var response = await admin.PatchAsJsonAsync(
            $"/api/users/{target.Id}/status", new StatusRequest { IsActive = false });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await staff.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task StaffRoleChange_RevokesExistingToken()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        using var staff = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        var target = (await staff.GetFromJsonAsync<UserResponse>("/api/auth/me"))!;
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PatchAsJsonAsync(
            $"/api/users/{target.Id}/role", new UserRoleRequest { Role = UserRoles.Accountant })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/auth/me")).StatusCode);
    }

    private static int _counter;

    private async Task<ProjectRequest> NewProject()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await ProjectClientTestData.CreateAsync(admin, "SR Client");
        return new ProjectRequest
        {
            Code = $"PRJ-AUTH-{Interlocked.Increment(ref _counter)}",
            Name = "Tower A",
            CustomerId = customerId,
            Location = "Kanpur",
            ManagerName = "Site Manager",
            ContractValue = 9000000,
            ProgressPercentage = 0
        };
    }
}
