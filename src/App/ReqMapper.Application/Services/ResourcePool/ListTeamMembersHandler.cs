using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Lists the current owner's team members with their team names, ordered by name (ignoring case), then ID.</summary>
public sealed class ListTeamMembersHandler(ITeamMemberRepository repository, ITeamRepository teams)
{
    public async Task<IReadOnlyList<TeamMemberResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var members = await repository.ListAsync(cancellationToken);
        Dictionary<TeamId, string> teamNames = (await teams.ListWithMemberCountsAsync(cancellationToken))
            .ToDictionary(entry => entry.Team.Id, entry => entry.Team.Name.DisplayName);

        return
        [
            .. members
                .OrderBy(member => member.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(member => member.Id.Value)
                .Select(member => member.ToResponse(
                    member.TeamId is { } teamId ? teamNames.GetValueOrDefault(teamId) : null)),
        ];
    }
}
