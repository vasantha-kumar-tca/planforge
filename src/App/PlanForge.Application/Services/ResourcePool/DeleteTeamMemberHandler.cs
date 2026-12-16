using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Helpers.ResourcePool;
using PlanForge.Application.Models.ResourcePool;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.ResourcePool;

/// <summary>Removes a team member, or returns NotFound (also for another owner's member).</summary>
public sealed class DeleteTeamMemberHandler(ITeamMemberRepository repository)
{
    public async Task<Result> HandleAsync(DeleteTeamMemberCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<TeamMember> found = await repository.FindAsync(command.MemberId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure(found.Errors);
        }

        repository.Remove(found.Value);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
