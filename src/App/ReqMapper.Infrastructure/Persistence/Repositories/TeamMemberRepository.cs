using Microsoft.EntityFrameworkCore;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Infrastructure.Persistence.Configurations;

namespace ReqMapper.Infrastructure.Persistence.Repositories;

/// <summary>
/// Stores team members in PostgreSQL. It never filters by owner: the context's owner filter does,
/// so another owner's members are simply not there (ADR 0012).
/// </summary>
public sealed class TeamMemberRepository(ReqMapperDbContext context) : ITeamMemberRepository
{
    public async Task<IReadOnlyList<TeamMember>> ListAsync(CancellationToken cancellationToken) =>
        await WithSkillsInEntryOrder().AsNoTracking().ToListAsync(cancellationToken);

    public Task<TeamMember?> FindAsync(MemberId id, CancellationToken cancellationToken) =>
        WithSkillsInEntryOrder().FirstOrDefaultAsync(member => member.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TeamMember>> ListByTeamAsync(TeamId teamId, CancellationToken cancellationToken) =>
        await WithSkillsInEntryOrder().Where(member => member.TeamId == teamId).ToListAsync(cancellationToken);

    public Task<int> CountByTeamAsync(TeamId teamId, CancellationToken cancellationToken) =>
        context.TeamMembers.CountAsync(member => member.TeamId == teamId, cancellationToken);

    public async Task<IReadOnlyList<TeamMember>> ListByIdsAsync(IReadOnlyList<MemberId> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);

        return await WithSkillsInEntryOrder().Where(member => ids.Contains(member.Id)).ToListAsync(cancellationToken);
    }

    public void Add(TeamMember member) => context.TeamMembers.Add(member);

    public void Remove(TeamMember member) => context.TeamMembers.Remove(member);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    // PostgreSQL returns rows in no guaranteed order, so the skills are loaded by their Position.
    private IQueryable<TeamMember> WithSkillsInEntryOrder() =>
        context.TeamMembers.Include(member => member.Skills.OrderBy(skill => EF.Property<int>(skill, TeamMemberConfiguration.PositionColumn)));
}
