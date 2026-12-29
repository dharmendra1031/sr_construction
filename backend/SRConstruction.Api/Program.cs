using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();


builder.Services.AddDbContext<ConstructionDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentityCore<AppUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 10;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<ConstructionDbContext>()
.AddSignInManager();

// Generate one private signing key for this server process. No manual secret or default password.
var signingKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64));
builder.Services.AddSingleton(signingKey);
builder.Services.AddScoped<AccessTokenService>();
builder.Services.AddScoped<StockPostingService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "SRConstruction.Api",
            ValidateAudience = true,
            ValidAudience = "SRConstruction.Web",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var clock = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>();
                if (LicenceValidity.IsExpired(clock))
                {
                    context.Fail("Licence expired.");
                    return;
                }

                var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var stamp = context.Principal?.FindFirstValue("session_stamp");
                if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(stamp))
                {
                    context.Fail("Invalid session.");
                    return;
                }

                var users = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<AppUser>>();
                var user = await users.FindByIdAsync(userId);
                if (user is null || !user.IsActive ||
                    !string.Equals(user.SecurityStamp, stamp, StringComparison.Ordinal) ||
                    !string.Equals(user.Role, context.Principal?.FindFirstValue(ClaimTypes.Role),
                        StringComparison.Ordinal))
                    context.Fail("Session expired or account disabled.");
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsEnvironment("Testing") ? 1000 : 8,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var localFrontendOrigins = new[] { "http://localhost:5500", "http://127.0.0.1:5500", builder.Configuration["LocalFrontendOrigin"] }
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .ToArray();
builder.Services.AddCors(options =>
    options.AddPolicy("LocalFrontend", policy => policy
        .WithOrigins(localFrontendOrigins!)
        .AllowAnyHeader()
        .AllowAnyMethod()));

var app = builder.Build();

if (args.Contains("--migrate-database", StringComparer.Ordinal))
{
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")))
        throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection before --migrate-database.");

    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
    await db.Database.MigrateAsync();
    Console.WriteLine("Database migrations applied successfully.");
    return;
}

if (args.Contains("--init-admin", StringComparer.Ordinal))
{
    await InitialAdminSetup.RunAsync(app.Services);
    return;
}

if (app.Environment.IsDevelopment())
{
    app.UseCors("LocalFrontend");
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// In a source checkout, serve only the existing frontend files in Development.
// Published builds already contain these files in wwwroot. Never expose the repo root.
var sourceRoot = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", ".."));
var sourceIndex = Path.Combine(sourceRoot, "index.html");
var sourceAssets = Path.Combine(sourceRoot, "assets");
if (app.Environment.IsDevelopment() &&
    File.Exists(Path.Combine(sourceRoot, "SRConstruction.slnx")) &&
    File.Exists(sourceIndex) && Directory.Exists(sourceAssets))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(sourceAssets),
        RequestPath = "/assets"
    });
    app.MapGet("/", () => Results.File(sourceIndex, "text/html; charset=utf-8"));
    app.MapGet("/index.html", () => Results.File(sourceIndex, "text/html; charset=utf-8"));
    var manual = Path.Combine(sourceRoot, "user-manual", "README.md");
    if (File.Exists(manual))
        app.MapGet("/user-manual.txt", () => Results.File(manual, "text/plain; charset=utf-8"));
}
else
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { Status = "Running" }));

app.Run();

public partial class Program { }
