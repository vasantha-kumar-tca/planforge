using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Models.Planning;
using PlanForge.Application.Models.Plans;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// Turns the findings of a plan version and its stored review into the risks response. Nothing is decided here: the
/// findings come from the analyzer and the review was verified before it was stored. Names are looked up now, so a
/// deleted member shows no name. A narrative that does not fit the finding
/// with its ID (another kind, or an Upskill naming someone who is not that finding's candidate) is simply not shown.
/// </summary>
public static class PlanRisksBuilder
{
    public static PlanRisksResponse Build(
        Guid versionId,
        PlanContent content,
        RiskPolicy policy,
        RiskFindings findings,
        RiskReview? review,
        IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(names);

        Dictionary<string, PlanTask> tasks = content.Tasks.ToDictionary(task => task.TaskId);
        Dictionary<string, RiskNarrative> narratives = MatchingNarratives(review, findings);
        bool ready = review is not null || findings.IsEmpty;

        List<UnassignableRiskResponse> unassignable = [.. findings.Unassignable.Select(finding => ViewUnassignable(finding, tasks, narratives, names))];
        List<OverloadedRiskResponse> overloaded = [.. findings.Overloaded.Select(finding => ViewOverloaded(finding, narratives, names))];
        List<BusFactorRiskResponse> busFactor = [.. findings.BusFactor.Select(finding => ViewBusFactor(finding, tasks, narratives, names))];
        List<BottleneckRiskResponse> bottlenecks = [.. findings.Bottlenecks.Select(finding => ViewBottleneck(finding, tasks, narratives, names))];

        List<IReadOnlyList<ExternalReferenceResponse>> shown =
        [
            .. unassignable.Select(risk => risk.References),
            .. overloaded.Select(risk => risk.References),
            .. busFactor.Select(risk => risk.References),
            .. bottlenecks.Select(risk => risk.References),
        ];
        IReadOnlyList<ExternalReferenceResponse> citedPages = shown.Distinct();

        return new PlanRisksResponse(
            versionId,
            (ready ? PlanRisksStatus.Ready : PlanRisksStatus.NotRequested).ToString(),
            new RiskPolicyResponse(policy.OverloadThresholdPercent, policy.BottleneckMinimumDependants),
            new RiskSummaryResponse(findings.Unassignable.Count, findings.Overloaded.Count, findings.BusFactor.Count, findings.Bottlenecks.Count),
            unassignable,
            overloaded,
            busFactor,
            bottlenecks,
            review?.ExternalTools.ToResponse(),
            citedPages);
    }

    // Findings are worked out again on every read, so a stored narrative can meet a finding that is not the one it
    // explained (a version stored before the thresholds were frozen). A narrative is kept only when it fits its finding.
    private static Dictionary<string, RiskNarrative> MatchingNarratives(RiskReview? review, RiskFindings findings)
    {
        Dictionary<string, UnassignableTaskFinding> unassignable = findings.Unassignable.ToDictionary(finding => finding.FindingId);
        HashSet<string> others =
        [
            .. findings.Overloaded.Select(finding => finding.FindingId),
            .. findings.BusFactor.Select(finding => finding.FindingId),
            .. findings.Bottlenecks.Select(finding => finding.FindingId),
        ];

        Dictionary<string, RiskNarrative> matching = [];
        foreach (RiskNarrative narrative in review?.Narratives ?? [])
        {
            bool fits = unassignable.TryGetValue(narrative.FindingId, out UnassignableTaskFinding? task)
                ? FitsUnassignable(narrative, task)
                : others.Contains(narrative.FindingId) && narrative.Recommendation is null && narrative.UpskillMemberId is null;
            if (fits)
            {
                matching.TryAdd(narrative.FindingId, narrative);
            }
        }

        return matching;
    }

    // The verifier gives every task that is not pin-caused a Hire or an Upskill, and a pin-caused one none.
    private static bool FitsUnassignable(RiskNarrative narrative, UnassignableTaskFinding finding)
    {
        if (finding.Reason is UnassignedReason.PinnedMemberNotQualified or UnassignedReason.PinnedMemberOverCapacity)
        {
            return narrative.Recommendation is null && narrative.UpskillMemberId is null;
        }

        return narrative.Recommendation switch
        {
            RecommendationKind.Hire => narrative.UpskillMemberId is null,
            RecommendationKind.Upskill => narrative.UpskillMemberId is { } memberId
                && finding.UpskillCandidates.Any(candidate => candidate.MemberId == memberId),
            _ => false,
        };
    }

