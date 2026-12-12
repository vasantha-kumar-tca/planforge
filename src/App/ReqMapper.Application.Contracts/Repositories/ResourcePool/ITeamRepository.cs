using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Contracts.Repositories.ResourcePool;

/// <summary>
/// Port: where teams are stored. Only the current owner's teams are visible, so a team of another
/// owner is simply not found.
/// </summary>
public interface ITeamRepository
{
    /// <summary>All teams of the current owner with their member counts, in no particular order. Not tracked.</summary>
    Task<IReadOnlyList<TeamWithMemberCount>> ListWithMemberCountsAsync(CancellationToken cancellationToken);

    /// <summary>The tracked team, or <see langword="null"/> when there is none with this ID (or it is another owner's).</summary>
    Task<Team?> FindAsync(TeamId id, CancellationToken cancellationToken);

    /// <summary>The tracked teams with these IDs, in no particular order. An ID with no team (or another owner's) is simply missing from the list.</summary>
    Task<IReadOnlyList<Team>> ListByIdsAsync(IReadOnlyList<TeamId> ids, CancellationToken cancellationToken);

    /// <summary>Whether another team of the current owner has this name, ignoring case. <paramref name="except"/> is left out (a rename to the same name).</summary>
    Task<bool> NameExistsAsync(TeamName name, TeamId? except, CancellationToken cancellationToken);

    void Add(Team team);

    void Remove(Team team);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves a team that was just added or renamed. Returns <see langword="false"/> when another team of the owner took
    /// the name at the same moment (the unique-name rule); nothing is saved then. Other failures propagate.
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}
