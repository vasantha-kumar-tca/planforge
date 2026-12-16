using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Plans;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Application.Contracts.Services.Plans;
using PlanForge.Domain.Planning;
using PlanForge.Infrastructure.Progress;

namespace PlanForge.Infrastructure.Plans;

/// <summary>
/// Passes the draft text of a plan version's commentary from the review to everyone watching that version. The
/// channel handling is the generic <see cref="ProgressHub{TKey, TItem}"/>. No item ends a stream: the client closes it
/// when its review request settles. Text may be dropped for a slow watcher, because each line replaces the one before.
/// </summary>
public sealed class CommentaryTextHub : ICommentaryTextPublisher, ICommentaryTextFeed
{
    private readonly ProgressHub<PlanVersionId, CommentaryText> _hub = new(item => item.VersionId, _ => false);

    public ProgressSubscription<CommentaryText> Subscribe(PlanVersionId versionId) => _hub.Subscribe(versionId);

    public void Publish(PlanVersionId versionId, AgentTextResponse text) => _hub.Publish(new CommentaryText(versionId, text));
}
