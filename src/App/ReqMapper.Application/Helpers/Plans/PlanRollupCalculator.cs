using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// The one definition of the plan's figures, over any set of tasks. Each task is exactly one status, so the three
/// hour figures add up to the estimate and the counts never overlap.
/// </summary>
public static class PlanRollupCalculator
{
    public static PlanRollupResponse Rollup(IReadOnlyCollection<ClassifiedTask> tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        decimal assigned = HoursOf(tasks, PlanTaskStatus.Assigned);
        decimal unassigned = HoursOf(tasks, PlanTaskStatus.Unassigned);
        decimal skillGap = HoursOf(tasks, PlanTaskStatus.SkillGap);

        return new PlanRollupResponse(
            tasks.Count,
            assigned + unassigned + skillGap,
            assigned,
            unassigned,
            skillGap,
            tasks.Count(task => task.Status == PlanTaskStatus.Unassigned),
            tasks.Count(task => task.Status == PlanTaskStatus.SkillGap));
    }

    /// <summary>
    /// The members with assigned hours on these tasks, plus the <paramref name="owners"/> (who may have none here).
    /// Highest hours first, then name, then id.
    /// </summary>
    public static IReadOnlyList<NodePersonResponse> People(
        IReadOnlyCollection<ClassifiedTask> tasks,
        IReadOnlyCollection<StoryOwner> owners,
        IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(owners);
        ArgumentNullException.ThrowIfNull(names);

        Dictionary<Guid, decimal> hours = tasks
            .SelectMany(task => task.Assignments)
            .GroupBy(assignment => assignment.MemberId.Value)
            .ToDictionary(group => group.Key, group => group.Sum(assignment => assignment.Hours));
        IEnumerable<Guid> members = hours.Keys.Union(owners.Select(owner => owner.MemberId.Value));

        return
        [
            .. members
                .Select(member => new NodePersonResponse(
                    member,
                    names.GetValueOrDefault(member),
                    hours.GetValueOrDefault(member),
                    owners.Count(owner => owner.MemberId.Value == member)))
                .OrderByDescending(person => person.AssignedHours)
                .ThenBy(person => person.MemberName is null)
                .ThenBy(person => person.MemberName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(person => person.MemberId),
        ];
    }

    private static decimal HoursOf(IReadOnlyCollection<ClassifiedTask> tasks, PlanTaskStatus status) =>
        tasks.Where(task => task.Status == status).Sum(task => task.Task.EstimatedHours);
}
