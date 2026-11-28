using ReqMapper.Application.Ownership;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.ResourcePool.AddTeamMember;

/// <summary>Adds a team member owned by the current user. All rules run in <see cref="TeamMemberProfile"/>.</summary>
public sealed class AddTeamMemberHandler(
    ITeamMemberRepository repository,
    ICurrentUser currentUser,
    WeeklyCapacityPolicy policy)
{
    public async Task<Result<TeamMemberResponse>> HandleAsync(
        AddTeamMemberRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<TeamMemberProfile> profile = TeamMemberProfile.Create(
            request.Name,
            request.WeeklyCapacityHours ?? policy.DefaultHours,
            request.Skills.ToEntries(),
            policy);

        if (profile.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(profile.Errors);
        }

        var member = TeamMember.Create(currentUser.Id, profile.Value);
        repository.Add(member);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(member.ToResponse());
    }
}
