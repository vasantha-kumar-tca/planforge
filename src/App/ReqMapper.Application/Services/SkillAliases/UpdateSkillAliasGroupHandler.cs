using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Application.Helpers.SkillAliases;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Services.SkillAliases;

/// <summary>
/// Replaces the names of a Suggested or Confirmed group; its status stays. An edited Confirmed group
/// must not take a name from another confirmed group. A Suggested group is checked when it is confirmed.
/// </summary>
public sealed class UpdateSkillAliasGroupHandler(ISkillAliasGroupRepository repository, TimeProvider timeProvider)
{
    public async Task<Result<SkillAliasGroupResponse>> HandleAsync(
        UpdateSkillAliasGroupCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Request);

        // Taken for every update, because whether the group is confirmed is only known after loading
        // it, and the load must already happen under the right to change.
        await using IConfirmedGroupsChange change = await repository.BeginConfirmedGroupsChangeAsync(cancellationToken);

        Result<SkillAliasGroup> found = await repository.FindAsync(command.GroupId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(found.Errors);
        }

        SkillAliasGroup group = found.Value;
        Result<AliasGroupDefinition> definition = AliasGroupDefinition.Create(
            command.Request.CanonicalName, command.Request.Aliases.OrEmpty());
        if (definition.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(definition.Errors);
        }

        if (group.Status == SkillAliasGroupStatus.Confirmed)
        {
            var confirmed = new ConfirmedAliasGroups(await repository.ListAsync(cancellationToken));
            Result noOverlap = confirmed.EnsureNoOverlap(group.Id, definition.Value);
            if (noOverlap.IsFailure)
            {
                return Result.Failure<SkillAliasGroupResponse>(noOverlap.Errors);
            }
        }

        Result edited = group.Edit(definition.Value, timeProvider.GetUtcNow());
        if (edited.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(edited.Errors);
        }

        await change.CommitAsync(cancellationToken);

        return Result.Success(group.ToResponse());
    }
}
