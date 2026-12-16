namespace PlanForge.Agents.Abstractions.Presentation;

/// <summary>
/// Turns a plan version into a PowerPoint deck (Facade, ADR 0023). C# chooses every slide and writes every figure; the
/// Presentation agent only writes short prose, and when it fails the deck uses fixed wording (ADR 0014, ADR 0051).
/// </summary>
public interface IDeckGenerator
{
    /// <summary>Builds the deck for <paramref name="request"/>.</summary>
    /// <param name="request">The plan version, already computed by the host. Nothing in it is recomputed.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The deck and whether its narrative came from the agent. A missing or failing model is reported through
    /// <see cref="DeckResult.FallbackReason"/>, never thrown. Only the caller's own cancellation propagates.
    /// </returns>
    Task<DeckResult> GenerateAsync(DeckRequest request, CancellationToken cancellationToken);
}
