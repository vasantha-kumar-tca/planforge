using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Services.SkillAliases;

/// <summary>Lists the owner's alias groups of every status, ordered by name so the order never depends on the database.</summary>
public sealed class ListSkillAliasGroupsHandler(ISkillAliasGroupRepository repository)
{
    public async Task<IReadOnlyList<SkillAliasGroupResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<SkillAliasGroup> groups = await repository.ListAsync(cancellationToken);

        return
        [
            .. groups
                .OrderBy(group => group.CanonicalName.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.CanonicalName.Key, StringComparer.Ordinal)
                .ThenBy(group => group.CreatedAt)
                .ThenBy(group => group.Id.Value)
                .Select(group => group.ToResponse()),
        ];
    }
}
