using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Application.Contracts.Models.Plans;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>
/// Names the skills of a placeholder for display. A placeholder keeps skill keys only; the plan's own tasks know the
/// display name of a skill they need, so that name is used when there is one, else the key.
/// </summary>
public static class PlaceholderSkillNames
{
    public static List<string> Of(MemberAvailability member, PlanContent content)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(content);

        return [.. member.Skills.Select(skill => content.Tasks.FirstOrDefault(task => task.SkillKey == skill.SkillKey)?.SkillName ?? skill.SkillKey)];
    }
}
