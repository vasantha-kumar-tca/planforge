using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Helpers.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Services.SkillAliases;

/// <summary>Removes a group of any status, or returns NotFound (also for another owner's group).</summary>
public sealed class DeleteSkillAliasGroupHandler(ISkillAliasGroupRepository repository)
{
    public async Task<Result> HandleAsync(DeleteSkillAliasGroupCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<SkillAliasGroup> found = await repository.FindAsync(command.GroupId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure(found.Errors);
        }

        repository.Remove(found.Value);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
