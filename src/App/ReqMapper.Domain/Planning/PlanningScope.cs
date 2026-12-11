using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Planning;

/// <summary>
/// The scope a planning run was started with, fixed at creation (ADR 0060). It is a snapshot: the team
/// names and member IDs are kept as they were, so a later rename, delete or move changes nothing here.
/// </summary>
public sealed record PlanningScope
{
    private PlanningScope(
        PlanningScopeMode mode,
        IReadOnlyList<TeamId> teamIds,
        IReadOnlyList<string> teamNames,
        IReadOnlyList<MemberId> memberIds)
    {
        Mode = mode;
        TeamIds = teamIds;
        TeamNames = teamNames;
        MemberIds = memberIds;
    }

    // EF Core fills every property after this constructor.
    private PlanningScope()
    {
        TeamIds = [];
        TeamNames = [];
        MemberIds = [];
    }

    /// <summary>What planning did before scopes existed; also the default of an old run.</summary>
    public static PlanningScope EntirePool { get; } = new(PlanningScopeMode.EntirePool, [], [], []);

    /// <summary>The blueprint ignores the pool's skills; allocation still uses the whole pool.</summary>
    public static PlanningScope BestTechnology { get; } = new(PlanningScopeMode.BestTechnology, [], [], []);

    public PlanningScopeMode Mode { get; private init; }

    /// <summary>The picked teams; empty unless <see cref="PlanningScopeMode.Teams"/>.</summary>
    public IReadOnlyList<TeamId> TeamIds { get; private init; }

    /// <summary>The names of the picked teams as they were at run time, in the order of <see cref="TeamIds"/>.</summary>
    public IReadOnlyList<string> TeamNames { get; private init; }

    /// <summary>The members of the picked teams as they were at run time; empty unless <see cref="PlanningScopeMode.Teams"/>.</summary>
    public IReadOnlyList<MemberId> MemberIds { get; private init; }

    /// <summary>
    /// A scope of the picked teams. Needs at least one team (a programming error otherwise) and fails when
    /// the teams have no member at all, because such a run could assign nothing.
    /// </summary>
    public static Result<PlanningScope> ForTeams(
        IReadOnlyList<TeamId> teamIds, IReadOnlyList<string> teamNames, IReadOnlyList<MemberId> memberIds)
    {
        ArgumentNullException.ThrowIfNull(teamIds);
        ArgumentNullException.ThrowIfNull(teamNames);
        ArgumentNullException.ThrowIfNull(memberIds);
        if (teamIds.Count == 0)
        {
            throw new ArgumentException("A team scope needs at least one team.", nameof(teamIds));
        }

        if (teamNames.Count != teamIds.Count)
        {
            throw new ArgumentException("Every team needs a name.", nameof(teamNames));
        }

        if (memberIds.Count == 0)
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeHasNoMembers(teamNames));
        }

        return Result.Success(new PlanningScope(PlanningScopeMode.Teams, [.. teamIds], [.. teamNames], [.. memberIds]));
    }
}
