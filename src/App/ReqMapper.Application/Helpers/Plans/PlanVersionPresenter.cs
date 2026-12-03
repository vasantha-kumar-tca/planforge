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
/// recomputed here except the display percentage. The tree, the charts and the matched count follow the filter;
/// the tasks, members, totals and filter options always cover the whole plan. The tree and its roll-ups come from <see cref="PlanBreakdownBuilder"/>.
/// </summary>
public sealed class PlanVersionPresenter(ITeamMemberRepository members)
{
    public async Task<PlanVersionResponse> ViewAsync(StoredPlanVersion stored, PlanBreakdownFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(filter);

        PlanVersion version = stored.Version;
        PlanContent content = stored.Content;
        IReadOnlyList<TeamMember> team = await members.ListAsync(cancellationToken);
        Dictionary<Guid, string> names = team.ToDictionary(member => member.Id.Value, member => member.Name);

        Dictionary<string, PlanStory> stories = content.Stories.ToDictionary(story => story.StoryId);
        List<ClassifiedTask> classified = [.. content.Tasks.Select(task => TaskStatusClassifier.Classify(task, content.Allocation))];
        List<ClassifiedTask> inScope = PlanTaskMatcher.InScope(content, classified, filter);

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
            [.. classified.Select(task => ViewTask(task, stories[task.Task.StoryId].EpicId, names))],
            [.. content.Pool.Members.Select(member => ViewMember(member, content.Allocation, names))],
            Totals(content, classified),
            PlanBreakdownBuilder.Build(content, classified, filter, names),
            ViewFilter(filter, inScope.Count),
            PlanFilterOptionsBuilder.Build(content, classified, names),
            PlanChartsBuilder.Build(content, inScope, names));
    }

    // A version is always based on the one just before it, so its number says which one that is.
    private static int? BasedOnNumber(PlanVersion version) => version.BasedOnVersionId is null ? null : version.Number - 1;

    private static PlanTaskResponse ViewTask(ClassifiedTask classified, string epicId, Dictionary<Guid, string> names)
    {
        PlanTask task = classified.Task;

        return new PlanTaskResponse(
            task.TaskId,
            task.Title,
            task.Layer,
            task.SkillName,
            task.MinimumProficiency,
            task.EstimatedHours,
            task.DependsOn,
            [.. classified.Assignments.Select(assignment => new TaskAssignmentResponse(
                assignment.MemberId.Value, NameOf(assignment.MemberId, names), assignment.Hours))],
            classified.UnassignedReason?.ToString(),
            task.StoryId,
            epicId,
            classified.Status.ToString());
    }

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
            UtilisationPercentage.Of(assigned, available));
    }

    private static PlanFilterResponse ViewFilter(PlanBreakdownFilter filter, int matchedTaskCount) =>
        new(filter.Text, filter.Assignee, filter.Layer, filter.Status?.ToString(), matchedTaskCount);

    private static PlanTotalsResponse Totals(PlanContent content, IReadOnlyList<ClassifiedTask> classified)
    {
        PlanRollupResponse all = PlanRollupCalculator.Rollup(classified);

        return new PlanTotalsResponse(
            content.Epics.Count,
            content.Stories.Count,
            all.TaskCount,
            all.EstimatedHours,
            all.AssignedHours,
            all.UnassignedHours,
            all.SkillGapHours,
            all.UnassignedTaskCount,
            all.SkillGapTaskCount);
    }

    private static string? NameOf(Agents.Abstractions.Matching.MemberId member, Dictionary<Guid, string> names) =>
        names.TryGetValue(member.Value, out string? name) ? name : null;
}
