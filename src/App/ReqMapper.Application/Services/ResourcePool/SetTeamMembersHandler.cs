using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Helpers.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>
/// Makes a team's members exactly the given list: listed members move here (leaving any other team) and
/// former members that are not listed get no team. Nothing changes unless every listed member exists.
/// </summary>
public sealed class SetTeamMembersHandler(ITeamRepository teams, ITeamMemberRepository members)
{
    public async Task<Result<TeamResponse>> HandleAsync(SetTeamMembersCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Request);

        Result<Team> found = await teams.FindAsync(command.TeamId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<TeamResponse>(found.Errors);
        }

        Team team = found.Value;
        IReadOnlyList<Guid> requested = [.. (command.Request.MemberIds ?? []).Distinct()];
        if (requested.Count > ResourcePoolLimits.MaxMembersPerTeam)
        {
            return Result.Failure<TeamResponse>(ResourcePoolErrors.TooManyTeamMembers);
        }

        Result<IReadOnlyList<TeamMember>> chosen = await FindChosenAsync(requested, cancellationToken);
        if (chosen.IsFailure)
        {
            return Result.Failure<TeamResponse>(chosen.Errors);
        }

        IReadOnlyList<TeamMember> former = await members.ListByTeamAsync(team.Id, cancellationToken);
        foreach (TeamMember member in former.Where(member => !chosen.Value.Contains(member)))
        {
            member.AssignToTeam(null);
        }

        foreach (TeamMember member in chosen.Value)
        {
            member.AssignToTeam(team.Id);
        }

        await members.SaveChangesAsync(cancellationToken);

        return Result.Success(team.ToResponse(chosen.Value.Count));
    }

    private async Task<Result<IReadOnlyList<TeamMember>>> FindChosenAsync(
        IReadOnlyList<Guid> requested, CancellationToken cancellationToken)
    {
        // An empty GUID cannot be a MemberId, and no member can have it.
        Guid? empty = requested.Cast<Guid?>().FirstOrDefault(id => id == Guid.Empty);
        if (empty is not null)
        {
            return Result.Failure<IReadOnlyList<TeamMember>>(ResourcePoolErrors.UnknownTeamMember(Guid.Empty));
        }

        IReadOnlyList<TeamMember> found = await members.ListByIdsAsync([.. requested.Select(id => new MemberId(id))], cancellationToken);
        Guid? unknown = requested.Cast<Guid?>().FirstOrDefault(id => found.All(member => member.Id.Value != id));

        return unknown is null
            ? Result.Success(found)
            : Result.Failure<IReadOnlyList<TeamMember>>(ResourcePoolErrors.UnknownTeamMember(unknown.Value));
    }
}
