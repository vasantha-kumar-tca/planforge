using Microsoft.EntityFrameworkCore;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Persistence;

namespace ReqMapper.Infrastructure.Agents;

/// <summary>
/// Adapter: gives the planning workflow the skills of the current owner's resource pool. It carries no names
/// of members. It reads through its own short-lived context so it never shares one with the run's consumer
/// (ADR 0012 filters the data to the current owner).
/// </summary>
public sealed class EfResourcePoolSource(IDbContextFactory<ReqMapperDbContext> contextFactory) : IResourcePoolSource
{
    public async ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        List<TeamMember> members = await context.TeamMembers.AsNoTracking().ToListAsync(cancellationToken);

        PoolMemberSkills[] memberSkills =
        [
            .. members.Select(member => new PoolMemberSkills(
                [.. member.Skills.Select(skill => new SkillLevel(skill.Name.Key, skill.Proficiency.Value))])),
        ];

        // One entry per key; the display name is the first in name order, so the result never depends on the database.
        PoolSkillName[] skillNames =
        [
            .. members
                .SelectMany(member => member.Skills)
                .GroupBy(skill => skill.Name.Key, StringComparer.Ordinal)
                .Select(group => new PoolSkillName(
                    group.Key,
                    group.Select(skill => skill.Name.DisplayName).Order(StringComparer.Ordinal).First()))
                .OrderBy(name => name.SkillKey, StringComparer.Ordinal),
        ];

        return new PoolSkillSnapshot(memberSkills, skillNames);
    }
}
