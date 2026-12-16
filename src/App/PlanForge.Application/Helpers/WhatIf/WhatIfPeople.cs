using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Domain.ResourcePool;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>
/// Everyone a What-If message can name against one plan version: the plan's members (a deleted team member has no name and
/// cannot be named), its placeholders, and today's pool members that the plan does not use. The pool is only read.
/// </summary>
public sealed class WhatIfPeople
{
    private readonly Dictionary<Guid, WhatIfPerson> _byId;

    private WhatIfPeople(IReadOnlyList<WhatIfPerson> all)
    {
        All = all;
        _byId = all.ToDictionary(person => person.Id);
    }

    public IReadOnlyList<WhatIfPerson> All { get; }

    public static WhatIfPeople Build(PlanContent content, IReadOnlyList<TeamMember> team)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(team);

        Dictionary<Guid, TeamMember> teamById = team.ToDictionary(member => member.Id.Value);
        Dictionary<Guid, string> placeholderLabels = content.Placeholders.ToDictionary(placeholder => placeholder.MemberId.Value, placeholder => placeholder.Label);
        List<WhatIfPerson> all = [];

        foreach (var member in content.Pool.Members)
        {
            Guid id = member.MemberId.Value;
            if (placeholderLabels.TryGetValue(id, out string? label))
            {
                all.Add(new WhatIfPerson(id, label, member.WeeklyCapacity, PlaceholderSkillNames.Of(member, content), true, true));
            }
            else if (teamById.TryGetValue(id, out TeamMember? teamMember))
            {
                all.Add(new WhatIfPerson(id, teamMember.Name, member.WeeklyCapacity, [.. teamMember.Skills.Select(skill => skill.Name.DisplayName)], true, false));
            }
        }

        HashSet<Guid> onPlan = [.. content.Pool.Members.Select(member => member.MemberId.Value)];
        all.AddRange(team
            .Where(member => !onPlan.Contains(member.Id.Value))
            .Select(member => new WhatIfPerson(
                member.Id.Value, member.Name, member.WeeklyCapacity.Hours, [.. member.Skills.Select(skill => skill.Name.DisplayName)], false, false)));

        return new WhatIfPeople(all);
    }

    public WhatIfPerson? Find(Guid id) => _byId.GetValueOrDefault(id);
}
