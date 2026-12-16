using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Helpers.ResourcePool;

/// <summary>Finds a tracked team by the raw ID from a request, as a <see cref="Result{T}"/>.</summary>
internal static class TeamLookup
{
    public static async Task<Result<Team>> FindAsync(
        this ITeamRepository repository, Guid teamId, CancellationToken cancellationToken)
    {
        // An empty GUID cannot be a TeamId, and no team can have it.
        if (teamId == Guid.Empty)
        {
            return Result.Failure<Team>(ResourcePoolErrors.TeamNotFound(teamId));
        }

        Team? team = await repository.FindAsync(new TeamId(teamId), cancellationToken);

        return team is null
            ? Result.Failure<Team>(ResourcePoolErrors.TeamNotFound(teamId))
            : Result.Success(team);
    }

    /// <summary>
    /// The team a member form names: <see cref="MemberTeam"/> with no team for no ID, a failure targeting <c>TeamId</c> when the team does not exist.
    /// </summary>
    public static async Task<Result<MemberTeam>> FindForMemberAsync(
        this ITeamRepository repository, Guid? teamId, CancellationToken cancellationToken)
    {
        if (teamId is null)
        {
            return Result.Success(new MemberTeam(null));
        }

        Result<Team> found = await repository.FindAsync(teamId.Value, cancellationToken);

        return found.IsSuccess
            ? Result.Success(new MemberTeam(found.Value))
            : Result.Failure<MemberTeam>(ResourcePoolErrors.MemberTeamNotFound(teamId.Value));
    }
}
