using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions.Presentation;
using ReqMapper.Agents.Presentation.Narrative;
using ReqMapper.Agents.Presentation.Planning;
using ReqMapper.Agents.Presentation.Rendering;

namespace ReqMapper.Agents.Presentation;

/// <summary>
/// The add-on's <see cref="IDeckGenerator"/> (Facade): plans the slides in C#, asks the agent for the prose, keeps the prose only if
/// <see cref="DeckNarrativeVerifier"/> accepts it, and renders. Whatever happens to the model, a deck is produced.
/// </summary>
internal sealed partial class DeckGenerator(
    PresentationChatClientResolver resolver,
    ILogger<DeckGenerator> logger) : IDeckGenerator
{
    /// <inheritdoc />
    public async Task<DeckResult> GenerateAsync(DeckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        DeckOutline outline = DeckPlanner.Plan(request);
        (DeckNarrative? written, DeckFallbackReason reason) = await TryWriteAsync(request, outline, cancellationToken);
        DeckNarrative narrative = written is null ? FallbackNarrative.For(request, outline) : WithFixedTextForMissingSections(written, request, outline);
        byte[] content = PptxDeckRenderer.Render(request, outline, narrative);

        return new DeckResult(
            DeckOutcome.Created,
            content,
            written is null ? DeckNarrativeSource.Fallback : DeckNarrativeSource.Agent,
            reason);
    }

    private async Task<(DeckNarrative? Narrative, DeckFallbackReason Reason)> TryWriteAsync(DeckRequest request, DeckOutline outline, CancellationToken cancellationToken)
    {
        IChatClient? client = resolver.Resolve();
        if (client is null)
        {
            return (null, DeckFallbackReason.LlmNotConfigured);
        }

        DeckNarrative? proposed;
        try
        {
            proposed = await PresentationAgent.WriteAsync(client, request, outline, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);

            return (null, DeckFallbackReason.LlmUnavailable);
        }

        if (proposed is null)
        {
            return (null, DeckFallbackReason.InvalidModelResponse);
        }

        string? problem = FindProblem(proposed, request, outline);
        if (problem is not null)
        {
            LogNarrativeRejected(problem);

            return (null, DeckFallbackReason.FiguresRejected);
        }

        return (proposed, DeckFallbackReason.None);
    }

    // Nothing the model sent may fail the export. A verifier that throws on an odd answer is a rejected answer, and it is logged.
    private string? FindProblem(DeckNarrative proposed, DeckRequest request, DeckOutline outline)
    {
        try
        {
            return DeckNarrativeVerifier.FindProblem(proposed, request, outline);
        }
        catch (Exception exception) when (IsVerifierFailure(exception))
        {
            LogVerifierFailed(exception);

            return "The narrative could not be checked.";
        }
    }

    // A regex timeout on a hostile or huge answer counts too: it is a TimeoutException, not one of the argument-style failures.
    internal static bool IsVerifierFailure(Exception exception) =>
        exception is InvalidOperationException or NullReferenceException or ArgumentException or RegexMatchTimeoutException;

    // A section the model left out still gets its fixed text, so every slide that has a text slot shows one.
    private static DeckNarrative WithFixedTextForMissingSections(DeckNarrative narrative, DeckRequest request, DeckOutline outline) =>
        narrative with
        {
            Sections =
            [
                .. narrative.Sections,
                .. outline.Sections
                    .Where(section => narrative.Sections.All(text => text.Section != section))
                    .Select(section => new DeckSectionText(section, FallbackNarrative.TextFor(section, request))),
            ],
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for the deck narrative failed; the deck uses fixed wording.")]
    private partial void LogModelFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The deck narrative could not be checked; the deck uses fixed wording.")]
    private partial void LogVerifierFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "The deck narrative was rejected ({Problem}); the deck uses fixed wording.")]
    private partial void LogNarrativeRejected(string problem);
}
