using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// Builds the one name list a plan response uses (see <see cref="PlanMemberNames"/>): the team's current names, plus the
/// label of every placeholder the plan carries, so a person a What-If change added is never shown as a former member.
/// </summary>
public static class PlanMemberNameBuilder
{
    public static Dictionary<Guid, string> Build(IEnumerable<TeamMember> team, PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(team);

        return Build(team.Select(member => KeyValuePair.Create(member.Id.Value, member.Name)), content);
    }

    public static Dictionary<Guid, string> Build(IEnumerable<KeyValuePair<Guid, string>> people, PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(content);

        Dictionary<Guid, string> names = new(people);
        foreach (PlanPlaceholder placeholder in content.Placeholders)
        {
            names[placeholder.MemberId.Value] = placeholder.Label;
        }

        return names;
    }
}
