using PlanForge.Agents.Abstractions.Matching;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.GapRiskReviewer;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Risk;

/// <summary>
/// Checks the Gap and Risk Reviewer's narratives against the findings C# computed (ADR 0014, ADR 0042). A narrative survives
/// only if it names a known finding, its text passes <see cref="ReviewTextRule"/>, and its recommendation is one C# allows:
/// Hire or Upskill, with a member, for an unassignable task that is not pin-caused and only from that task's candidate list;
/// nothing for every other finding. The first surviving narrative per finding is kept. The model never changes a finding;
/// this class only drops what contradicts one.
/// </summary>
internal static class RiskReviewVerifier
{
    private const string HireText = "Hire";
    private const string UpskillText = "Upskill";

    /// <summary>The narratives that pass, in the order the model wrote them.</summary>
    /// <param name="proposed">What the model wrote.</param>
    /// <param name="request">The findings and the plan the narratives must fit.</param>
    /// <param name="maxReferencesPerNarrative">The most cited pages one narrative keeps; from <c>ExternalToolLimitsOptions.MaxReferencesPerNarrative</c>.</param>
    /// <param name="externalCalls">The external tool calls of the step that wrote <paramref name="proposed"/>; a cited page is kept only if one of them returned it. <see langword="null"/> for none.</param>
    public static IReadOnlyList<RiskNarrative> Verify(
        IReadOnlyList<ProposedNarrative> proposed, RiskReviewRequest request, int maxReferencesPerNarrative, IReadOnlyList<ExternalToolCallRecord>? externalCalls = null)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(request);

        externalCalls ??= [];
        Dictionary<string, UnassignableTaskFinding> unassignable = request.Findings.Unassignable.ToDictionary(finding => finding.FindingId, StringComparer.Ordinal);
        HashSet<string> findingIds = AllFindingIds(request.Findings);
        HashSet<string> knownIds = KnownIds(request, findingIds);
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<RiskNarrative> kept = [];

        foreach (ProposedNarrative narrative in proposed)
        {
            if (findingIds.Contains(narrative.FindingId)
                && !seen.Contains(narrative.FindingId)
                && ReviewTextRule.IsAcceptable(narrative.Text, knownIds)
                && TryReadRecommendation(narrative, unassignable.GetValueOrDefault(narrative.FindingId), out RecommendationKind? kind, out MemberId? member))
            {
                seen.Add(narrative.FindingId);
                kept.Add(new RiskNarrative(narrative.FindingId, narrative.Text, kind, member)
                {
                    ExternalReferences = ExternalReferenceVerifier.Verify(narrative.ExternalReferences, externalCalls, maxReferencesPerNarrative),
                });
            }
        }

        return kept;
    }

    private static bool TryReadRecommendation(
        ProposedNarrative narrative, UnassignableTaskFinding? unassignable, out RecommendationKind? kind, out MemberId? member)
    {
        kind = null;
        member = null;

        if (unassignable is null || IsPinCaused(unassignable.Reason))
        {
            return narrative.Recommendation is null && narrative.MemberId is null;
        }

        if (string.Equals(narrative.Recommendation, HireText, StringComparison.OrdinalIgnoreCase) && narrative.MemberId is null)
        {
            kind = RecommendationKind.Hire;
            return true;
        }

        if (string.Equals(narrative.Recommendation, UpskillText, StringComparison.OrdinalIgnoreCase)
            && TryReadCandidate(narrative.MemberId, unassignable, out MemberId candidate))
        {
            kind = RecommendationKind.Upskill;
            member = candidate;
            return true;
        }

        return false;
    }

    private static bool TryReadCandidate(string? text, UnassignableTaskFinding finding, out MemberId candidate)
    {
        candidate = default;
        if (!Guid.TryParse(text, out Guid guid))
        {
            return false;
        }

        candidate = new MemberId(guid);
        MemberId chosen = candidate;

        return finding.UpskillCandidates.Any(c => c.MemberId == chosen);
    }

    private static bool IsPinCaused(UnassignedReason reason) =>
        reason is UnassignedReason.PinnedMemberNotQualified or UnassignedReason.PinnedMemberOverCapacity;

    private static HashSet<string> AllFindingIds(RiskFindings findings) =>
    [
        .. findings.Unassignable.Select(finding => finding.FindingId),
        .. findings.Overloaded.Select(finding => finding.FindingId),
        .. findings.BusFactor.Select(finding => finding.FindingId),
        .. findings.Bottlenecks.Select(finding => finding.FindingId),
    ];

    /// <summary>The ids a text may mention: tasks, stories, epics, findings and the upskill candidates.</summary>
    private static HashSet<string> KnownIds(RiskReviewRequest request, HashSet<string> findingIds) =>
    [
        .. request.Input.Tasks.Select(task => task.TaskId),
        .. request.Stories.Select(story => story.StoryId),
        .. request.Epics.Select(epic => epic.EpicId),
        .. findingIds,
        .. request.Findings.Unassignable.SelectMany(finding => finding.UpskillCandidates).Select(candidate => candidate.MemberId.Value.ToString("D")),
    ];
}
