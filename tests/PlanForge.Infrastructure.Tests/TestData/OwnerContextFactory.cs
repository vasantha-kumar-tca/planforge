using Microsoft.EntityFrameworkCore;
using PlanForge.Domain.Ownership;
using PlanForge.Infrastructure.Persistence;

namespace PlanForge.Infrastructure.Tests.TestData;

/// <summary>A context factory for one owner on a test database, like the scoped factory the app registers.</summary>
internal sealed class OwnerContextFactory(string connectionString, UserId owner) : IDbContextFactory<PlanForgeDbContext>
{
    public PlanForgeDbContext CreateDbContext() => PlanForgeContexts.Create(connectionString, owner);
}
