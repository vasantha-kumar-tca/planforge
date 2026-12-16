using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Helpers.ResourcePool;

/// <summary>Checks that a team has room for one more member, for the member form. A team's member list is checked as a whole.</summary>
internal static class TeamRoomCheck
{
    /// <summary>Succeeds when the member joins no team, stays in <paramref name="current"/>, or joins a team below the limit.</summary>
    public static async Task<Result> CheckRoomAsync(
        this ITeamMemberRepository members, TeamId? target, TeamId? current, CancellationToken cancellationToken)
    {
        if (target is not { } teamId || teamId == current)
        {
            return Result.Success();
        }

        return await members.CountByTeamAsync(teamId, cancellationToken) < ResourcePoolLimits.MaxMembersPerTeam
            ? Result.Success()
            : Result.Failure(ResourcePoolErrors.MemberTeamFull);
    }
}
