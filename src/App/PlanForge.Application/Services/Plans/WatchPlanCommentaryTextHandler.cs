using System.Runtime.CompilerServices;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Application.Contracts.Repositories.Plans;
using PlanForge.Application.Contracts.Services.Plans;
using PlanForge.Application.Models.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Domain.Projects;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Plans;

/// <summary>
/// Opens a stream of the draft text written while the matcher reviews one plan version. A version the project does not
/// have, also of a project that does not exist or is another owner's, is VersionNotFound before any stream exists.
/// The stream never ends by itself: the client closes it when its review request settles. The text is never stored.
/// The caller must enumerate the stream, which releases the subscription.
/// </summary>
public sealed class WatchPlanCommentaryTextHandler(IPlanVersionRepository plans, ICommentaryTextFeed feed)
{
    public async Task<Result<IAsyncEnumerable<AgentTextResponse>>> HandleAsync(
        WatchPlanCommentaryTextQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        StoredPlanVersion? stored = query.ProjectId == Guid.Empty || query.VersionId == Guid.Empty
            ? null
            : await plans.FindAsync(new ProjectId(query.ProjectId), new PlanVersionId(query.VersionId), cancellationToken);
        if (stored is null)
        {
            return Result.Failure<IAsyncEnumerable<AgentTextResponse>>(PlanVersionErrors.VersionNotFound);
        }

        return Result.Success(StreamAsync(feed.Subscribe(stored.Version.Id), cancellationToken));
    }

    private static async IAsyncEnumerable<AgentTextResponse> StreamAsync(
        ProgressSubscription<CommentaryText> subscription, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using (subscription)
        {
            await foreach (CommentaryText item in subscription.ReadAllAsync(cancellationToken))
            {
                yield return item.Text;
            }
        }
    }
}
