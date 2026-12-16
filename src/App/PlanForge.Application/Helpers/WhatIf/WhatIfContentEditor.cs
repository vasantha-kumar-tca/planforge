using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.WhatIf;
using PlanForge.Domain.Planning;
using PlanForge.Domain.ResourcePool;
using MemberId = PlanForge.Agents.Abstractions.Matching.MemberId;

namespace PlanForge.Application.Helpers.WhatIf;

/// <summary>
/// Applies checked changes to a copy of a plan's content: the plan's own pool rows, placeholders and pins. The order is
/// fixed (removals, additions, capacity, leave, pins) so the same changes always give the same content. The Resource Pool
/// itself is never touched. The allocation of the returned content is still the old one; the dry run replaces it.
/// </summary>
public sealed class WhatIfContentEditor(ISkillNameNormaliser skillNames)
{
    public PlanContent Edit(PlanContent content, IReadOnlyList<WhatIfVerdict> ready, IReadOnlyList<TeamMember> team)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(ready);
        ArgumentNullException.ThrowIfNull(team);

        List<MemberAvailability> members = [.. content.Pool.Members];
        List<PlanPlaceholder> placeholders = [.. content.Placeholders];
        List<TaskPin> pins = [.. content.Pins];

        foreach (WhatIfChange removal in ChangesOf(ready, WhatIfChangeKind.RemoveMember))
        {
            members.RemoveAll(member => member.MemberId.Value == removal.MemberId);
            placeholders.RemoveAll(placeholder => placeholder.MemberId.Value == removal.MemberId);
            pins.RemoveAll(pin => pin.MemberId.Value == removal.MemberId);
        }

        foreach (WhatIfChange addition in ChangesOf(ready, WhatIfChangeKind.AddMember))
        {
            TeamMember member = team.First(candidate => candidate.Id.Value == addition.MemberId);
            members.Add(new MemberAvailability(
                new MemberId(addition.MemberId),
                [.. member.Skills.Select(skill => new SkillLevel(skill.Name.Key, skill.Proficiency.Value, skill.YearsOfExperience?.Value))],
                addition.ToWeeklyHours ?? 0m,
                0m,
                member.YearsOfExperience?.Value));
        }

        foreach (WhatIfVerdict placeholder in ready.Where(verdict => verdict.Change?.Kind == WhatIfChangeKind.AddPlaceholder))
        {
            WhatIfChange change = placeholder.Change ?? throw new InvalidOperationException("A ready change has its change.");
            members.Add(new MemberAvailability(new MemberId(change.MemberId), SkillsOf(placeholder.Request), change.ToWeeklyHours ?? 0m, 0m));
            placeholders.Add(new PlanPlaceholder(new MemberId(change.MemberId), change.PlaceholderLabel ?? string.Empty));
        }

        foreach (WhatIfChange capacity in ChangesOf(ready, WhatIfChangeKind.WeeklyCapacity))
        {
            Replace(members, capacity.MemberId, member => member with { WeeklyCapacity = capacity.ToWeeklyHours ?? member.WeeklyCapacity });
        }

        foreach (WhatIfChange leave in ChangesOf(ready, WhatIfChangeKind.Leave))
        {
            Replace(members, leave.MemberId, member => member with { LeaveHours = member.LeaveHours + (leave.LeaveHours ?? 0m) });
        }

        foreach (WhatIfChange pin in ChangesOf(ready, WhatIfChangeKind.Unpin, WhatIfChangeKind.Pin))
        {
            pins.RemoveAll(existing => existing.TaskId == pin.TaskId);
            if (pin.Kind == WhatIfChangeKind.Pin)
            {
                pins.Add(new TaskPin(pin.TaskId ?? string.Empty, new MemberId(pin.MemberId)));
            }
        }

        return content with
        {
            Pool = content.Pool with { Members = [.. members.OrderBy(member => member.MemberId.Value)] },
            Placeholders = placeholders,
            Pins = pins,
        };
    }

    private static IEnumerable<WhatIfChange> ChangesOf(IReadOnlyList<WhatIfVerdict> ready, params WhatIfChangeKind[] kinds) =>
        ready.Select(verdict => verdict.Change).OfType<WhatIfChange>().Where(change => kinds.Contains(change.Kind));

    private static void Replace(List<MemberAvailability> members, Guid memberId, Func<MemberAvailability, MemberAvailability> edit)
    {
        int index = members.FindIndex(member => member.MemberId.Value == memberId);
        members[index] = edit(members[index]);
    }

    // The same skill named twice keeps its highest level.
    private List<SkillLevel> SkillsOf(WhatIfChangeRequest request) =>
        [
            .. (request.PlaceholderSkills ?? [])
                .Select(skill => new SkillLevel(skillNames.ToKey(skill.SkillName), skill.Proficiency))
                .GroupBy(skill => skill.SkillKey)
                .Select(group => group.OrderByDescending(skill => skill.Proficiency).First()),
        ];
}
