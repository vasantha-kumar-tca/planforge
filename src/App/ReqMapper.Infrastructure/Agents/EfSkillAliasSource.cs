using Microsoft.EntityFrameworkCore;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Domain.SkillAliases;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Agents;

/// <summary>
/// Adapter: gives the planning workflow the current owner's confirmed skill alias groups (ADR 0013). Suggested
/// and rejected groups change nothing, so they are not read. It reads through its own short-lived context.
/// </summary>
public sealed class EfSkillAliasSource(IDbContextFactory<ReqMapperDbContext> contextFactory) : ISkillAliasSource
{
    public async ValueTask<IReadOnlyList<ConfirmedAliasGroup>> GetConfirmedGroupsAsync(CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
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
