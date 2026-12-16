using Microsoft.EntityFrameworkCore;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Domain.SkillAliases;
using PlanForge.Infrastructure.Persistence.Configurations;

namespace PlanForge.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores skill alias groups in PostgreSQL. It never filters by owner: the context's owner filter does,
/// so another owner's groups are simply not there (ADR 0012).
/// </summary>
public sealed class SkillAliasGroupRepository(PlanForgeDbContext context) : ISkillAliasGroupRepository
{
    public async Task<IReadOnlyList<SkillAliasGroup>> ListAsync(CancellationToken cancellationToken) =>
        await WithAliasesInEntryOrder().AsNoTracking().ToListAsync(cancellationToken);

    public Task<SkillAliasGroup?> FindAsync(SkillAliasGroupId id, CancellationToken cancellationToken) =>
        WithAliasesInEntryOrder().FirstOrDefaultAsync(group => group.Id == id, cancellationToken);

    public async Task<IConfirmedGroupsChange> BeginConfirmedGroupsChangeAsync(CancellationToken cancellationToken) =>
        await ConfirmedGroupsChange.BeginAsync(context, cancellationToken);

    public void Add(SkillAliasGroup group) => context.SkillAliasGroups.Add(group);

    public void Remove(SkillAliasGroup group) => context.SkillAliasGroups.Remove(group);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    // PostgreSQL returns rows in no guaranteed order, so the aliases are loaded by their Position.
    private IQueryable<SkillAliasGroup> WithAliasesInEntryOrder() =>
        context.SkillAliasGroups.Include(group => group.Aliases.OrderBy(alias => EF.Property<int>(alias, SkillAliasGroupConfiguration.PositionColumn)));
}
