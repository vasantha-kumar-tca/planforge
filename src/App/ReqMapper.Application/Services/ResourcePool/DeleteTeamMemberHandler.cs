using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Application.Helpers.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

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
