using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Matching;

namespace PlanForge.Agents.Allocation;

/// <summary>
/// The deterministic assignment rule (ADR 0014, plan 4.3). Tasks with the fewest qualified members go first. Each task
/// tries its qualified members in this order: closest fit first (held proficiency nearest the task minimum, so senior
/// members stay free for work only they can do), then specialists before multi-skilled members, then most free hours,
/// then member id. A task is given whole to the first candidate with enough hours, or split in the same order when it
/// is at least twice the minimum portion. It is all or nothing: a task that cannot be covered completely consumes no
/// hours and is reported unassigned. Pinned tasks are placed first (see <c>AllocatePinned</c>) and are never split.
/// The result does not depend on the order of the input.
/// </summary>
internal static class CapacityAllocator
{
    /// <summary>Allocates <paramref name="tasks"/> within the capacity of the pool. The input is assumed valid.</summary>
    public static AllocationResult Allocate(
        IReadOnlyList<PlanTask> tasks, PoolAvailability pool, AllocationPolicy policy, int projectWeeks, IReadOnlyList<TaskPin> pins)
    {
        var matcher = new SkillMatcher(pool.AliasGroups);
        Dictionary<MemberId, decimal> available = pool.Members.ToDictionary(
            member => member.MemberId,
            member => AvailableHoursCalculator.Calculate(member, projectWeeks, policy.CapacityCeiling));
        Dictionary<MemberId, decimal> free = new(available);
        Dictionary<MemberId, int> qualifications = CountQualifications(tasks, pool.Members, matcher);

        List<Assignment> assignments = [];
        List<UnassignedTask> unassigned = [];

        AllocatePinned(tasks, pins, pool.Members, matcher, free, assignments, unassigned);
        IReadOnlyList<PlanTask> unpinned = [.. tasks.Where(task => pins.All(pin => pin.TaskId != task.TaskId))];

        foreach ((PlanTask task, IReadOnlyList<MemberAvailability> qualified) in InAllocationOrder(unpinned, pool.Members, matcher))
        {
            List<Assignment>? portions = TryAssign(task, InCandidateOrder(task, qualified, qualifications, free, matcher), free, policy.MinimumSplitHours);

            if (portions is null)
            {
                unassigned.Add(new UnassignedTask(task.TaskId, qualified.Count == 0 ? UnassignedReason.NoQualifiedMember : UnassignedReason.InsufficientCapacity));
                continue;
            }

            foreach (Assignment portion in portions)
            {
                free[portion.MemberId] -= portion.Hours;
            }

            assignments.AddRange(portions);
        }

        return new AllocationResult(
            [.. assignments.OrderBy(a => a.TaskId, StringComparer.Ordinal).ThenBy(a => OrdinalKey(a.MemberId), StringComparer.Ordinal)],
            [.. unassigned.OrderBy(u => u.TaskId, StringComparer.Ordinal)],
            [.. pool.Members
                .OrderBy(member => OrdinalKey(member.MemberId), StringComparer.Ordinal)
                .Select(member => new MemberLoad(member.MemberId, available[member.MemberId], available[member.MemberId] - free[member.MemberId]))],
            []); // Story owners are left empty here; PlanAllocator fills them in.
    }

    /// <summary>
    /// Pinned tasks go first, in task id order, whole to their member or not at all, so a pin is never silently
    /// re-routed. The reason order is: nobody in the pool qualifies, then the pinned member does not, then the hours do not fit.
    /// </summary>
    private static void AllocatePinned(
        IReadOnlyList<PlanTask> tasks,
        IReadOnlyList<TaskPin> pins,
        IReadOnlyList<MemberAvailability> members,
        SkillMatcher matcher,
        Dictionary<MemberId, decimal> free,
        List<Assignment> assignments,
        List<UnassignedTask> unassigned)
    {
        Dictionary<string, PlanTask> taskById = tasks.ToDictionary(task => task.TaskId, StringComparer.Ordinal);

        foreach (TaskPin pin in pins.OrderBy(pin => pin.TaskId, StringComparer.Ordinal))
        {
            PlanTask task = taskById[pin.TaskId];
            UnassignedReason? reason = PinProblem(task, pin, members, matcher, free);

            if (reason is { } unassignedReason)
            {
                unassigned.Add(new UnassignedTask(task.TaskId, unassignedReason));
                continue;
            }

            free[pin.MemberId] -= task.EstimatedHours;
            assignments.Add(new Assignment(task.TaskId, pin.MemberId, task.EstimatedHours));
        }
    }

