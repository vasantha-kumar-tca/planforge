using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Models.Progress;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Services.Planning;

/// <summary>Port: lets a use case listen to the states and draft text that are published for one run.</summary>
public interface IPlanningProgressFeed
{
    /// <summary>Starts receiving the run's states from now on. The caller disposes the subscription.</summary>
    ProgressSubscription<PlanningRunEvent> Subscribe(PlanningRunId id);
}
