using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Models.Plans;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// The only place that turns an allocation into a task status: a task with an assignment is Assigned; without one,
/// "no qualified member" is a SkillGap and any other reason (or none recorded) is Unassigned.
/// </summary>
public static class TaskStatusClassifier
{
    public static ClassifiedTask Classify(PlanTask task, AllocationResult allocation)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(allocation);

        List<Assignment> assignments = [.. allocation.Assignments.Where(assignment => assignment.TaskId == task.TaskId)];
        UnassignedReason? reason = allocation.Unassigned.FirstOrDefault(unassigned => unassigned.TaskId == task.TaskId)?.Reason;

        return new ClassifiedTask(task, StatusOf(assignments, reason), assignments, assignments.Count > 0 ? null : reason);
    }

    private static PlanTaskStatus StatusOf(List<Assignment> assignments, UnassignedReason? reason)
    {
        if (assignments.Count > 0)
        {
            return PlanTaskStatus.Assigned;
        }

        return reason == UnassignedReason.NoQualifiedMember ? PlanTaskStatus.SkillGap : PlanTaskStatus.Unassigned;
    }
}
