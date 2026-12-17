using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Agents.GapRiskReviewer;

namespace PlanForge.Agents.Risk;

/// <summary>
/// The library's implementation of <see cref="IRiskReviewer"/> (Facade): asks the <see cref="AgentNames.GapRiskReviewer"/>
/// agent to explain the findings and choose Hire or Upskill, and keeps only what <see cref="RiskReviewVerifier"/> accepts.
/// The model proposes; this code decides. With no findings there is nothing to explain and no model call.
/// </summary>
public sealed partial class RiskReviewer : IRiskReviewer
{
    private readonly AgentChatClientResolver _resolver;
    private readonly GapRiskReviewerStep _step;
    private readonly IOptions<PlanForgeAgentsOptions> _options;
    private readonly ILogger<RiskReviewer> _logger;

    internal RiskReviewer(AgentChatClientResolver resolver, GapRiskReviewerStep step, IOptions<PlanForgeAgentsOptions> options, ILogger<RiskReviewer> logger)
    {
        _resolver = resolver;
        _step = step;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A model failure, including an endpoint timeout (a <see cref="TaskCanceledException"/> the caller did not ask for),
    /// is <see cref="RiskReviewOutcome.LlmUnavailable"/>. Only the caller's own cancellation propagates.
    /// </remarks>
    public async Task<RiskReviewResult> ReviewAsync(RiskReviewRequest request, IAgentTextSink? textSink, IExternalToolCallSink? callSink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Findings.IsEmpty)
        {
            return new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview([]));
        }

        IChatClient? client = _resolver.Resolve(AgentNames.GapRiskReviewer);
        if (client is null)
        {
            return Failed(RiskReviewOutcome.LlmNotConfigured);
        }

        AgentStepResult<RiskReviewProposal> result;
        try
        {
            result = await _step.ReviewAsync(client, request, textSink, callSink, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogModelFailed(exception);
            return Failed(RiskReviewOutcome.LlmUnavailable);
        }

        RiskReviewResult reviewed = result.Output is { } proposal ? Verify(proposal, request, result) : Failed(RiskReviewOutcome.InvalidModelResponse);
        return reviewed with { ExternalToolsUnavailable = result.ExternalToolsUnavailable };
    }

    private RiskReviewResult Verify(RiskReviewProposal proposal, RiskReviewRequest request, AgentStepResult<RiskReviewProposal> step)
    {
        IReadOnlyList<RiskNarrative> narratives = RiskReviewVerifier.Verify(proposal.Narratives, request, _options.Value.ExternalTools.MaxReferencesPerNarrative, step.ExternalCalls);
        if (narratives.Count < proposal.Narratives.Count)
        {
            LogNarrativesDropped(proposal.Narratives.Count - narratives.Count);
        }

        return narratives.Count == 0
            ? Failed(RiskReviewOutcome.InvalidModelResponse)
            : new RiskReviewResult(RiskReviewOutcome.Completed, new RiskReview(narratives) { ExternalTools = step.Usage });
    }

    private static RiskReviewResult Failed(RiskReviewOutcome outcome) => new(outcome, null);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The model call for the risk review failed.")]
    private partial void LogModelFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dropped {DroppedCount} narrative(s) from the risk review (unknown finding, bad text or an unverifiable recommendation).")]
    private partial void LogNarrativesDropped(int droppedCount);
}
