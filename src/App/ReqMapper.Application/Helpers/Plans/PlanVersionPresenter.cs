using ReqMapper.Agents.Abstractions.Matching;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.ResourcePool;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Application.Helpers.Plans;

/// <summary>
/// Turns a stored plan version into its response. Member names are looked up now, not stored, so a renamed member
/// shows the new name and a deleted one shows none. Every figure comes from the stored allocation; nothing is
/// recomputed here except the display percentage.
/// </summary>
public sealed class PlanVersionPresenter(ITeamMemberRepository members)
{
    private const decimal Hundred = 100m;
    private const int PercentDecimals = 1;

    public async Task<PlanVersionResponse> ViewAsync(StoredPlanVersion stored, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);

        PlanVersion version = stored.Version;
        PlanContent content = stored.Content;
        IReadOnlyList<TeamMember> team = await members.ListAsync(cancellationToken);
        Dictionary<Guid, string> names = team.ToDictionary(member => member.Id.Value, member => member.Name);

        List<PlanTaskResponse> tasks = [.. content.Tasks.Select(task => ViewTask(task, content.Allocation, names))];

        return new PlanVersionResponse(
            version.Id.Value,
            version.Number,
            version.RunId.Value,
            version.CreatedAt,
            content.ProjectWeeks,
            version.BasedOnVersionId?.Value,
            BasedOnNumber(version),
            version.EstimateChange is null
                ? null
                : new EstimateChangeResponse(version.EstimateChange.TaskId, version.EstimateChange.FromHours, version.EstimateChange.ToHours),
            new AllocationPolicyResponse(content.Policy.CapacityCeiling, content.Policy.MinimumSplitHours, content.Policy.MaxTaskHours),
            tasks,
            [.. content.Pool.Members.Select(member => ViewMember(member, content.Allocation, names))],
            Totals(tasks));
    }

    // A version is always based on the one just before it, so its number says which one that is.
    private static int? BasedOnNumber(PlanVersion version) => version.BasedOnVersionId is null ? null : version.Number - 1;

    private static PlanTaskResponse ViewTask(PlanTask task, AllocationResult allocation, Dictionary<Guid, string> names) => new(
        task.TaskId,
        task.Title,
        task.Layer,
        task.SkillName,
        task.MinimumProficiency,
        task.EstimatedHours,
        task.DependsOn,
        [.. allocation.Assignments
            .Where(assignment => assignment.TaskId == task.TaskId)
            .Select(assignment => new TaskAssignmentResponse(
                assignment.MemberId.Value, NameOf(assignment.MemberId, names), assignment.Hours))],
        allocation.Unassigned.FirstOrDefault(unassigned => unassigned.TaskId == task.TaskId)?.Reason.ToString());

    private static MemberUtilisationResponse ViewMember(MemberAvailability member, AllocationResult allocation, Dictionary<Guid, string> names)
    {
        MemberLoad? load = allocation.Loads.FirstOrDefault(candidate => candidate.MemberId == member.MemberId);
        decimal available = load?.AvailableHours ?? 0m;
        decimal assigned = load?.AssignedHours ?? 0m;

        return new MemberUtilisationResponse(
            member.MemberId.Value,
            NameOf(member.MemberId, names),
            member.WeeklyCapacity,
            member.LeaveHours,
            available,
            assigned,
            available > 0m ? Math.Round(assigned / available * Hundred, PercentDecimals) : null);
    }

    private static PlanTotalsResponse Totals(IReadOnlyList<PlanTaskResponse> tasks)
    {
        List<PlanTaskResponse> unassigned = [.. tasks.Where(task => task.Assignments.Count == 0)];
        decimal estimated = tasks.Sum(task => task.EstimatedHours);
        decimal unassignedHours = unassigned.Sum(task => task.EstimatedHours);

        return new PlanTotalsResponse(estimated, estimated - unassignedHours, unassignedHours, unassigned.Count);
    }

    private static string? NameOf(Agents.Abstractions.Matching.MemberId member, Dictionary<Guid, string> names) =>
        names.TryGetValue(member.Value, out string? name) ? name : null;
}
