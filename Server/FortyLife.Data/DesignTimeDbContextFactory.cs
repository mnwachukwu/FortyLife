using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FortyLife.Data;

/// <summary>Builds a context for <c>dotnet ef</c>, so migrations do not need the API project.</summary>
/// <remarks>
/// Generating a migration needs the provider, not a reachable server, so the fallback below is a
/// placeholder and never connects to anything. Set <c>FORTYLIFE_DESIGN_CONNECTION</c> to point
/// <c>dotnet ef database update</c> at a real database.
/// </remarks>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<FortyLifeDbContext>
{
    private const string Placeholder = "server=localhost;database=fortylife;user=fortylife;password=";

    public FortyLifeDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("FORTYLIFE_DESIGN_CONNECTION") ?? Placeholder;

        var options = new DbContextOptionsBuilder<FortyLifeDbContext>()
            .UseMySql(connectionString, FortyLifeDbContext.ServerVersion)
            .Options;

        return new FortyLifeDbContext(options);
    }
}
