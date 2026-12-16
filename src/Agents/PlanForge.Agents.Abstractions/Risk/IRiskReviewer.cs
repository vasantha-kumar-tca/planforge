using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.Abstractions.Risk;

/// <summary>
/// Asks the Gap and Risk Reviewer to explain the findings of a plan version and to choose Hire or Upskill for each task
/// nobody can take (ADR 0042). The model only explains and recommends: C# keeps an item only if it matches a finding, and an
/// Upskill only if it names one of the candidates C# listed.
/// </summary>
public interface IRiskReviewer
{
    /// <summary>Explains <paramref name="request"/>'s findings and verifies the recommendations the model makes.</summary>
    /// <param name="request">The plan hierarchy, the allocation input and the findings, with members by id only.</param>
    /// <param name="textSink">Receives the narrative text as the model writes it, for display. <see langword="null"/> for none.</param>
    /// <param name="callSink">Receives one report per external tool call, for display. <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The verified review and an outcome. With no findings the outcome is completed with an empty review and no model call.
    /// A missing or failing model is reported through <see cref="RiskReviewResult.Outcome"/>, not thrown. Only the caller's
    /// own cancellation propagates.
    /// </returns>
    Task<RiskReviewResult> ReviewAsync(RiskReviewRequest request, IAgentTextSink? textSink, IExternalToolCallSink? callSink, CancellationToken cancellationToken);
}
