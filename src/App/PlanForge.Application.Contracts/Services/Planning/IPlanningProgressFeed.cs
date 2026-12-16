using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Models.Progress;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Contracts.Services.Planning;

/// <summary>Port: lets a use case listen to the states and draft text that are published for one run.</summary>
public interface IPlanningProgressFeed
{
    /// <summary>Starts receiving the run's states from now on. The caller disposes the subscription.</summary>
    ProgressSubscription<PlanningRunEvent> Subscribe(PlanningRunId id);
}
