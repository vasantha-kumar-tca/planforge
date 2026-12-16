using Microsoft.EntityFrameworkCore;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Domain.SkillAliases;
using PlanForge.Infrastructure.Persistence;

namespace PlanForge.Infrastructure.Agents;

/// <summary>
/// Adapter: gives the planning workflow the current owner's confirmed skill alias groups (ADR 0013). Suggested
/// and rejected groups change nothing, so they are not read. It reads through its own short-lived context.
/// </summary>
public sealed class EfSkillAliasSource(IDbContextFactory<PlanForgeDbContext> contextFactory) : ISkillAliasSource
{
    public async ValueTask<IReadOnlyList<ConfirmedAliasGroup>> GetConfirmedGroupsAsync(CancellationToken cancellationToken)
    {
        await using PlanForgeDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        List<SkillAliasGroup> groups = await context.SkillAliasGroups
            .AsNoTracking()
            .Where(group => group.Status == SkillAliasGroupStatus.Confirmed)
            .ToListAsync(cancellationToken);

        return
        [
            .. groups
                .Select(group => new ConfirmedAliasGroup(group.CanonicalName.Key, [.. group.AllNames.Select(name => name.Key)]))
                .OrderBy(group => group.CanonicalKey, StringComparer.Ordinal),
        ];
    }
}
