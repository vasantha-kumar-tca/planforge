using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PlanForge.Infrastructure.Persistence;
using PlanForge.Infrastructure.Tests.TestData;

namespace PlanForge.Infrastructure.Tests.Persistence;

/// <summary>
/// The enforcement of ADR 0012 on the real EF Core (Npgsql) model, without a server: a new user-owned entity that forgets its
/// <c>OwnerId</c>, its index or the owner filter fails here, not in production.
/// </summary>
public sealed class OwnershipModelTests
{
    private const string OwnerIdProperty = "OwnerId";

    [Fact]
    public void Every_entity_that_is_not_owned_by_another_entity_has_an_OwnerId()
    {
        foreach (IEntityType entityType in UserOwnedEntityTypes())
        {
            entityType.FindProperty(OwnerIdProperty).ShouldNotBeNull($"{entityType.DisplayName()} has no {OwnerIdProperty}.");
        }
    }

    [Fact]
    public void Every_such_entity_has_an_index_on_OwnerId()
    {
        foreach (IEntityType entityType in UserOwnedEntityTypes())
        {
            bool indexed = entityType.GetIndexes().Any(index => index.Properties.Select(p => p.Name).SequenceEqual([OwnerIdProperty]));

            indexed.ShouldBeTrue($"{entityType.DisplayName()} has no index on {OwnerIdProperty}.");
        }
    }

    [Fact]
    public void Every_such_entity_has_the_Owner_query_filter()
    {
        foreach (IEntityType entityType in UserOwnedEntityTypes())
        {
            entityType.GetDeclaredQueryFilters().Select(filter => filter.Key)
                .ShouldContain(PlanForgeDbContext.OwnerFilterName, $"{entityType.DisplayName()} has no owner filter.");
        }
    }

    [Fact]
    public void The_model_has_at_least_one_user_owned_entity_so_these_rules_check_something()
    {
        UserOwnedEntityTypes().ShouldNotBeEmpty();
    }

    // Skills (and their parts) are owned by a team member in the EF Core sense: they are reached
    // only through the aggregate, so they need no owner of their own.
    private static List<IEntityType> UserOwnedEntityTypes()
    {
        using PlanForgeDbContext context = PlanForgeContexts.CreateWithoutServer();
        return [.. context.GetService<IDesignTimeModel>().Model.GetEntityTypes().Where(entityType => !entityType.IsOwned())];
    }
}
