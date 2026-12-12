using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Contracts.Repositories.ResourcePool;

/// <summary>
/// Port: where team members are stored. Only the current owner's members are visible, so a
/// member of another owner is simply not found.
/// </summary>
public interface ITeamMemberRepository
{
    /// <summary>All members of the current owner, in no particular order. Not tracked.</summary>
    Task<IReadOnlyList<TeamMember>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The tracked member, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<TeamMember?> FindAsync(MemberId id, CancellationToken cancellationToken);

    /// <summary>The tracked members of this team, in no particular order.</summary>
    Task<IReadOnlyList<TeamMember>> ListByTeamAsync(TeamId teamId, CancellationToken cancellationToken);

    /// <summary>How many members this team has.</summary>
    Task<int> CountByTeamAsync(TeamId teamId, CancellationToken cancellationToken);

    /// <summary>The tracked members with these IDs. An ID with no member (or another owner's) is simply missing from the list.</summary>
    Task<IReadOnlyList<TeamMember>> ListByIdsAsync(IReadOnlyList<MemberId> ids, CancellationToken cancellationToken);

    void Add(TeamMember member);

    void Remove(TeamMember member);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
