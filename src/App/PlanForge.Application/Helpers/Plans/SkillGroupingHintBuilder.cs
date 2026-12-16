using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// The "potential match based on skill grouping" note for unassigned tasks. A task whose skill has no holder under the
/// confirmed groups may still match people through a Suggested group the owner has not confirmed. The note is
/// deterministic and read-only: it never applies a group (ADR 0013), it only points one out.
/// </summary>
public static class SkillGroupingHintBuilder
{
    public static IReadOnlyDictionary<string, string> Hints(PlanContent content, IReadOnlyList<SkillAliasGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(groups);

        HashSet<string> unassigned = [.. content.Allocation.Unassigned
            .Where(task => task.Reason == UnassignedReason.NoQualifiedMember)
            .Select(task => task.TaskId)];

        if (unassigned.Count == 0 || groups.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        Dictionary<string, PlanTask> tasks = content.Tasks.ToDictionary(task => task.TaskId);
        IReadOnlyList<SkillAliasGroup> suggested = [.. groups.Where(group => group.Status == SkillAliasGroupStatus.Suggested)];

        Dictionary<string, string> hints = [];
        foreach (string taskId in unassigned)
        {
            if (!tasks.TryGetValue(taskId, out PlanTask? task))
            {
                continue;
            }

            foreach (SkillAliasGroup group in suggested)
            {
                HashSet<string> keys = [.. group.AllNames.Select(name => name.Key)];
                if (!keys.Contains(task.SkillKey))
                {
                    continue;
                }

                int holders = content.Pool.Members.Count(member => member.Skills
                    .Any(skill => keys.Contains(skill.SkillKey) && skill.Proficiency >= task.MinimumProficiency));

                if (holders == 0)
                {
                    continue;
                }

                string who = holders == 1 ? "1 member holds" : $"{holders} members hold";
                hints[taskId] =
                    $"Potential match based on skill grouping: {who} a related skill. "
                    + $"Confirm the alias group “{group.CanonicalName.DisplayName}” to match them.";
                break;
            }
        }

        return hints;
    }
}
