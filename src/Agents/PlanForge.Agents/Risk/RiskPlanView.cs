using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Matching;

namespace PlanForge.Agents.Risk;

/// <summary>
/// The plan version as the risk rules read it: lookups over the allocation input and result, built once per analysis.
/// Holders are counted alias-aware, at the task's minimum proficiency, over the whole pool.
/// </summary>
internal sealed class RiskPlanView
{
    private readonly IReadOnlyList<MemberAvailability> _members;
    private readonly Dictionary<MemberId, MemberLoad> _loads;
    private readonly Dictionary<string, MemberId[]> _assigneesByTask;
    private readonly Dictionary<MemberId, int> _poolPositions;

    public RiskPlanView(RiskAnalysisRequest request)
    {
        Policy = request.Policy;
        Tasks = request.Input.Tasks;
        Matcher = new SkillMatcher(request.Input.Pool.AliasGroups);
        _members = request.Input.Pool.Members;
        _poolPositions = _members.Select((member, index) => (member.MemberId, index)).ToDictionary(pair => pair.MemberId, pair => pair.index);
        _loads = request.Allocation.Loads.ToDictionary(load => load.MemberId);
        UnassignedReasons = request.Allocation.Unassigned.ToDictionary(item => item.TaskId, item => item.Reason, StringComparer.Ordinal);
        _assigneesByTask = request.Allocation.Assignments
            .GroupBy(assignment => assignment.TaskId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(assignment => assignment.MemberId).Distinct().ToArray(), StringComparer.Ordinal);
    }

    public RiskPolicy Policy { get; }

    public SkillMatcher Matcher { get; }

    public IReadOnlyList<PlanTask> Tasks { get; }

    public IReadOnlyDictionary<string, UnassignedReason> UnassignedReasons { get; }

    /// <summary>The tasks that have at least one assignee, in task order.</summary>
    public IEnumerable<PlanTask> AssignedTasks => Tasks.Where(task => _assigneesByTask.ContainsKey(task.TaskId));

    /// <summary>The loads at or above the overload threshold, in pool order. A member with no available hours is never overloaded.</summary>
    public IEnumerable<MemberLoad> OverloadedLoads =>
        _members
            .Select(member => _loads.GetValueOrDefault(member.MemberId))
            .OfType<MemberLoad>()
            .Where(load => load.AvailableHours > 0m && load.AssignedHours / load.AvailableHours * 100m >= Policy.OverloadThresholdPercent);

    public int PoolPosition(MemberId memberId) => _poolPositions[memberId];

    /// <summary>The members who hold the task's skill at its minimum proficiency, in pool order.</summary>
    public IReadOnlyList<MemberId> HoldersOf(PlanTask task) =>
    [
        .. _members
            .Where(member => Matcher.Holds(new PoolMemberSkills(member.Skills), task.SkillKey, task.MinimumProficiency))
            .Select(member => member.MemberId),
    ];

    public IReadOnlyList<MemberId> AssigneesOf(PlanTask task) => _assigneesByTask.GetValueOrDefault(task.TaskId) ?? [];

    /// <summary>The ids of the tasks that name <paramref name="task"/> in their <c>DependsOn</c>, in task order.</summary>
    public IReadOnlyList<string> DependantsOf(PlanTask task) =>
        [.. Tasks.Where(other => other.DependsOn.Contains(task.TaskId, StringComparer.Ordinal)).Select(other => other.TaskId)];

    /// <summary>
    /// Members who hold the skill (or an alias) below the task's level and have free hours for the whole estimate: highest
    /// proficiency first, then most free hours, then lowest member id.
    /// </summary>
    public IReadOnlyList<UpskillCandidate> UpskillCandidatesFor(PlanTask task) =>
    [
        .. _members
            .Select(member => new UpskillCandidate(
                member.MemberId, Matcher.HeldProficiency(new PoolMemberSkills(member.Skills), task.SkillKey), FreeHoursOf(member.MemberId)))
            .Where(candidate => candidate.CurrentProficiency > 0 && candidate.CurrentProficiency < task.MinimumProficiency)
            .Where(candidate => candidate.FreeHours >= task.EstimatedHours)
            .OrderByDescending(candidate => candidate.CurrentProficiency)
            .ThenByDescending(candidate => candidate.FreeHours)
            .ThenBy(candidate => candidate.MemberId.Value),
    ];

    private decimal FreeHoursOf(MemberId memberId) =>
        _loads.TryGetValue(memberId, out MemberLoad? load) ? Math.Max(0m, load.AvailableHours - load.AssignedHours) : 0m;
}
