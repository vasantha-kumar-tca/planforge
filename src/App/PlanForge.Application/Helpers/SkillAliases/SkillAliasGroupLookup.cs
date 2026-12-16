using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Helpers.SkillAliases;

/// <summary>Finds a tracked group by the raw ID from a request, as a <see cref="Result{T}"/>.</summary>
internal static class SkillAliasGroupLookup
{
    public static async Task<Result<SkillAliasGroup>> FindAsync(
        this ISkillAliasGroupRepository repository, Guid groupId, CancellationToken cancellationToken)
    {
        // An empty GUID cannot be a SkillAliasGroupId, and no group can have it.
        if (groupId == Guid.Empty)
        {
            return Result.Failure<SkillAliasGroup>(SkillAliasErrors.GroupNotFound);
        }

        SkillAliasGroup? group = await repository.FindAsync(new SkillAliasGroupId(groupId), cancellationToken);

        return group is null
            ? Result.Failure<SkillAliasGroup>(SkillAliasErrors.GroupNotFound)
            : Result.Success(group);
    }
}
