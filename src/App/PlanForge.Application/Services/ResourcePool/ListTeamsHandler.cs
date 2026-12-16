using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Models.ResourcePool;

namespace PlanForge.Application.Services.ResourcePool;

/// <summary>Lists the current owner's teams with their member counts, ordered by name (ignoring case), then ID.</summary>
public sealed class ListTeamsHandler(ITeamRepository teams)
{
    public async Task<IReadOnlyList<TeamResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<TeamWithMemberCount> all = await teams.ListWithMemberCountsAsync(cancellationToken);

        return
        [
            .. all
                .OrderBy(entry => entry.Team.Name.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Team.Id.Value)
                .Select(entry => entry.Team.ToResponse(entry.MemberCount)),
        ];
    }
}
