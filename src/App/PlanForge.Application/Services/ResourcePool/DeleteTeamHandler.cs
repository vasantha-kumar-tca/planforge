using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Helpers.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.ResourcePool;

/// <summary>
/// Deletes a team. Its members stay in the pool with no team. Plans already made keep the team name
/// they were made with (ADR 0060).
/// </summary>
public sealed class DeleteTeamHandler(ITeamRepository teams, ITeamMemberRepository members)
{
    public async Task<Result> HandleAsync(DeleteTeamCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<Team> found = await teams.FindAsync(command.TeamId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure(found.Errors);
        }

        // Both repositories share one unit of work, so members and team change in one save.
        IReadOnlyList<TeamMember> teamMembers = await members.ListByTeamAsync(found.Value.Id, cancellationToken);
        foreach (TeamMember member in teamMembers)
        {
            member.AssignToTeam(null);
        }

        teams.Remove(found.Value);
        await teams.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
