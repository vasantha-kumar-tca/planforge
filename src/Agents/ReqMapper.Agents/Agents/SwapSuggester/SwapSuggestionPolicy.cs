using ReqMapper.Agents.Abstractions.SwapSuggestions;
using ReqMapper.Agents.Blueprint;

namespace ReqMapper.Agents.Agents.SwapSuggester;

/// <summary>What <see cref="SwapSuggestionPolicy"/> kept, and how many proposals it dropped.</summary>
/// <param name="Kept">The suggestions that passed, with their pool counts.</param>
/// <param name="DroppedCount">The proposals that did not pass or did not fit in the limit.</param>
internal sealed record SwapPolicyResult(IReadOnlyList<SuggestedSwap> Kept, int DroppedCount);

/// <summary>
/// The deterministic gate on a model's swap proposal (ADR 0014, Policy). It cleans the proposal in a fixed order and
/// counts the pool's holders of each skill, so the model never states a number:
/// trim every field; drop an item with an empty field, a name over the name limit or a reason over the reason limit;
/// drop the current technology; drop duplicate technologies, keeping the first; keep at most the suggestion limit; count holders.
/// </summary>
internal static class SwapSuggestionPolicy
{
    public static SwapPolicyResult Apply(SwapProposal proposal, string currentTechnology, PoolSkillIndex pool)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(currentTechnology);
        ArgumentNullException.ThrowIfNull(pool);

        string current = currentTechnology.Trim();
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase) { current };

        List<SwapProposalItem> kept =
        [
            .. proposal.Suggestions
                .Select(Trimmed)
                .OfType<SwapProposalItem>()
                .Where(IsWithinLimits)
                .Where(item => seen.Add(item.Technology))
                .Take(SwapSuggestionLimits.MaxSuggestions),
        ];

        return new SwapPolicyResult(
            [.. kept.Select(item => new SuggestedSwap(item.Technology, item.SkillName, item.Reason, pool.CountHolders(pool.KeyOf(item.SkillName))))],
            proposal.Suggestions.Count - kept.Count);
    }

    /// <summary>A null item, or an item with a null field, is unusable and dropped like an empty one.</summary>
    private static SwapProposalItem? Trimmed(SwapProposalItem? item) =>
        item is { Technology: { } technology, SkillName: { } skillName, Reason: { } reason }
            ? new SwapProposalItem(technology.Trim(), skillName.Trim(), reason.Trim())
            : null;

    private static bool IsWithinLimits(SwapProposalItem item) =>
        item.Technology.Length is > 0 and <= SwapSuggestionLimits.MaxNameLength
        && item.SkillName.Length is > 0 and <= SwapSuggestionLimits.MaxNameLength
        && item.Reason.Length is > 0 and <= SwapSuggestionLimits.MaxReasonLength;
}
