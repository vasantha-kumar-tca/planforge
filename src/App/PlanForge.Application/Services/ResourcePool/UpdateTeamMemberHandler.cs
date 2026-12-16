using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Helpers.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.ResourcePool;

/// <summary>Replaces a member's name, capacity, years, skills and team. Nothing is saved unless every rule passes.</summary>
public sealed class UpdateTeamMemberHandler(
    ITeamMemberRepository repository,
    ITeamRepository teams,
    WeeklyCapacityPolicy capacityPolicy,
    ExperiencePolicy experiencePolicy)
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
            request.Name,
            request.WeeklyCapacityHours,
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
        Result room = await repository.CheckRoomAsync(teamId, current: found.Value.TeamId, cancellationToken);
        if (room.IsFailure)
        {
            return Result.Failure<TeamMemberResponse>(room.Errors);
        }

        found.Value.Update(profile.Value);
        found.Value.AssignToTeam(teamId);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(found.Value.ToResponse(team.Value.Team?.Name.DisplayName));
    }
}
