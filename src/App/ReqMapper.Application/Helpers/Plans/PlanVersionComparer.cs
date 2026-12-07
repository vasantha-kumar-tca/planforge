using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// Works out, in plain C#, what changed from one plan version to another: the tasks whose estimate or assignments
/// differ (or that exist in one version only), the hours per person on each side, and the risks that appeared or went away.
/// Risks are matched on what they are about (the task, the person, the skill and the person), never on their finding ID,
/// because the IDs are numbered afresh for every version. Names are looked up in the given dictionary, so a deleted member has none.
/// </summary>
public static class PlanVersionComparer
{
    private const string UnassignableKind = "unassignable";
    private const string OverloadedKind = "overloaded";
    private const string BusFactorKind = "busFactor";
    private const string BottleneckKind = "bottleneck";

    public static PlanVersionChanges Compare(
        PlanContent from,
        RiskFindings fromRisks,
        PlanContent to,
        RiskFindings toRisks,
        IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(fromRisks);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(toRisks);
        ArgumentNullException.ThrowIfNull(names);

        Dictionary<string, RiskChangeResponse> before = RisksOf(fromRisks, from, names);
        Dictionary<string, RiskChangeResponse> after = RisksOf(toRisks, to, names);

        return new PlanVersionChanges(
            ChangedTasks(from, to, names),
            MemberHours(from, to, names),
            [.. after.Where(risk => !before.ContainsKey(risk.Key)).Select(risk => risk.Value)],
            [.. before.Where(risk => !after.ContainsKey(risk.Key)).Select(risk => risk.Value)]);
    }

    private static List<TaskChangeResponse> ChangedTasks(PlanContent from, PlanContent to, IReadOnlyDictionary<Guid, string> names)
    {
        Dictionary<string, PlanTask> fromTasks = from.Tasks.ToDictionary(task => task.TaskId);
        Dictionary<string, PlanTask> toTasks = to.Tasks.ToDictionary(task => task.TaskId);

        // Every task once: the newer version's tasks in plan order, then the ones only the older version has.
        IEnumerable<PlanTask> tasks = to.Tasks.Concat(from.Tasks.Where(task => !toTasks.ContainsKey(task.TaskId)));

        List<TaskChangeResponse> changes = [];
        foreach (PlanTask task in tasks)
        {
            string taskId = task.TaskId;
            List<TaskAssignmentResponse> fromAssignments = AssignmentsOf(taskId, from, names);
            List<TaskAssignmentResponse> toAssignments = AssignmentsOf(taskId, to, names);
            decimal fromHours = fromTasks.TryGetValue(taskId, out PlanTask? fromTask) ? fromTask.EstimatedHours : 0m;
            decimal toHours = toTasks.TryGetValue(taskId, out PlanTask? toTask) ? toTask.EstimatedHours : 0m;

            if (fromHours != toHours || !fromAssignments.SequenceEqual(toAssignments))
            {
                changes.Add(new TaskChangeResponse(taskId, task.Title, fromHours, toHours, fromAssignments, toAssignments));
            }
        }

        return changes;
    }

    // Sorted so the same split in a different order does not count as a change.
    private static List<TaskAssignmentResponse> AssignmentsOf(string taskId, PlanContent content, IReadOnlyDictionary<Guid, string> names) =>
        [
            .. content.Allocation.Assignments
                .Where(assignment => assignment.TaskId == taskId)
                .Select(assignment => new TaskAssignmentResponse(assignment.MemberId.Value, PlanMemberNames.Of(assignment.MemberId.Value, names), assignment.Hours))
                .OrderBy(assignment => assignment.MemberId),
        ];

    private static List<MemberHoursComparisonResponse> MemberHours(PlanContent from, PlanContent to, IReadOnlyDictionary<Guid, string> names)
    {
        Dictionary<Guid, decimal> fromHours = AssignedHours(from);
        Dictionary<Guid, decimal> toHours = AssignedHours(to);

        return
        [
            .. fromHours.Keys.Union(toHours.Keys)
                .Select(memberId => Member(memberId, fromHours.GetValueOrDefault(memberId), toHours.GetValueOrDefault(memberId), names))
                .Where(member => member.FromAssignedHours != 0m || member.ToAssignedHours != 0m)
                .OrderByDescending(member => Math.Abs(member.DifferenceHours))
                .ThenBy(member => member.MemberName is null)
                .ThenBy(member => member.MemberName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(member => member.MemberId),
        ];
    }

    private static MemberHoursComparisonResponse Member(Guid memberId, decimal fromHours, decimal toHours, IReadOnlyDictionary<Guid, string> names) =>
        new(memberId, PlanMemberNames.Of(memberId, names), fromHours, toHours, toHours - fromHours);

    // The pool is included so a member with no hours in this version still appears in the union.
    private static Dictionary<Guid, decimal> AssignedHours(PlanContent content)
    {
        Dictionary<Guid, decimal> hours = content.Pool.Members.ToDictionary(member => member.MemberId.Value, _ => 0m);
        foreach (MemberLoad load in content.Allocation.Loads)
        {
            hours[load.MemberId.Value] = load.AssignedHours;
        }

        return hours;
    }

    private static Dictionary<string, RiskChangeResponse> RisksOf(RiskFindings findings, PlanContent content, IReadOnlyDictionary<Guid, string> names)
    {
        Dictionary<string, PlanTask> tasks = content.Tasks.ToDictionary(task => task.TaskId);
        Dictionary<string, string> skills = content.Tasks.GroupBy(task => task.SkillKey).ToDictionary(group => group.Key, group => group.First().SkillName);
        Dictionary<string, RiskChangeResponse> risks = [];

        foreach (UnassignableTaskFinding finding in findings.Unassignable)
        {
            risks[$"{UnassignableKind}|{finding.TaskId}"] = TaskRisk(UnassignableKind, finding.TaskId, tasks);
        }

        foreach (OverloadFinding finding in findings.Overloaded)
        {
            risks[$"{OverloadedKind}|{finding.MemberId.Value}"] = new RiskChangeResponse(
                OverloadedKind, null, null, finding.MemberId.Value, PlanMemberNames.Of(finding.MemberId.Value, names), null);
        }

        foreach (BusFactorFinding finding in findings.BusFactor)
        {
            risks[$"{BusFactorKind}|{finding.SkillKey}|{finding.MemberId.Value}"] = new RiskChangeResponse(
                BusFactorKind,
                null,
                null,
                finding.MemberId.Value,
                PlanMemberNames.Of(finding.MemberId.Value, names),
                skills.GetValueOrDefault(finding.SkillKey, finding.SkillKey));
        }

        foreach (BottleneckFinding finding in findings.Bottlenecks)
        {
            risks[$"{BottleneckKind}|{finding.TaskId}"] = TaskRisk(BottleneckKind, finding.TaskId, tasks);
        }

        return risks;
    }

    private static RiskChangeResponse TaskRisk(string kind, string taskId, Dictionary<string, PlanTask> tasks) =>
        new(kind, taskId, tasks.TryGetValue(taskId, out PlanTask? task) ? task.Title : null, null, null, null);
}
