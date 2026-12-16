namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>The result of <see cref="IDeckGenerator.GenerateAsync"/>.</summary>
/// <param name="Outcome">How the request ended.</param>
/// <param name="Content">The .pptx file. Set only when <paramref name="Outcome"/> is <see cref="DeckOutcome.Created"/>.</param>
/// <param name="NarrativeSource">Whether the agent or the fixed wording supplied the prose.</param>
/// <param name="FallbackReason">Why the fixed wording was used; <see cref="DeckFallbackReason.None"/> when the agent wrote the prose.</param>
public sealed record DeckResult(DeckOutcome Outcome, byte[]? Content, DeckNarrativeSource NarrativeSource, DeckFallbackReason FallbackReason);
