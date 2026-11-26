using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;
#if SR_LICENSED_BUILD
using Dharmu.Security.AspNetCore;
using System.Security.Cryptography;
#endif

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();

#if SR_LICENSED_BUILD
// The issuer's public key is embedded at build time, never loaded from deployment configuration.
using var issuerStream = typeof(Program).Assembly.GetManifestResourceStream("SRConstruction.IssuerPublicKey")
    ?? throw new InvalidOperationException("The licensed build has no embedded issuer public key.");
using var issuerReader = new StreamReader(issuerStream);
var issuerPublicKey = issuerReader.ReadToEnd();
using (var verificationKey = ECDsa.Create())
{
    if (!issuerPublicKey.Trim().StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal) ||
        !issuerPublicKey.Trim().EndsWith("-----END PUBLIC KEY-----", StringComparison.Ordinal))
        throw new InvalidOperationException("Expected an issuer public PEM, not a private key.");
    verificationKey.ImportFromPem(issuerPublicKey);
    if (verificationKey.ExportParameters(false).Curve.Oid.Value != "1.2.840.10045.3.1.7")
        throw new InvalidOperationException("The issuer key must use ECDSA P-256.");
}
var licenseDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    "SRConstruction", "License");
builder.Services.AddDharmuSecurity(options =>
{
    options.ProductCode = "SR_CONSTRUCTION";
    options.TrustedPublicKeys["issuer-v1"] = issuerPublicKey;
    options.RequireTpmDeviceIdentity = builder.Configuration.GetValue<bool>("Licensing:RequireTpmDeviceIdentity");
    options.LicenseFilePath = Path.Combine(licenseDirectory, "license.lic");
    options.RuntimeStateFilePath = Path.Combine(licenseDirectory, "runtime.state");
    options.ExcludedPaths.Clear();
    options.ExcludedPaths.Add("/api/health");
    options.ExcludedPaths.Add("/license/activation-request");
    options.ExcludedPaths.Add("/license/activate");
});
#endif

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
            IssuerSigningKey = AccessTokenService.GetSigningKey(builder.Configuration),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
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

if (args.Contains("--init-admin", StringComparer.Ordinal))
{
    await InitialAdminSetup.RunAsync(app.Services);
    return;
}

// Fail closed if the signing secret is not configured.
AccessTokenService.GetSigningKey(app.Configuration);

if (app.Environment.IsDevelopment())
{
    app.UseCors("LocalFrontend");
}

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.UseHttpsRedirection();
#if SR_LICENSED_BUILD
app.UseDharmuLicenseProtection();
app.MapDharmuSecurityEndpoints();
app.MapGet("/license/activate", (HttpContext context) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
    return Results.Content("""
        <!doctype html>
        <html lang="en">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>SR Construction | Licence activation</title>
            <style>
                * { box-sizing: border-box; }
                body { margin: 0; padding: 24px; background: #f5f6f8; color: #000; font: 15px/1.6 system-ui, sans-serif; }
                main { max-width: 520px; margin: 8vh auto; padding: 24px; background: #fff; border: 1px solid #d9dee5; border-radius: 6px; }
                h1 { font-size: 22px; margin: 0; }
                h2 { font-size: 17px; margin: 4px 0 16px; }
                ol { padding-left: 22px; }
                li { margin: 8px 0; }
                a { color: #12345c; }
                .primary { display: block; padding: 10px 14px; background: #17375c; color: #fff; border-radius: 4px; text-align: center; text-decoration: none; font-weight: 600; }
                code { overflow-wrap: anywhere; }
                a:focus-visible { outline: 3px solid #4478ae; outline-offset: 3px; }
            </style>
        </head>
        <body>
            <main>
                <h1>SR Construction</h1>
                <h2>Licence activation and renewal</h2>
                <p>Use this page to activate a new installation or renew an existing licence.</p>
                <a class="primary" href="activation-request">Download activation request</a>
                <ol>
                    <li>For first activation, send the downloaded signed request to your software provider. For renewal, contact the provider with your existing licence reference.</li>
                    <li>Receive the new signed licence file from your provider.</li>
                    <li>Ask your Windows administrator to install it as <code>%ProgramData%\SRConstruction\License\license.lic</code> and restart the application. Preserve all existing runtime state.</li>
                </ol>
                <p><a href="../">Open SR Construction</a></p>
                <p>Activation is complete only when the application accepts the signed licence. Your existing business data is not changed by renewal.</p>
            </main>
        </body>
        </html>
        """, "text/html; charset=utf-8");
});
#endif
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { Status = "Running" }));

app.Run();

public partial class Program { }
