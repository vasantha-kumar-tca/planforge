using ReqMapper.Agents.Abstractions.BlueprintDiscussion;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Blueprint;

namespace ReqMapper.Agents.Agents.BlueprintAdvisor;

/// <summary>What <see cref="BlueprintAdvicePolicy"/> made of a proposal.</summary>
/// <param name="Advice">The cleaned advice; <see cref="BlueprintAdviceOutcome.InvalidModelResponse"/> when the answer is unusable.</param>
/// <param name="DroppedCount">How many proposed changes did not pass or did not fit in the limit.</param>
internal sealed record BlueprintAdvicePolicyResult(BlueprintAdvice Advice, int DroppedCount);

/// <summary>
/// The deterministic gate on a model's blueprint discussion (ADR 0014, Policy), in a fixed order: the answer must be
/// non-empty and within its limit; trim every change field; drop a change with an empty or overlong field, an unknown layer,
/// the layer's current technology, or a second change for a layer already changed; drop a change to a mandated layer and
/// name that layer; keep at most the change limit; then count pool holders and derive the origin tag and gap in C#,
/// so the model never states a number or a tag.
/// </summary>
internal static class BlueprintAdvicePolicy
{
    public static BlueprintAdvicePolicyResult Apply(BlueprintAdviceProposal? proposal, IReadOnlyList<DiscussedChoice> choices, PoolSkillIndex pool)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(pool);

        string? answer = proposal?.Answer?.Trim();
        if (proposal is null || string.IsNullOrEmpty(answer) || answer.Length > BlueprintAdviceLimits.MaxAnswerLength)
        {
            return new BlueprintAdvicePolicyResult(Advice(BlueprintAdviceOutcome.InvalidModelResponse, string.Empty, [], []), 0);
        }

        Dictionary<string, DiscussedChoice> byLayer = choices.ToDictionary(choice => choice.Layer, StringComparer.OrdinalIgnoreCase);
        List<(DiscussedChoice Choice, BlueprintAdviceProposalItem Item)> candidates = Candidates(proposal, byLayer);

        string[] leftOut =
        [
            .. candidates.Where(candidate => candidate.Choice.Origin == OriginTag.Mandated)
                .Select(candidate => candidate.Choice.Layer)
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];

        ProposedBlueprintChange[] kept =
        [
            .. candidates.Where(candidate => candidate.Choice.Origin != OriginTag.Mandated)
                .Take(BlueprintAdviceLimits.MaxChanges)
                .Select(candidate => Checked(candidate.Choice, candidate.Item, pool)),
        ];

        return new BlueprintAdvicePolicyResult(
            Advice(BlueprintAdviceOutcome.Completed, answer, kept, leftOut),
            proposal.Changes.Count - kept.Length - leftOut.Length);
    }

    /// <summary>The proposed items that name a known layer, fit their limits, really change the layer and are the first for it.</summary>
    private static List<(DiscussedChoice Choice, BlueprintAdviceProposalItem Item)> Candidates(
        BlueprintAdviceProposal proposal,
        Dictionary<string, DiscussedChoice> byLayer)
    {
        HashSet<string> changedLayers = new(StringComparer.OrdinalIgnoreCase);
        List<(DiscussedChoice, BlueprintAdviceProposalItem)> candidates = [];

        foreach (BlueprintAdviceProposalItem item in proposal.Changes.Select(Trimmed).OfType<BlueprintAdviceProposalItem>())
        {
            if (IsWithinLimits(item)
                && byLayer.TryGetValue(item.Layer, out DiscussedChoice? choice)
                && !string.Equals(item.Technology, CurrentTechnology(choice), StringComparison.OrdinalIgnoreCase)
                && changedLayers.Add(choice.Layer))
            {
                candidates.Add((choice, item));
            }
        }

        return candidates;
    }

    private static ProposedBlueprintChange Checked(DiscussedChoice choice, BlueprintAdviceProposalItem item, PoolSkillIndex pool)
    {
        int holders = pool.CountHolders(pool.KeyOf(item.SkillName));

        return new ProposedBlueprintChange(
            choice.Layer,
            CurrentTechnology(choice),
            item.Technology,
            item.SkillName,
            item.Reason,
            holders,
            OriginTagPolicy.Derive(documentTechnology: null, holders, pool.Strategy),
            OriginTagPolicy.IsPotentialGap(holders));
    }

    private static string CurrentTechnology(DiscussedChoice choice) => choice.PendingSwap?.Technology ?? choice.Technology;

    /// <summary>A null item, or an item with a null field, is unusable and dropped like an empty one.</summary>
    private static BlueprintAdviceProposalItem? Trimmed(BlueprintAdviceProposalItem? item) =>
        item is { Layer: { } layer, Technology: { } technology, SkillName: { } skillName, Reason: { } reason }
            ? new BlueprintAdviceProposalItem(layer.Trim(), technology.Trim(), skillName.Trim(), reason.Trim())
            : null;

    private static bool IsWithinLimits(BlueprintAdviceProposalItem item) =>
        item.Layer.Length > 0
        && item.Technology.Length is > 0 and <= BlueprintAdviceLimits.MaxNameLength
        && item.SkillName.Length is > 0 and <= BlueprintAdviceLimits.MaxNameLength
        && item.Reason.Length is > 0 and <= BlueprintAdviceLimits.MaxReasonLength;

    private static BlueprintAdvice Advice(
        BlueprintAdviceOutcome outcome,
        string answer,
        IReadOnlyList<ProposedBlueprintChange> changes,
        IReadOnlyList<string> leftOut) => new(outcome, answer, changes, leftOut);
}
