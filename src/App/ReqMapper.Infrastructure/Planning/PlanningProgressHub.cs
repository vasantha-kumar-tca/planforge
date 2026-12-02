using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Domain.Planning;
using ReqMapper.Infrastructure.Progress;

namespace ReqMapper.Infrastructure.Planning;

/// <summary>
/// Passes a run's states from the worker and the use cases to everyone watching it. The channel handling is
/// the generic <see cref="ProgressHub{TKey, TItem}"/>; a run's stream ends once it leaves Running (it waits
/// for the user, or it is over), and a client that wants more opens a new stream.
/// </summary>
public sealed class PlanningProgressHub : IPlanningProgressPublisher, IPlanningProgressFeed
{
    private readonly ProgressHub<PlanningRunId, PlanningRunResponse> _hub =
        new(run => new PlanningRunId(run.RunId), run => run.IsFinished);

    public ProgressSubscription<PlanningRunResponse> Subscribe(PlanningRunId id) => _hub.Subscribe(id);

    public void Publish(PlanningRunResponse run) => _hub.Publish(run);
}
