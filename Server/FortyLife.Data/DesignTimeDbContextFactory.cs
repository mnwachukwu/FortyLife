using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FortyLife.Data;

/// <summary>Builds a context for <c>dotnet ef</c>, so migrations do not need the API project.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<FortyLifeDbContext>
{
    /// <summary>Generating a migration needs the provider, not a reachable server.</summary>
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
