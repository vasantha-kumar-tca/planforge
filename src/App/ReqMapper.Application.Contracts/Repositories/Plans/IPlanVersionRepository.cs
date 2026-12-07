using ReqMapper.Agents.Abstractions.Allocation;
using ReqMapper.Agents.Abstractions.Risk;
using ReqMapper.Application.Contracts.Models.Plans;
using ReqMapper.Domain.Planning;
using ReqMapper.Domain.Projects;

namespace ReqMapper.Application.Contracts.Repositories.Plans;

/// <summary>
/// Port: where plan versions and their content are stored. Only the current owner's versions are visible, so
/// another owner's version is simply not found. Versions are never changed or removed one by one; they go with
/// their project.
/// </summary>
public interface IPlanVersionRepository
{
    /// <summary>The project's newest version, or <see langword="null"/> when it has none. Not tracked.</summary>
    Task<StoredPlanVersion?> FindLatestAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>The project's version with this ID, or <see langword="null"/> when there is none. Not tracked.</summary>
    Task<StoredPlanVersion?> FindAsync(ProjectId projectId, PlanVersionId versionId, CancellationToken cancellationToken);

    /// <summary>The project's versions as history lines, newest first, without their content. Empty when it has none. Not tracked.</summary>
    Task<IReadOnlyList<PlanVersionHistoryEntry>> ListAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>The number the project's next version takes: one more than its highest, or 1.</summary>
    Task<int> NextNumberAsync(ProjectId projectId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a version to be saved by the next save of the run repository's <c>SaveFinishedRunAsync</c>, in the same
    /// transaction as the finished run. <paramref name="riskReview"/> is the risk reviewer's review, or <see langword="null"/> when
    /// there is none (the reviewer failed or was not configured).
    /// </summary>
    void Add(PlanVersion version, PlanContent content, RiskReview? riskReview);

    /// <summary>
    /// Adds a version and saves it. Returns <see langword="false"/> when another version with the same number was
    /// saved first (two edits of the same version raced); other failures propagate.
    /// </summary>
    Task<bool> TryAddAsync(PlanVersion version, PlanContent content, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the matcher's review of a version, once. Returns <see langword="false"/> when the version already has one
    /// (two requests raced; the first stays) or the version is not visible to the owner.
    /// </summary>
    Task<bool> TrySetCommentaryAsync(
        ProjectId projectId, PlanVersionId versionId, AllocationReview review, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the risk reviewer's review of a version, once, together with <paramref name="content"/>: the version's content
    /// with the risk thresholds the review was made with frozen in it, so the findings it explains read the same later.
    /// Returns <see langword="false"/> when the version already has a review (two requests raced; the first stays) or the
    /// version is not visible to the owner.
    /// </summary>
    Task<bool> TrySetRiskReviewAsync(
        ProjectId projectId, PlanVersionId versionId, RiskReview review, PlanContent content, CancellationToken cancellationToken);
}
