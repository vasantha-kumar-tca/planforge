using Microsoft.Extensions.Logging;
using PlanForge.Agents.Abstractions.Risk;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

/// <summary>
/// Returns the gaps and risks of one plan version, writing the reviewer's explanations first when the version has
/// none (ADR 0042). A stored review is returned without calling the model; only a review the library has verified is
/// stored, and the first one wins when two requests race. A version with no findings needs no review. A model that
/// is not configured, does not answer or answers something unusable is an Unavailable error and nothing is stored,
/// so a later request can try again. A version the project does not have, also of a project that does not exist or
/// is another owner's, is VersionNotFound. A review made without its external tools is stored like any other and only logged.
/// </summary>
public sealed class ReviewPlanRisksHandler(
    IPlanVersionRepository plans,
    IRiskReviewer reviewer,
    PlanRiskFinder riskFinder,
    PlanVersionPresenter presenter,
    ILogger<ReviewPlanRisksHandler> logger)
{
    public async Task<Result<PlanRisksResponse>> HandleAsync(ReviewPlanRisksCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        StoredPlanVersion? stored = await FindAsync(command, cancellationToken);
        if (stored is null)
        {
            return Result.Failure<PlanRisksResponse>(PlanVersionErrors.VersionNotFound);
        }

        // A version made before the thresholds were stored keeps the ones this review is made with, from now on.
        PlanContent content = riskFinder.WithPolicy(stored.Content);
        RiskFindings findings = riskFinder.Find(content);
        if (stored.RiskReview is not null || findings.IsEmpty)
        {
            return Result.Success(await presenter.ViewRisksAsync(stored, cancellationToken));
        }

        RiskReviewResult result = await reviewer.ReviewAsync(
            PlanRiskFinder.ReviewRequestFor(content, findings), textSink: null, callSink: null, cancellationToken);
        if (result.ExternalToolsUnavailable)
        {
            PlanVersionLog.RiskReviewWithoutExternalTools(logger, stored.Version.Id.Value);
        }

        ResultError? failure = FailureOf(result);
        if (failure is not null)
        {
            return Result.Failure<PlanRisksResponse>(failure);
        }

        return await StoreAsync(stored with { Content = content }, result.Review ?? throw new InvalidOperationException("A completed review has a review."), cancellationToken);
    }

    private async Task<StoredPlanVersion?> FindAsync(ReviewPlanRisksCommand command, CancellationToken cancellationToken) =>
        command.ProjectId == Guid.Empty || command.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(command.ProjectId), new PlanVersionId(command.VersionId), cancellationToken);

    private static ResultError? FailureOf(RiskReviewResult result) => result.Outcome switch
    {
        RiskReviewOutcome.Completed => result.Review is null ? PlanVersionErrors.RiskReviewInvalid : null,
        RiskReviewOutcome.LlmNotConfigured => PlanVersionErrors.RiskReviewLlmNotConfigured,
        RiskReviewOutcome.LlmUnavailable => PlanVersionErrors.RiskReviewLlmUnavailable,
        RiskReviewOutcome.InvalidModelResponse => PlanVersionErrors.RiskReviewInvalid,
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown risk review outcome."),
    };

    // Two requests can both pay for a review; only the first is stored and both callers get that one.
    private async Task<Result<PlanRisksResponse>> StoreAsync(
        StoredPlanVersion stored, RiskReview review, CancellationToken cancellationToken)
    {
        ProjectId projectId = stored.Version.ProjectId;
        PlanVersionId versionId = stored.Version.Id;
        if (await plans.TrySetRiskReviewAsync(projectId, versionId, review, stored.Content, cancellationToken))
        {
            return Result.Success(await presenter.ViewRisksAsync(stored with { RiskReview = review }, cancellationToken));
        }

        StoredPlanVersion? current = await plans.FindAsync(projectId, versionId, cancellationToken);
        return current?.RiskReview is null
            ? Result.Failure<PlanRisksResponse>(PlanVersionErrors.VersionNotFound)
            : Result.Success(await presenter.ViewRisksAsync(current, cancellationToken));
    }
}
