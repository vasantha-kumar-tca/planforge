using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Services.Ownership;
using PlanForge.Application.Helpers.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.ResourcePool;

/// <summary>
/// Adds a team member owned by the current user. All rules run in <see cref="TeamMemberProfile"/>; the optional team must exist and have room.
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

        TeamId? teamId = team.Value.Team?.Id;
        Result room = await repository.CheckRoomAsync(teamId, current: null, cancellationToken);
        if (room.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(room.Errors);
        }

        var member = TeamMember.Create(currentUser.Id, profile.Value);
        member.AssignToTeam(teamId);
        repository.Add(member);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(member.ToResponse(team.Value.Team?.Name.DisplayName));
    }
}
