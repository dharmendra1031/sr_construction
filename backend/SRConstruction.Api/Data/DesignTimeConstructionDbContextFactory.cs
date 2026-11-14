using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SRConstruction.Api.Data;

public sealed class DesignTimeConstructionDbContextFactory
    : IDesignTimeDbContextFactory<ConstructionDbContext>
{
    public ConstructionDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=SRConstructionDb;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<ConstructionDbContext>()
            .UseSqlServer(connection)
            .Options;

        return new ConstructionDbContext(options);
    }
}
