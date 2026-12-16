namespace PlanForge.Agents.Abstractions.SwapSuggestions;

/// <summary>The result of one suggestion turn.</summary>
/// <param name="Outcome">Whether the turn completed, and if not, why.</param>
/// <param name="Suggestions">
/// The cleaned suggestions, at most <see cref="SwapSuggestionLimits.MaxSuggestions"/>. Empty when the outcome is not
/// <see cref="SwapSuggestionOutcome.Completed"/>, and also when every proposal was dropped.
/// </param>
public sealed record SwapSuggestions(SwapSuggestionOutcome Outcome, IReadOnlyList<SuggestedSwap> Suggestions);
