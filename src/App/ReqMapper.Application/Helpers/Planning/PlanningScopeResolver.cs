using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Planning;

/// <summary>
/// Turns the scope a user asked for into the <see cref="PlanningScope"/> snapshot of a run: it checks the request,
/// loads the picked teams and their members, and refuses a team that has nobody to plan with.
/// </summary>
public sealed class PlanningScopeResolver(ITeamRepository teams, ITeamMemberRepository members)
{
    public async Task<Result<PlanningScope>> ResolveAsync(StartPlanningRunRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return Result.Success(PlanningScope.EntirePool);
        }

        PlanningScopeMode? parsed = ParseMode(request.Mode);
        if (parsed is not { } mode)
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeModeInvalid);
        }

        IReadOnlyList<Guid> teamIds = request.TeamIds ?? [];
        return mode switch
        {
            PlanningScopeMode.Teams => await ResolveTeamsAsync(teamIds, cancellationToken),
            _ when teamIds.Count > 0 => Result.Failure<PlanningScope>(PlanningRunErrors.ScopeTeamsNotAllowed),
            PlanningScopeMode.BestTechnology => Result.Success(PlanningScope.BestTechnology),
            _ => Result.Success(PlanningScope.EntirePool),
        };
    }

    // By name only: Enum.TryParse would also take a number such as "1" or a list such as "EntirePool,Teams".
    private static PlanningScopeMode? ParseMode(string? text) =>
        Enum.GetValues<PlanningScopeMode>().Cast<PlanningScopeMode?>()
            .FirstOrDefault(mode => string.Equals(mode.ToString(), text, StringComparison.OrdinalIgnoreCase));

    private async Task<Result<PlanningScope>> ResolveTeamsAsync(IReadOnlyList<Guid> requestedIds, CancellationToken cancellationToken)
    {
        if (requestedIds.Count == 0)
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeNeedsTeams);
        }

        Guid[] distinctIds = [.. requestedIds.Distinct()];
        if (distinctIds.Length > ResourcePoolLimits.MaxTeamsPerPlanningRun)
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeTooManyTeams);
        }

        // An empty GUID cannot be a TeamId, and no team can have it.
        if (distinctIds.Contains(Guid.Empty))
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeTeamNotFound(Guid.Empty));
        }

        IReadOnlyList<Team> found = await teams.ListByIdsAsync([.. distinctIds.Select(id => new TeamId(id))], cancellationToken);
        Dictionary<Guid, Team> foundById = found.ToDictionary(team => team.Id.Value);
        Guid? missing = distinctIds.Where(id => !foundById.ContainsKey(id)).Cast<Guid?>().FirstOrDefault();
        if (missing is not null)
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeTeamNotFound(missing.Value));
        }

        // Keep the order the user picked the teams in.
        List<Team> picked = [.. distinctIds.Select(id => foundById[id])];

        Dictionary<TeamId, IReadOnlyList<TeamMember>> membersByTeam = [];
        foreach (Team team in picked)
        {
            membersByTeam[team.Id] = await members.ListByTeamAsync(team.Id, cancellationToken);
        }

        string[] emptyTeams = [.. picked.Where(team => membersByTeam[team.Id].Count == 0).Select(team => team.Name.DisplayName)];
        if (emptyTeams.Length > 0)
        {
            return Result.Failure<PlanningScope>(PlanningRunErrors.ScopeHasNoMembers(emptyTeams));
        }

        return PlanningScope.ForTeams(
            [.. picked.Select(team => team.Id)],
            [.. picked.Select(team => team.Name.DisplayName)],
            [.. picked.SelectMany(team => membersByTeam[team.Id]).Select(member => member.Id)]);
    }
}
