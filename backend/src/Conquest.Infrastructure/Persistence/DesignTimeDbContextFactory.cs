using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Conquest.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef</c>. Creating a migration never connects to the database.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ConquestDbContext>
{
    public ConquestDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ConquestDbContext>().UseNpgsql("Host=design-time").Options);
}
