using ReqMapper.Application.Contracts.Repositories.SkillAliases;
using ReqMapper.Application.Helpers.SkillAliases;
using ReqMapper.Application.Models.SkillAliases;
using ReqMapper.Domain.Results;
using ReqMapper.Domain.SkillAliases;

namespace ReqMapper.Application.Services.SkillAliases;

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
