using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Helpers.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.ResourcePool;

/// <summary>Renames a team. The new name must be valid and not used by another team; keeping the same name (even with other casing) is allowed.</summary>
public sealed class RenameTeamHandler(ITeamRepository teams, ITeamMemberRepository members)
{
    public async Task<Result<TeamResponse>> HandleAsync(RenameTeamCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Request);

        Result<Team> found = await teams.FindAsync(command.TeamId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<TeamResponse>(found.Errors);
        }

        Result<TeamName> name = TeamName.Create(command.Request.Name);
        if (name.IsFailure)
        {
            return Result.Failure<TeamResponse>(name.Errors);
        }

        Team team = found.Value;
        if (await teams.NameExistsAsync(name.Value, team.Id, cancellationToken))
        {
            return Result.Failure<TeamResponse>(ResourcePoolErrors.DuplicateTeamName(name.Value));
        }

        team.Rename(name.Value);
        if (!await teams.TrySaveChangesAsync(cancellationToken))
        {
            return Result.Failure<TeamResponse>(ResourcePoolErrors.DuplicateTeamName(name.Value));
        }

        IReadOnlyList<TeamMember> teamMembers = await members.ListByTeamAsync(team.Id, cancellationToken);
        return Result.Success(team.ToResponse(teamMembers.Count));
    }
}
