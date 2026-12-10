using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Allocation;

/// <summary>Checks an <see cref="AllocationRequest"/> before allocation, so the rule only sees input it can trust.</summary>
internal static class AllocationRequestValidator
{
    /// <exception cref="ArgumentException">The request breaks a rule; the message names it.</exception>
    public static void ThrowIfInvalid(AllocationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request.Tasks);
        ArgumentNullException.ThrowIfNull(request.Pool);
        ArgumentNullException.ThrowIfNull(request.Policy);
        ArgumentNullException.ThrowIfNull(request.Pins);

        ThrowIfPolicyInvalid(request.Policy, request.ProjectWeeks);
        ThrowIfTasksInvalid(request.Tasks);
        ThrowIfMembersInvalid(request.Pool.Members);
        ThrowIfPinsInvalid(request.Pins, request.Tasks, request.Pool.Members);
    }

    private static void ThrowIfPolicyInvalid(AllocationPolicy policy, int projectWeeks)
    {
        if (projectWeeks < 1)
        {
            throw new ArgumentException("The project must last at least one week.", nameof(projectWeeks));
        }

        if (policy.CapacityCeiling is <= 0m or > 1m)
        {
            throw new ArgumentException("The capacity ceiling must be above 0 and at most 1.", nameof(policy));
        }

        if (policy.MinimumSplitHours <= 0m)
        {
            throw new ArgumentException("The minimum split portion must be above 0 hours.", nameof(policy));
        }
    }

    private static void ThrowIfTasksInvalid(IReadOnlyList<PlanTask> tasks)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (PlanTask task in tasks)
        {
            if (string.IsNullOrWhiteSpace(task.StoryId))
            {
                throw new ArgumentException($"Task '{task.TaskId}' must belong to a story.", nameof(tasks));
            }

            if (task.EstimatedHours <= 0m)
            {
                throw new ArgumentException($"Task '{task.TaskId}' must have an estimate above 0 hours.", nameof(tasks));
            }

            if (!seen.Add(task.TaskId))
            {
                throw new ArgumentException($"Task id '{task.TaskId}' is used more than once.", nameof(tasks));
            }
        }
    }

    private static void ThrowIfPinsInvalid(IReadOnlyList<TaskPin> pins, IReadOnlyList<PlanTask> tasks, IReadOnlyList<MemberAvailability> members)
    {
        HashSet<string> taskIds = [.. tasks.Select(task => task.TaskId)];
        HashSet<MemberId> memberIds = [.. members.Select(member => member.MemberId)];
        HashSet<string> pinned = new(StringComparer.Ordinal);

        foreach (TaskPin pin in pins)
        {
            if (!taskIds.Contains(pin.TaskId))
            {
                throw new ArgumentException($"A pin names task {pin.TaskId}, which is not in the plan.", nameof(pins));
            }

            if (!memberIds.Contains(pin.MemberId))
            {
                throw new ArgumentException($"A pin names member {pin.MemberId.Value}, who is not in the pool.", nameof(pins));
            }

            if (!pinned.Add(pin.TaskId))
            {
                throw new ArgumentException($"Task {pin.TaskId} is pinned more than once.", nameof(pins));
            }
        }
    }

    private static void ThrowIfMembersInvalid(IReadOnlyList<MemberAvailability> members)
    {
        HashSet<MemberId> seen = [];

        foreach (MemberAvailability member in members)
        {
            if (member.WeeklyCapacity < 0m || member.LeaveHours < 0m)
            {
                throw new ArgumentException($"Member '{member.MemberId.Value}' must not have negative capacity or leave.", nameof(members));
            }

            if (member.YearsOfExperience < 0 || member.Skills.Any(skill => skill.YearsOfExperience < 0))
            {
                throw new ArgumentException($"Member '{member.MemberId.Value}' must not have negative years of experience.", nameof(members));
            }

            if (!seen.Add(member.MemberId))
            {
                throw new ArgumentException($"Member '{member.MemberId.Value}' appears more than once.", nameof(members));
            }
        }
    }
}
