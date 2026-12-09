using ReqMapper.Agents.Abstractions.Presentation;

namespace ReqMapper.Infrastructure.Agents.Presentation;

/// <summary>
/// Null Object for <see cref="IDeckGenerator"/>: answers for it when the deck add-on is not registered, so the export use case
/// reports "not available" instead of failing to resolve its dependencies.
/// </summary>
internal sealed class DeckExportNotInstalled : IDeckGenerator
{
    public Task<DeckResult> GenerateAsync(DeckRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(new DeckResult(DeckOutcome.NotInstalled, null, DeckNarrativeSource.Fallback, DeckFallbackReason.None));
}
