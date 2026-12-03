using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// The four chart series over the tasks in scope of a filter, so every bar and percentage is computed in C# and the
/// page adds nothing up. Epics come in id order, layers and skills by total hours (highest first, then label) and
/// people by assigned hours (highest first, then name, then id). A group with no task in scope has no bar; every
/// pool member has a load row, with hours from the tasks in scope against all of the member's available hours.
/// </summary>
public static class PlanChartsBuilder
{
    public static PlanChartsResponse Build(
        PlanContent content, IReadOnlyList<ClassifiedTask> inScope, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(inScope);
        ArgumentNullException.ThrowIfNull(names);

        return new PlanChartsResponse(
            HoursByEpic(content, inScope),
            PeopleLoad(content, inScope, names),
            ByTotalHours(inScope, task => task.Task.Layer, task => task.Task.Layer),
            ByTotalHours(inScope, task => task.Task.SkillKey, task => task.Task.SkillName));
    }

    private static List<HoursSplitRowResponse> HoursByEpic(PlanContent content, IReadOnlyList<ClassifiedTask> inScope)
    {
        Dictionary<string, string> epicOfStory = content.Stories.ToDictionary(story => story.StoryId, story => story.EpicId);
        ILookup<string, ClassifiedTask> byEpic = inScope.ToLookup(task => epicOfStory[task.Task.StoryId]);

        return
        [
            .. content.Epics
                .Where(epic => byEpic[epic.EpicId].Any())
                .OrderBy(epic => epic.EpicId, PlanKeyComparer.Instance)
                .Select(epic => Row(epic.EpicId, epic.Title, [.. byEpic[epic.EpicId]])),
        ];
    }

    private static List<HoursSplitRowResponse> ByTotalHours(
        IReadOnlyList<ClassifiedTask> inScope, Func<ClassifiedTask, string> key, Func<ClassifiedTask, string> label) =>
    [
        .. inScope
            .GroupBy(key)
            .Select(group => Row(group.Key, label(group.First()), [.. group]))
            .OrderByDescending(row => row.TotalHours)
            .ThenBy(row => row.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Key, StringComparer.Ordinal),
    ];

    private static HoursSplitRowResponse Row(string key, string label, IReadOnlyCollection<ClassifiedTask> tasks)
    {
        PlanRollupResponse rollup = PlanRollupCalculator.Rollup(tasks);
        return new HoursSplitRowResponse(key, label, rollup.AssignedHours, rollup.UnassignedHours, rollup.SkillGapHours, rollup.EstimatedHours);
    }

    private static List<PersonLoadResponse> PeopleLoad(
        PlanContent content, IReadOnlyList<ClassifiedTask> inScope, IReadOnlyDictionary<Guid, string> names)
    {
        Dictionary<Guid, decimal> assigned = inScope
            .SelectMany(task => task.Assignments)
            .GroupBy(assignment => assignment.MemberId.Value)
            .ToDictionary(group => group.Key, group => group.Sum(assignment => assignment.Hours));

        return
        [
            .. content.Pool.Members
                .Select(member => member.MemberId.Value)
                .Select(member => Load(member, assigned.GetValueOrDefault(member), AvailableHours(content, member), names))
                .OrderByDescending(load => load.AssignedHours)
                .ThenBy(load => load.MemberName is null)
                .ThenBy(load => load.MemberName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(load => load.MemberId),
        ];
    }

    private static PersonLoadResponse Load(Guid member, decimal assigned, decimal available, IReadOnlyDictionary<Guid, string> names) =>
        new(member, names.GetValueOrDefault(member), assigned, available, UtilisationPercentage.Of(assigned, available));

    private static decimal AvailableHours(PlanContent content, Guid member) =>
        content.Allocation.Loads.FirstOrDefault(load => load.MemberId.Value == member)?.AvailableHours ?? 0m;
}
