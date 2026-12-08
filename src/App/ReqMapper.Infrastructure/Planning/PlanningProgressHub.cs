using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Infrastructure.Progress;

namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// Passes a run's states and draft text from the worker and the use cases to everyone watching it. The channel
/// handling is the generic <see cref="ProgressHub{TKey, TItem}"/>; a run's stream ends once a snapshot shows it
/// has left Running (it waits for the user, or it is over), and a client that wants more opens a new stream.
/// Draft text never ends a stream. Text may be dropped when a watcher is slow: each line replaces the one before it.
/// </summary>
public sealed class PlanningProgressHub : IPlanningProgressPublisher, IPlanningProgressFeed
{
    private readonly ProgressHub<PlanningRunId, PlanningRunEvent> _hub =
        new(item => item.RunId, item => item is PlanningRunSnapshot { Run.IsFinished: true });

    public ProgressSubscription<PlanningRunEvent> Subscribe(PlanningRunId id) => _hub.Subscribe(id);

    public void Publish(PlanningRunResponse run) => _hub.Publish(new PlanningRunSnapshot(run));

    public void PublishAgentText(PlanningRunId id, AgentTextResponse text) => _hub.Publish(new PlanningAgentText(id, text));

    public void PublishExternalCall(ExternalCallResponse externalCall) => _hub.Publish(new PlanningExternalCall(externalCall));
}
