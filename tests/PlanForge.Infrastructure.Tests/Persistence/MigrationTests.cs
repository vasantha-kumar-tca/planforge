using Microsoft.EntityFrameworkCore;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

/// <summary>Reads the model and the migration list only, so no server is needed.</summary>
public sealed class MigrationTests
{
    [Fact]
    public void The_model_snapshot_matches_the_model_so_no_migration_is_missing()
    {
        using PlanForgeDbContext context = PlanForgeContexts.CreateWithoutServer();

        context.Database.HasPendingModelChanges().ShouldBeFalse(
            "The model changed without a migration. Run `dotnet ef migrations add <Name>` (see the add-persistence skill).");
    }

    [Fact]
    public void The_initial_resource_pool_migration_exists()
    {
        using PlanForgeDbContext context = PlanForgeContexts.CreateWithoutServer();

        context.Database.GetMigrations().ShouldContain(migration => migration.EndsWith("_InitialResourcePool", StringComparison.Ordinal));
    }

    [Fact]
    public void The_projects_and_documents_migration_exists()
    {
        using PlanForgeDbContext context = PlanForgeContexts.CreateWithoutServer();

        context.Database.GetMigrations().ShouldContain(migration => migration.EndsWith("_AddProjectsAndDocuments", StringComparison.Ordinal));
    }
}
