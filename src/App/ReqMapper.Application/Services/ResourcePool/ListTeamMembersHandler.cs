using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.ResourcePool;

namespace ReqMapper.Application.Services.ResourcePool;

/// <summary>Lists the current owner's team members, ordered by name (ignoring case), then ID.</summary>
public sealed class ListTeamMembersHandler(ITeamMemberRepository repository)
{
    public async Task<IReadOnlyList<TeamMemberResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var members = await repository.ListAsync(cancellationToken);

        return
        [
            .. members
                .OrderBy(member => member.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(member => member.Id.Value)
                .Select(member => member.ToResponse()),
        ];
    }
}
