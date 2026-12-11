using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Returns one team member, or NotFound (also for another owner's member).</summary>
public sealed class GetTeamMemberHandler(ITeamMemberRepository repository, ITeamRepository teams)
{
    public async Task<Result<TeamMemberResponse>> HandleAsync(
        GetTeamMemberQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<TeamMember> found = await repository.FindAsync(query.MemberId, cancellationToken);

        if (found.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(found.Errors);
        }

        TeamMember member = found.Value;
        Team? team = member.TeamId is null ? null : await teams.FindAsync(member.TeamId.Value, cancellationToken);

        return Result.Success(member.ToResponse(team?.Name.DisplayName));
    }
}
