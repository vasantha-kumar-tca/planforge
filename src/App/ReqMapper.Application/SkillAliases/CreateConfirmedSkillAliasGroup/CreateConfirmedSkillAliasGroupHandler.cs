using ReqMapper.Application.Ownership;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.SkillAliases.CreateConfirmedSkillAliasGroup;

/// <summary>Creates a confirmed group by hand. Fails when a name is already in another confirmed group.</summary>
public sealed class CreateConfirmedSkillAliasGroupHandler(
    ISkillAliasGroupRepository repository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<SkillAliasGroupResponse>> HandleAsync(
        SkillAliasGroupRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<AliasGroupDefinition> definition =
            AliasGroupDefinition.Create(request.CanonicalName, request.Aliases.OrEmpty());
        if (definition.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(definition.Errors);
        }

        var group = SkillAliasGroup.CreateConfirmed(currentUser.Id, definition.Value, timeProvider.GetUtcNow());

        await using IConfirmedGroupsChange change = await repository.BeginConfirmedGroupsChangeAsync(cancellationToken);

        var confirmed = new ConfirmedAliasGroups(await repository.ListAsync(cancellationToken));
        Result noOverlap = confirmed.EnsureNoOverlap(group);
        if (noOverlap.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(noOverlap.Errors);
        }

        repository.Add(group);
        await change.CommitAsync(cancellationToken);

        return Result.Success(group.ToResponse());
    }
}
