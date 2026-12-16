namespace PlanForge.Agents.Abstractions.BlueprintDiscussion;

/// <summary>The result of one discussion turn.</summary>
/// <param name="Outcome">Whether the turn completed, and if not, why.</param>
/// <param name="Answer">The advisor's plain-text answer; empty unless the outcome is <see cref="BlueprintAdviceOutcome.Completed"/>.</param>
/// <param name="Changes">The cleaned changes, at most <see cref="BlueprintAdviceLimits.MaxChanges"/>; may be empty.</param>
/// <param name="MandatedLayersLeftOut">The mandated layers the advisor proposed to change and C# dropped, once each.</param>
public sealed record BlueprintAdvice(
    BlueprintAdviceOutcome Outcome,
    string Answer,
    IReadOnlyList<ProposedBlueprintChange> Changes,
    IReadOnlyList<string> MandatedLayersLeftOut);
