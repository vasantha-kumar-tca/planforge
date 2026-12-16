using PlanForge.Agents.Abstractions.Allocation;
using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Repositories.ResourcePool;
using PlanForge.Application.Contracts.Repositories.SkillAliases;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Models.Planning;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.ResourcePool;
using PlanForge.Domain.SkillAliases;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// Turns a stored plan version into its response. Member names are looked up now, not stored, so a renamed member
/// shows the new name and a deleted one shows none. Every figure comes from the stored allocation; nothing is
/// recomputed here except the display percentage. The tree, the charts and the matched count follow the filter;
/// the tasks, members, totals, filter options, commentary and risks always cover the whole plan. The tree and its roll-ups come from <see cref="PlanBreakdownBuilder"/>.
/// </summary>
public sealed class PlanVersionPresenter(
    ITeamMemberRepository members,
    ISkillAliasGroupRepository aliases,
    IPlanVersionRepository plans,
    IPlanningRunRepository runs,
    PlanRiskFinder riskFinder)
{
    public async Task<PlanVersionResponse> ViewAsync(StoredPlanVersion stored, PlanBreakdownFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(filter);

        PlanVersion version = stored.Version;
        PlanContent content = stored.Content;
        IReadOnlyList<TeamMember> team = await members.ListAsync(cancellationToken);
        Dictionary<Guid, string> names = PlanMemberNameBuilder.Build(team, content);

        IReadOnlyList<SkillAliasGroup> groups = await aliases.ListAsync(cancellationToken);

        Dictionary<string, TaskPin> pins = content.Pins.ToDictionary(pin => pin.TaskId);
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
            version.PinChanges is null ? null : [.. version.PinChanges.Select(change => ViewPinChange(change, names))],
            version.AppliedSuggestionId,
            await IsCurrentAsync(version, cancellationToken),
            version.Origin,
            version.RestoredFrom?.Number,
            new AllocationPolicyResponse(content.Policy.CapacityCeiling, content.Policy.MinimumSplitHours, content.Policy.MaxTaskHours),
            [.. classified.Select(task => ViewTask(task, stories[task.Task.StoryId].EpicId, pins.GetValueOrDefault(task.Task.TaskId), names))],
            [.. content.Pool.Members.Select(member => ViewMember(member, content.Allocation, names))],
            Totals(content, classified),
            PlanBreakdownBuilder.Build(content, classified, filter, names),
            ViewFilter(filter, inScope.Count),
            PlanFilterOptionsBuilder.Build(content, classified, names),
            PlanChartsBuilder.Build(content, inScope, names),
            PlanCommentaryBuilder.Build(version.Id.Value, stored.Commentary, content, groups, names),
            ViewRisks(stored, names),
            [.. content.Placeholders.Select(placeholder => ViewPlaceholder(placeholder, content))],
            (await ScopeOfAsync(version, cancellationToken)).ToResponse());
    }

    // The scope is the run's snapshot, so a later team change or rename does not show here (ADR 0060).
    private async Task<PlanningScope> ScopeOfAsync(PlanVersion version, CancellationToken cancellationToken)
    {
        var scopes = await runs.FindScopesAsync([version.RunId], cancellationToken);
        return scopes.GetValueOrDefault(version.RunId) ?? PlanningScope.EntirePool;
    }

    // The current version is the latest one, so no version has a higher number than it.
    private async Task<bool> IsCurrentAsync(PlanVersion version, CancellationToken cancellationToken) =>
        await plans.NextNumberAsync(version.ProjectId, cancellationToken) == version.Number + 1;

    /// <summary>The commentary of a version alone, for the request that writes it; never filtered.</summary>
    public async Task<PlanCommentaryResponse> ViewCommentaryAsync(StoredPlanVersion stored, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);

        IReadOnlyList<TeamMember> team = await members.ListAsync(cancellationToken);
        IReadOnlyList<SkillAliasGroup> groups = await aliases.ListAsync(cancellationToken);
        return PlanCommentaryBuilder.Build(
            stored.Version.Id.Value, stored.Commentary, stored.Content, groups, PlanMemberNameBuilder.Build(team, stored.Content));
    }

    /// <summary>The risks of a version alone, for the request that writes the review; never filtered.</summary>
    public async Task<PlanRisksResponse> ViewRisksAsync(StoredPlanVersion stored, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stored);

        IReadOnlyList<TeamMember> team = await members.ListAsync(cancellationToken);
        return ViewRisks(stored, PlanMemberNameBuilder.Build(team, stored.Content));
    }

    private PlanRisksResponse ViewRisks(StoredPlanVersion stored, Dictionary<Guid, string> names) =>
        PlanRisksBuilder.Build(
            stored.Version.Id.Value,
            stored.Content,
            riskFinder.PolicyOf(stored.Content),
            riskFinder.Find(stored.Content),
            stored.RiskReview,
            names);

    // A version is always based on the one just before it, so its number says which one that is.
    private static int? BasedOnNumber(PlanVersion version) => version.BasedOnVersionId is null ? null : version.Number - 1;

    private static PlanTaskResponse ViewTask(ClassifiedTask classified, string epicId, TaskPin? pin, Dictionary<Guid, string> names)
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
            classified.Status.ToString(),
            pin?.MemberId.Value,
            pin is null ? null : NameOf(pin.MemberId, names));
    }

    private static PlanPlaceholderResponse ViewPlaceholder(PlanPlaceholder placeholder, PlanContent content)
    {
        MemberAvailability member = content.Pool.Members.First(candidate => candidate.MemberId == placeholder.MemberId);

        return new PlanPlaceholderResponse(
            placeholder.MemberId.Value,
            placeholder.Label,
            member.WeeklyCapacity,
            PlaceholderSkillNames.Of(member, content));
    }

    private static PinChangeResponse ViewPinChange(PinChange change, Dictionary<Guid, string> names) =>
        new(
            change.TaskId,
            change.FromMemberId,
            PlanMemberNames.Of(change.FromMemberId, names),
            change.ToMemberId,
            PlanMemberNames.Of(change.ToMemberId, names));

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
        PlanMemberNames.Of(member.Value, names);
}
