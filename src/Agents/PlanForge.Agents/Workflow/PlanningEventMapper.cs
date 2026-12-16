using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Workflow;

/// <summary>Maps the workflow framework's events and requests to the <see cref="PlanningUpdate"/> records the host sees.</summary>
internal static class PlanningEventMapper
{
    /// <summary>
    /// Maps an event, or returns <see langword="null"/> for one the host does not see. A request is mapped by
    /// <see cref="MapRequest"/>, never here. A failed step is thrown, and a cancelled one stays a cancellation.
    /// </summary>
    public static PlanningUpdate? Map(WorkflowEvent workflowEvent) => workflowEvent switch
    {
        AgentTextEvent text => new AgentTextWritten(text.Stage, text.Update),
        PlanningExternalCallEvent call => new ExternalToolCalled(call.Stage, call.Update),
        PlanningProgressEvent progress => new StageProgressed(progress.Stage, progress.AgentName, progress.Done, progress.Total),
        PlanningWarningEvent warning => new StepWarning(warning.Stage, warning.AgentName, warning.Code),
        WorkflowOutputEvent output when output.Is<IntakeClarification>(out IntakeClarification? clarification) => new ClarificationRequested(clarification.Summary, clarification.Questions) { Reason = clarification.Reason },
        WorkflowOutputEvent output when output.Is<RequirementsDigest>(out RequirementsDigest? digest) => new RequirementsAnalysed(digest),
        WorkflowOutputEvent output when output.Is<TechBlueprint>(out TechBlueprint? blueprint) => new BlueprintApproved(blueprint),
        WorkflowOutputEvent output when output.Is<PlanProposal>(out PlanProposal? proposal) => new PlanProposed(proposal),
        WorkflowOutputEvent output when output.Is<RunFailed>(out RunFailed? failed) => failed,
        WorkflowErrorEvent error when CancellationIn(error.Exception) is { } cancelled => throw new OperationCanceledException(cancelled.Message, cancelled),
        WorkflowErrorEvent error => throw new InvalidOperationException("A workflow step failed.", error.Exception),
        _ => null,
    };

    /// <summary>
    /// Maps a pending request: the review of a blueprint, or the offer of a retry, which reaches the host as a
    /// <see cref="RunFailed"/>. Returns <see langword="null"/> for a request the library does not know.
    /// </summary>
    public static PlanningUpdate? MapRequest(ExternalRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // A request restored from a checkpoint holds its data as JSON, and reading it as the wrong type can succeed with
        // empty values, so the port that raised it is asked first.
        if (request.PortInfo.PortId == PlanningTopology.ReviewPortId && request.TryGetDataAs(out BlueprintReviewRequest? review))
        {
            return new BlueprintAwaitingReview(review.Blueprint);
        }

        return request.PortInfo.PortId == PlanningTopology.RetryPortId && request.TryGetDataAs(out RetryOffer? offer)
            ? new RunFailed(offer.Stage, offer.Code, offer.Message)
            : null;
    }

    /// <summary>The framework wraps a step's exception (reflection invocation), so the cancellation is looked for in the chain.</summary>
    private static OperationCanceledException? CancellationIn(Exception? exception) =>
        exception switch
        {
            null => null,
            OperationCanceledException cancelled => cancelled,
            _ => CancellationIn(exception.InnerException),
        };
}
