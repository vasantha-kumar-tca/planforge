using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Matching;

namespace ReqMapper.Agents.Allocation;

/// <summary>
/// Proves or refuses a suggested change (ADR 0014, Specification). It adds the suggested pins to the pins already in
/// force, runs <see cref="IPlanAllocator"/> again, and compares with the current allocation, so "fits" has exactly one
/// definition: the allocator's. A suggestion is accepted only when every suggested pin is honoured, no task that has an
/// assignee now loses it, and some assignment changes. The checks run in this order: unknown task or member, member not
/// qualified, conflict with a user pin, then the re-run (not enough hours, would unassign another task, no change).
/// The caller guarantees the suggested pins name each task at most once.
/// </summary>
internal sealed class AllocationSuggestionChecker(IPlanAllocator allocator)
{
    /// <summary>Checks <paramref name="suggested"/> against <paramref name="input"/> and the allocation it produced.</summary>
    public SuggestionCheck Check(AllocationRequest input, AllocationResult current, IReadOnlyList<TaskPin> suggested)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(suggested);

        SuggestionCheck? invalid = FirstInvalidPin(input, suggested);
        if (invalid is not null)
        {
            return invalid;
        }

        AllocationResult proposed = allocator.Allocate(input with { Pins = MergePins(input.Pins, suggested) });

        return Compare(current, proposed, suggested);
    }

    private static SuggestionCheck? FirstInvalidPin(AllocationRequest input, IReadOnlyList<TaskPin> suggested)
    {
        var matcher = new SkillMatcher(input.Pool.AliasGroups);

        foreach (TaskPin pin in suggested)
        {
            PlanTask? task = input.Tasks.FirstOrDefault(candidate => candidate.TaskId == pin.TaskId);
            if (task is null)
            {
                return SuggestionCheck.Rejected(RejectionReason.UnknownTask, pin.TaskId);
            }

            MemberAvailability? member = input.Pool.Members.FirstOrDefault(candidate => candidate.MemberId == pin.MemberId);
            if (member is null)
            {
                return SuggestionCheck.Rejected(RejectionReason.UnknownMember, pin.TaskId);
            }

            if (!matcher.Holds(new PoolMemberSkills(member.Skills), task.SkillKey, task.MinimumProficiency))
            {
                return SuggestionCheck.Rejected(RejectionReason.MemberNotQualified, pin.TaskId);
            }

            if (input.Pins.Any(existing => existing.TaskId == pin.TaskId && existing.MemberId != pin.MemberId))
            {
                return SuggestionCheck.Rejected(RejectionReason.ConflictsWithUserPin, pin.TaskId);
            }
        }

        return null;
    }

    private static List<TaskPin> MergePins(IReadOnlyList<TaskPin> inForce, IReadOnlyList<TaskPin> suggested) =>
        [.. inForce, .. suggested.Where(pin => !inForce.Contains(pin))];

    private static SuggestionCheck Compare(AllocationResult current, AllocationResult proposed, IReadOnlyList<TaskPin> suggested)
    {
        string? pinFailed = suggested.Select(pin => pin.TaskId).Order(StringComparer.Ordinal)
            .FirstOrDefault(taskId => proposed.Unassigned.Any(unassigned => unassigned.TaskId == taskId));
        if (pinFailed is not null)
        {
            return SuggestionCheck.Rejected(RejectionReason.ExceedsAvailableHours, pinFailed);
        }

        string? lostAssignee = current.Assignments.Select(assignment => assignment.TaskId).Distinct().Order(StringComparer.Ordinal)
            .FirstOrDefault(taskId => proposed.Unassigned.Any(unassigned => unassigned.TaskId == taskId));
        if (lostAssignee is not null)
        {
            return SuggestionCheck.Rejected(RejectionReason.WouldUnassignOtherTask, lostAssignee);
        }

        if (current.Assignments.SequenceEqual(proposed.Assignments))
        {
            return SuggestionCheck.Rejected(RejectionReason.NoChange, affectedTaskId: null);
        }

        return SuggestionCheck.Fits(HoursChanges(current, proposed), NewlyAssigned(current, proposed), Moved(current, proposed, suggested));
    }

    private static List<MemberHoursChange> HoursChanges(AllocationResult current, AllocationResult proposed) =>
        [.. proposed.Loads
            .Join(current.Loads, after => after.MemberId, before => before.MemberId, (after, before) => new MemberHoursChange(after.MemberId, before.AssignedHours, after.AssignedHours))
            .Where(change => change.FromHours != change.ToHours)
            .OrderBy(change => change.MemberId.Value.ToString("D"), StringComparer.Ordinal)];

    private static List<string> NewlyAssigned(AllocationResult current, AllocationResult proposed) =>
        [.. current.Unassigned
            .Select(unassigned => unassigned.TaskId)
            .Where(taskId => proposed.Assignments.Any(assignment => assignment.TaskId == taskId))
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// Tasks that have an assignee now and in the proposal, are not pinned by the suggestion, and whose members differ.
    /// A split task is reported with the member who holds most of it, then the lowest member id.
    /// </summary>
    private static List<MovedTask> Moved(AllocationResult current, AllocationResult proposed, IReadOnlyList<TaskPin> suggested)
    {
        HashSet<string> pinned = [.. suggested.Select(pin => pin.TaskId)];

        return
        [
            .. current.Assignments
                .Select(assignment => assignment.TaskId)
                .Distinct()
                .Where(taskId => !pinned.Contains(taskId))
                .Order(StringComparer.Ordinal)
                .Where(taskId => MembersOf(current, taskId).Count > 0 && MembersOf(proposed, taskId).Count > 0 && !MembersOf(current, taskId).SetEquals(MembersOf(proposed, taskId)))
                .Select(taskId => new MovedTask(taskId, MainMember(proposed, taskId))),
        ];
    }

    private static HashSet<MemberId> MembersOf(AllocationResult result, string taskId) =>
        [.. result.Assignments.Where(assignment => assignment.TaskId == taskId).Select(assignment => assignment.MemberId)];

    private static MemberId MainMember(AllocationResult result, string taskId) =>
        result.Assignments
            .Where(assignment => assignment.TaskId == taskId)
            .OrderByDescending(assignment => assignment.Hours)
            .ThenBy(assignment => assignment.MemberId.Value.ToString("D"), StringComparer.Ordinal)
            .First()
            .MemberId;
}
