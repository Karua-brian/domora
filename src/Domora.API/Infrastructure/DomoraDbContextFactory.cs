using Domora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Domora.API.Infrastructure;

/// <summary>Allows EF tooling to build the model without starting the API host.</summary>
public sealed class DomoraDbContextFactory : IDesignTimeDbContextFactory<DomoraDbContext>
{
    public DomoraDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DomoraTest");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("DomoraTest is required for EF model tooling.");

        var options = new DbContextOptionsBuilder<DomoraDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new DomoraDbContext(options);
    }
}
