using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Helpers.ResourcePool;

/// <summary>Finds a tracked member by the raw ID from a request, as a <see cref="Result{T}"/>.</summary>
internal static class TeamMemberLookup
{
    public static async Task<Result<TeamMember>> FindAsync(
        this ITeamMemberRepository repository, Guid memberId, CancellationToken cancellationToken)
    {
        // An empty GUID cannot be a MemberId, and no member can have it.
        if (memberId == Guid.Empty)
        {
            return Result.Failure<TeamMember>(ResourcePoolErrors.TeamMemberNotFound(memberId));
        }

        var id = new MemberId(memberId);
        TeamMember? member = await repository.FindAsync(id, cancellationToken);

        return member is null
            ? Result.Failure<TeamMember>(ResourcePoolErrors.TeamMemberNotFound(id))
            : Result.Success(member);
    }
}