    private static UnassignableRiskResponse ViewUnassignable(
        UnassignableTaskFinding finding,
        Dictionary<string, PlanTask> tasks,
        Dictionary<string, RiskNarrative> narratives,
        IReadOnlyDictionary<Guid, string> names)
    {
        PlanTask task = tasks[finding.TaskId];
        narratives.TryGetValue(finding.FindingId, out RiskNarrative? narrative);

        return new UnassignableRiskResponse(
            finding.FindingId,
            task.TaskId,
            task.Title,
            task.SkillName,
            task.MinimumProficiency,
            finding.Reason.ToString(),
            narrative?.Recommendation?.ToString(),
            NearestMember(finding, narrative, names),
            narrative?.Text,
            ReferencesOf(narrative));
    }

    // Only an Upskill names a person, and only one C# listed as a candidate; the join gives their level and free hours.
    private static NearestMemberResponse? NearestMember(
        UnassignableTaskFinding finding, RiskNarrative? narrative, IReadOnlyDictionary<Guid, string> names)
    {
        if (narrative is not { Recommendation: RecommendationKind.Upskill, UpskillMemberId: { } memberId })
        {
            return null;
        }

        UpskillCandidate? candidate = finding.UpskillCandidates.FirstOrDefault(option => option.MemberId == memberId);

        return candidate is null
            ? null
            : new NearestMemberResponse(memberId.Value, PlanMemberNames.Of(memberId.Value, names), candidate.CurrentProficiency, candidate.FreeHours);
    }

    private static OverloadedRiskResponse ViewOverloaded(
        OverloadFinding finding, Dictionary<string, RiskNarrative> narratives, IReadOnlyDictionary<Guid, string> names) =>
        new(
            finding.FindingId,
            finding.MemberId.Value,
            PlanMemberNames.Of(finding.MemberId.Value, names),
            finding.AssignedHours,
            finding.AvailableHours,
            UtilisationPercentage.Of(finding.AssignedHours, finding.AvailableHours),
            TextOf(narratives, finding.FindingId),
            ReferencesOf(narratives, finding.FindingId));

    private static BusFactorRiskResponse ViewBusFactor(
        BusFactorFinding finding,
        Dictionary<string, PlanTask> tasks,
        Dictionary<string, RiskNarrative> narratives,
        IReadOnlyDictionary<Guid, string> names) =>
        new(
            finding.FindingId,
            tasks[finding.TaskIds[0]].SkillName,
            finding.MemberId.Value,
            PlanMemberNames.Of(finding.MemberId.Value, names),
            [.. finding.TaskIds.Select(taskId => new RiskTaskResponse(taskId, tasks[taskId].Title))],
            TextOf(narratives, finding.FindingId),
            ReferencesOf(narratives, finding.FindingId));

    private static BottleneckRiskResponse ViewBottleneck(
        BottleneckFinding finding,
        Dictionary<string, PlanTask> tasks,
        Dictionary<string, RiskNarrative> narratives,
        IReadOnlyDictionary<Guid, string> names) =>
        new(
            finding.FindingId,
            finding.TaskId,
            tasks[finding.TaskId].Title,
            finding.DependantTaskIds.Count,
            finding.DependantTaskIds,
            finding.Cause.ToString(),
            [.. finding.MemberIds.Select(memberId => new RiskMemberResponse(memberId.Value, PlanMemberNames.Of(memberId.Value, names)))],
            TextOf(narratives, finding.FindingId),
            ReferencesOf(narratives, finding.FindingId));

    private static IReadOnlyList<ExternalReferenceResponse> ReferencesOf(RiskNarrative? narrative) =>
        narrative?.ExternalReferences.ToResponses() ?? [];

    private static IReadOnlyList<ExternalReferenceResponse> ReferencesOf(Dictionary<string, RiskNarrative> narratives, string findingId) =>
        ReferencesOf(narratives.GetValueOrDefault(findingId));

    private static string? TextOf(Dictionary<string, RiskNarrative> narratives, string findingId) =>
        narratives.TryGetValue(findingId, out RiskNarrative? narrative) ? narrative.Text : null;
}
