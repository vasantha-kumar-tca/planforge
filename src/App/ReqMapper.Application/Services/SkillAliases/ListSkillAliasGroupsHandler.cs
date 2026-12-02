using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Services.SkillAliases;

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
