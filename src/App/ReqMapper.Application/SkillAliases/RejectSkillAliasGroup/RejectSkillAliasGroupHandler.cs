using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.SkillAliases.RejectSkillAliasGroup;

/// <summary>Rejects a Suggested group. It is kept, so the same suggestion is not made again.</summary>
public sealed class RejectSkillAliasGroupHandler(ISkillAliasGroupRepository repository, TimeProvider timeProvider)
{
    public async Task<Result<SkillAliasGroupResponse>> HandleAsync(
        RejectSkillAliasGroupCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        Result<SkillAliasGroup> found = await repository.FindAsync(command.GroupId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(found.Errors);
        }

        Result rejected = found.Value.Reject(timeProvider.GetUtcNow());
        if (rejected.IsFailure)
        {
            return Result.Failure<SkillAliasGroupResponse>(rejected.Errors);
        }

        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(found.Value.ToResponse());
    }
}
