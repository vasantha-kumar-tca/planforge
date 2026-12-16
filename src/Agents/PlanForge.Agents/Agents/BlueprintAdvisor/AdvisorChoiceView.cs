namespace PlanForge.Agents.Agents.BlueprintAdvisor;

/// <summary>One layer as the prompt's <c>&lt;blueprint&gt;</c> block carries it. C# facts only; no holder counts.</summary>
/// <param name="Layer">The layer.</param>
/// <param name="Technology">The proposed technology.</param>
/// <param name="SkillName">The skill it needs.</param>
/// <param name="Origin">Why it was proposed, as the origin tag's name.</param>
/// <param name="PotentialGap">Whether no pool member holds the skill.</param>
/// <param name="Rationale">The reason the blueprint gave.</param>
/// <param name="EvidenceQuotes">Up to the configured number of verified document quotes.</param>
/// <param name="PendingSwap">The reviewer's pending swap, or <see langword="null"/>.</param>
internal sealed record AdvisorChoiceView(
    string Layer,
    string Technology,
    string SkillName,
    string Origin,
    bool PotentialGap,
    string Rationale,
    IReadOnlyList<string> EvidenceQuotes,
    AdvisorPendingView? PendingSwap);

/// <summary>A pending swap as the prompt carries it.</summary>
/// <param name="Technology">The technology the reviewer picked.</param>
/// <param name="SkillName">The skill it needs.</param>
internal sealed record AdvisorPendingView(string Technology, string SkillName);
