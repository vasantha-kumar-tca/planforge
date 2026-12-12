using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Contracts.Services.Ownership;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Creates a team owned by the current user. The name must be valid and not used by another of the owner's teams.</summary>
public sealed class CreateTeamHandler(ITeamRepository teams, ICurrentUser currentUser)
{
    public async Task<Result<TeamResponse>> HandleAsync(TeamNameRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<TeamName> name = TeamName.Create(request.Name);
        if (name.IsFailure)
        {
            return Result.Failure<TeamResponse>(name.Errors);
        }

        if (await teams.NameExistsAsync(name.Value, null, cancellationToken))
        {
            return Result.Failure<TeamResponse>(ResourcePoolErrors.DuplicateTeamName(name.Value));
        }

        Team team = Team.Create(currentUser.Id, name.Value);
        teams.Add(team);
        if (!await teams.TrySaveChangesAsync(cancellationToken))
        {
            return Result.Failure<TeamResponse>(ResourcePoolErrors.DuplicateTeamName(name.Value));
        }

        return Result.Success(team.ToResponse(memberCount: 0));
    }
}
