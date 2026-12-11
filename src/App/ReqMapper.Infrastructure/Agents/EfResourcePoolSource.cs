using Microsoft.EntityFrameworkCore;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Persistence;
using LibraryMemberId = ReqMapper.Agents.Abstractions.Matching.MemberId;

namespace ReqMapper.Infrastructure.Agents;

/// <summary>
/// Adapter: gives the planning workflow the skills and the capacity of the current owner's resource pool. It
/// carries no names of members. It reads through its own short-lived context so it never shares one with the run's
/// consumer (ADR 0012 filters the data to the current owner).
/// </summary>
public sealed class EfResourcePoolSource(
    IDbContextFactory<ReqMapperDbContext> contextFactory, ISkillAliasSource aliasSource) : IResourcePoolSource
{
    /// <summary>
    /// The pool has no leave data yet, so nobody has leave. Entering leave comes with What-If (Day 7); until then
    /// every member is available for the whole project.
    /// </summary>
    private const decimal NoLeaveHours = 0m;

    public async ValueTask<PoolSkillSnapshot> GetSkillSnapshotAsync(IReadOnlyList<LibraryMemberId>? memberIds, CancellationToken cancellationToken)
    {
        List<TeamMember> members = await ReadMembersAsync(memberIds, cancellationToken);

        PoolMemberSkills[] memberSkills =
        [
            .. members.Select(member => new PoolMemberSkills(
                [.. member.Skills.Select(ToSkillLevel)])),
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

    /// <summary>The whole pool when <paramref name="memberIds"/> is <see langword="null"/>, else only those members.</summary>
    private async Task<List<TeamMember>> ReadMembersAsync(IReadOnlyList<LibraryMemberId>? memberIds, CancellationToken cancellationToken)
    {
        await using ReqMapperDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<TeamMember> members = context.TeamMembers.AsNoTracking();

        if (memberIds is not null)
        {
            List<Domain.ResourcePool.MemberId> ids = [.. memberIds.Select(id => new Domain.ResourcePool.MemberId(id.Value))];
            members = members.Where(member => ids.Contains(member.Id));
        }

        return await members.ToListAsync(cancellationToken);
    }

    private static SkillLevel ToSkillLevel(MemberSkill skill) =>
        new(skill.Name.Key, skill.Proficiency.Value, skill.YearsOfExperience?.Value);

    public async ValueTask<PoolAvailability> GetAvailabilityAsync(IReadOnlyList<LibraryMemberId>? memberIds, CancellationToken cancellationToken)
    {
        List<TeamMember> members = await ReadMembersAsync(memberIds, cancellationToken);

        // Ordered by ID so the same pool always gives the same answer, whatever order the database returns.
        MemberAvailability[] availability =
        [
            .. members
                .OrderBy(member => member.Id.Value)
                .Select(member => new MemberAvailability(
                    new LibraryMemberId(member.Id.Value),
                    [.. member.Skills.Select(ToSkillLevel)],
                    member.WeeklyCapacity.Hours,
                    NoLeaveHours,
                    member.YearsOfExperience?.Value)),
        ];

        return new PoolAvailability(availability, await aliasSource.GetConfirmedGroupsAsync(cancellationToken));
    }
}