    private static UnassignedReason? PinProblem(
        PlanTask task, TaskPin pin, IReadOnlyList<MemberAvailability> members, SkillMatcher matcher, Dictionary<MemberId, decimal> free)
    {
        if (!members.Any(member => Holds(matcher, member, task.SkillKey, task.MinimumProficiency)))
        {
            return UnassignedReason.NoQualifiedMember;
        }

        MemberAvailability pinned = members.Single(member => member.MemberId == pin.MemberId);
        if (!Holds(matcher, pinned, task.SkillKey, task.MinimumProficiency))
        {
            return UnassignedReason.PinnedMemberNotQualified;
        }

        return free[pin.MemberId] < task.EstimatedHours ? UnassignedReason.PinnedMemberOverCapacity : null;
    }

    private static Dictionary<MemberId, int> CountQualifications(
        IReadOnlyList<PlanTask> tasks, IReadOnlyList<MemberAvailability> members, SkillMatcher matcher)
    {
        var requirements = tasks.Select(task => (task.SkillKey, task.MinimumProficiency)).Distinct().ToList();

        return members.ToDictionary(
            member => member.MemberId,
            member => requirements.Count(need => Holds(matcher, member, need.SkillKey, need.MinimumProficiency)));
    }

    private static IEnumerable<(PlanTask Task, IReadOnlyList<MemberAvailability> Qualified)> InAllocationOrder(
        IReadOnlyList<PlanTask> tasks, IReadOnlyList<MemberAvailability> members, SkillMatcher matcher) =>
        tasks
            .Select(task => (Task: task, Qualified: (IReadOnlyList<MemberAvailability>)[.. members.Where(member => Holds(matcher, member, task.SkillKey, task.MinimumProficiency))]))
            .OrderBy(entry => entry.Qualified.Count)
            .ThenByDescending(entry => entry.Task.EstimatedHours)
            .ThenBy(entry => entry.Task.TaskId, StringComparer.Ordinal);

    private static List<MemberAvailability> InCandidateOrder(
        PlanTask task,
        IReadOnlyList<MemberAvailability> qualified,
        Dictionary<MemberId, int> qualifications,
        Dictionary<MemberId, decimal> free,
        SkillMatcher matcher) =>
        [.. qualified
            .OrderBy(member => ProficiencyGap(matcher, member, task))
            .ThenBy(member => qualifications[member.MemberId])
            .ThenBy(member => SkillYears(matcher, member, task) is null)
            .ThenBy(member => SkillYears(matcher, member, task))
            .ThenBy(member => member.YearsOfExperience is null)
            .ThenBy(member => member.YearsOfExperience)
            .ThenByDescending(member => free[member.MemberId])
            .ThenBy(member => OrdinalKey(member.MemberId), StringComparer.Ordinal)];

    // Years only break ties (ADR 0058): fewer years first, and a recorded value before an unrecorded one.
    private static int? SkillYears(SkillMatcher matcher, MemberAvailability member, PlanTask task) =>
        matcher.HeldYears(new PoolMemberSkills(member.Skills), task.SkillKey);

    /// <summary>How far above the task minimum the member is. Qualified members are never below it, so the gap is zero or more.</summary>
    private static int ProficiencyGap(SkillMatcher matcher, MemberAvailability member, PlanTask task) =>
        matcher.HeldProficiency(new PoolMemberSkills(member.Skills), task.SkillKey) - task.MinimumProficiency;

    private static List<Assignment>? TryAssign(
        PlanTask task, List<MemberAvailability> candidates, Dictionary<MemberId, decimal> free, decimal minimumSplit)
    {
        MemberAvailability? whole = candidates.FirstOrDefault(candidate => free[candidate.MemberId] >= task.EstimatedHours);
        if (whole is not null)
        {
            return [new Assignment(task.TaskId, whole.MemberId, task.EstimatedHours)];
        }

        return task.EstimatedHours >= 2 * minimumSplit ? TrySplit(task, candidates, free, minimumSplit) : null;
    }

    private static List<Assignment>? TrySplit(
        PlanTask task, List<MemberAvailability> candidates, Dictionary<MemberId, decimal> free, decimal minimumSplit)
    {
        List<Assignment> portions = [];
        decimal remaining = task.EstimatedHours;

        foreach (MemberAvailability candidate in candidates)
        {
            decimal take = Math.Min(free[candidate.MemberId], remaining);
            if (take < minimumSplit)
            {
                continue;
            }

            decimal rest = remaining - take;
            if (rest > 0m && rest < minimumSplit)
            {
                take = remaining - minimumSplit;
                if (take < minimumSplit)
                {
                    continue;
                }
            }

            portions.Add(new Assignment(task.TaskId, candidate.MemberId, take));
            remaining -= take;

            if (remaining == 0m)
            {
                return portions;
            }
        }

        return null;
    }

    private static bool Holds(SkillMatcher matcher, MemberAvailability member, string skillKey, int minimumProficiency) =>
        matcher.Holds(new PoolMemberSkills(member.Skills), skillKey, minimumProficiency);

    private static string OrdinalKey(MemberId memberId) => memberId.Value.ToString("D");
}
