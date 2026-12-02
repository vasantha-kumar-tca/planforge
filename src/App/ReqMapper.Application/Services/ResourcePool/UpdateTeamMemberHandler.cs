using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Helpers.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Replaces a member's name, capacity and skills. Nothing is saved unless every rule passes.</summary>
public sealed class UpdateTeamMemberHandler(ITeamMemberRepository repository, WeeklyCapacityPolicy policy)
{
    public async Task<Result<TeamMemberResponse>> HandleAsync(
        UpdateTeamMemberCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Request);

        Result<TeamMember> found = await repository.FindAsync(command.MemberId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(found.Errors);
        }

        UpdateTeamMemberRequest request = command.Request;
        Result<TeamMemberProfile> profile = TeamMemberProfile.Create(
            request.Name, request.WeeklyCapacityHours, request.Skills.ToEntries(), policy);
        if (profile.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(profile.Errors);
        }

        found.Value.Update(profile.Value);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(found.Value.ToResponse());
    }
}
