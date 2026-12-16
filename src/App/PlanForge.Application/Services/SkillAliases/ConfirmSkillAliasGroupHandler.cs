using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Helpers.SkillAliases;
using PlanForge.Application.Models.SkillAliases;
using PlanForge.Domain.Results;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Services.SkillAliases;

/// <summary>
/// Confirms a Suggested group, with the members it has now (so an edit made first is kept).
/// Fails when one of its names is already in another confirmed group.
/// </summary>
public sealed class ConfirmSkillAliasGroupHandler(ISkillAliasGroupRepository repository, TimeProvider timeProvider)
{
    public async Task<Result<SkillAliasGroupResponse>> HandleAsync(
        ConfirmSkillAliasGroupCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The right to change is taken before anything is read, so the overlap check below sees
        // every confirm that finished before this one.
        await using IConfirmedGroupsChange change = await repository.BeginConfirmedGroupsChangeAsync(cancellationToken);

        Result<SkillAliasGroup> found = await repository.FindAsync(command.GroupId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(found.Errors);
        }

        // The status rule runs first, so a group that is not Suggested always reports NotSuggested,
        // never an overlap. Nothing is saved when either check fails.
        SkillAliasGroup group = found.Value;
        Result confirmedNow = group.Confirm(timeProvider.GetUtcNow());
        if (confirmedNow.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(confirmedNow.Errors);
        }

        var confirmed = new ConfirmedAliasGroups(await repository.ListAsync(cancellationToken));
        Result noOverlap = confirmed.EnsureNoOverlap(group);
        if (noOverlap.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(noOverlap.Errors);
        }

        await change.CommitAsync(cancellationToken);

        return Result.Success(group.ToResponse());
    }
}
