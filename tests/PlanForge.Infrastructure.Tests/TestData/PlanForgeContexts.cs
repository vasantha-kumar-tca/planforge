using Microsoft.EntityFrameworkCore;
using PlanForge.Domain.Ownership;
using PlanForge.Infrastructure.Persistence;

namespace PlanForge.Infrastructure.Tests.TestData;

internal static class PlanForgeContexts
{
    private const string ModelOnlyConnectionString = "Host=localhost;Database=model_only";

    /// <summary>A context on a real database. Every context is its own unit of work.</summary>
    public static PlanForgeDbContext Create(string connectionString, UserId owner)
    {
        DbContextOptions<PlanForgeDbContext> options = new DbContextOptionsBuilder<PlanForgeDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new PlanForgeDbContext(options, TestOwners.CurrentUser(owner));
    }

    /// <summary>
    /// A context for tests that only read the model. The connection string is never used: nothing
    /// here opens a connection, so no server is needed.
    /// </summary>
    public static PlanForgeDbContext CreateWithoutServer() => Create(ModelOnlyConnectionString, TestOwners.Alice);
}
