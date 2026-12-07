using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Application.Contracts.Repositories.Plans;
using ReqMapper.Application.Contracts.Services.Plans;
using ReqMapper.Application.Helpers.Plans;
using ReqMapper.Application.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Plans;

/// <summary>
/// Returns the matcher's commentary on one plan version, writing it first when the version has none (ADR 0039).
/// The stored commentary is returned without calling the model; only a review the library has verified is stored,
/// and the first one wins when two requests race. The matcher's draft text is published to the version's watchers while it writes, and never stored. A model that is not configured, does not answer or answers
/// something unusable is an Unavailable error and nothing is stored, so a later request can try again. A version
/// the project does not have, also of a project that does not exist or is another owner's, is VersionNotFound.
/// </summary>
public sealed class ReviewPlanVersionHandler(
    IPlanVersionRepository plans,
    IAllocationReviewer reviewer,
    ICommentaryTextPublisher textPublisher,
    PlanVersionPresenter presenter)
{
    public async Task<Result<PlanCommentaryResponse>> HandleAsync(ReviewPlanVersionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        StoredPlanVersion? stored = await FindAsync(command, cancellationToken);
        if (stored is null)
        {
            return Result.Failure<PlanCommentaryResponse>(PlanVersionErrors.VersionNotFound);
        }

        if (stored.Commentary is not null)
        {
            return Result.Success(await presenter.ViewCommentaryAsync(stored, cancellationToken));
        }

        AllocationReviewResult result = await reviewer.ReviewAsync(
            RequestFor(stored.Content), new CommentaryTextSink(textPublisher, stored.Version.Id), cancellationToken);
        ResultError? failure = FailureOf(result);
        if (failure is not null)
        {
            return Result.Failure<PlanCommentaryResponse>(failure);
        }

        return await StoreAsync(stored, result.Review ?? throw new InvalidOperationException("A completed review has a review."), cancellationToken);
    }

    private async Task<StoredPlanVersion?> FindAsync(ReviewPlanVersionCommand command, CancellationToken cancellationToken) =>
        command.ProjectId == Guid.Empty || command.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(command.ProjectId), new PlanVersionId(command.VersionId), cancellationToken);

    private static AllocationReviewRequest RequestFor(PlanContent content) => new(
        content.Epics,
        content.Stories,
        new AllocationRequest(content.Tasks, content.Pool, content.Policy, content.ProjectWeeks, content.Pins),
        content.Allocation);

    private static ResultError? FailureOf(AllocationReviewResult result) => result.Outcome switch
    {
        AllocationReviewOutcome.Completed => result.Review is null ? PlanVersionErrors.CommentaryInvalid : null,
        AllocationReviewOutcome.LlmNotConfigured => PlanVersionErrors.CommentaryLlmNotConfigured,
        AllocationReviewOutcome.LlmUnavailable => PlanVersionErrors.CommentaryLlmUnavailable,
        AllocationReviewOutcome.InvalidModelResponse => PlanVersionErrors.CommentaryInvalid,
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown review outcome."),
    };

    // Two requests can both pay for a review; only the first is stored and both callers get that one.
    private async Task<Result<PlanCommentaryResponse>> StoreAsync(
        StoredPlanVersion stored, AllocationReview review, CancellationToken cancellationToken)
    {
        ProjectId projectId = stored.Version.ProjectId;
        PlanVersionId versionId = stored.Version.Id;
        if (await plans.TrySetCommentaryAsync(projectId, versionId, review, cancellationToken))
        {
            return Result.Success(await presenter.ViewCommentaryAsync(stored with { Commentary = review }, cancellationToken));
        }

        StoredPlanVersion? current = await plans.FindAsync(projectId, versionId, cancellationToken);
        return current?.Commentary is null
            ? Result.Failure<PlanCommentaryResponse>(PlanVersionErrors.VersionNotFound)
            : Result.Success(await presenter.ViewCommentaryAsync(current, cancellationToken));
    }
}
