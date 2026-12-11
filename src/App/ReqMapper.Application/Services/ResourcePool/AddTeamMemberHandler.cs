using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Helpers.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>
/// Adds a team member owned by the current user. All rules run in <see cref="TeamMemberProfile"/>; the optional team must exist.
/// </summary>
public sealed class AddTeamMemberHandler(
    ITeamMemberRepository repository,
    ITeamRepository teams,
    ICurrentUser currentUser,
    WeeklyCapacityPolicy capacityPolicy,
    ExperiencePolicy experiencePolicy)
{
    public async Task<Result<TeamMemberResponse>> HandleAsync(
        AddTeamMemberRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<TeamMemberProfile> profile = TeamMemberProfile.Create(
            request.Name,
            request.WeeklyCapacityHours ?? capacityPolicy.DefaultHours,
            request.YearsOfExperience,
            request.Skills.ToEntries(),
            capacityPolicy,
            experiencePolicy);

        if (profile.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(profile.Errors);
        }

        Result<MemberTeam> team = await teams.FindForMemberAsync(request.TeamId, cancellationToken);
        if (team.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(team.Errors);
        }

        var member = TeamMember.Create(currentUser.Id, profile.Value);
        member.AssignToTeam(team.Value.Team?.Id);
        repository.Add(member);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(member.ToResponse(team.Value.Team?.Name.DisplayName));
    }
}
