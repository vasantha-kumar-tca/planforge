using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Abstractions.BlueprintDiscussion;

/// <summary>One layer of the blueprint under discussion.</summary>
/// <param name="Layer">The layer, for example "Hosting".</param>
/// <param name="Technology">The proposed technology.</param>
/// <param name="SkillName">The skill it needs.</param>
/// <param name="Origin">Why it was proposed; a <see cref="OriginTag.Mandated"/> layer is never changed here.</param>
/// <param name="PotentialGap">Whether no pool member holds the skill.</param>
/// <param name="Rationale">The one-line reason the blueprint gave.</param>
/// <param name="EvidenceQuotes">The verified document passages behind the choice; empty for a choice the user made.</param>
/// <param name="PendingSwap">The reviewer's pending swap for this layer, or <see langword="null"/>.</param>
public sealed record DiscussedChoice(
    string Layer,
    string Technology,
    string SkillName,
    OriginTag Origin,
    bool PotentialGap,
    string Rationale,
    IReadOnlyList<string> EvidenceQuotes,
    PendingChoice? PendingSwap);
