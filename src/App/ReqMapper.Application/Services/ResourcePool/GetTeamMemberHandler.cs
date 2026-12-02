using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Returns one team member, or NotFound (also for another owner's member).</summary>
public sealed class GetTeamMemberHandler(ITeamMemberRepository repository)
{
    public async Task<Result<TeamMemberResponse>> HandleAsync(
        GetTeamMemberQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<TeamMember> found = await repository.FindAsync(query.MemberId, cancellationToken);

        return found.IsFailure
            ? Result.Failure<TeamMemberResponse>(found.Errors)
            : Result.Success(found.Value.ToResponse());
    }
}
