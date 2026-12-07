using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Contracts.Services.Planning;

/// <summary>Port: tells everyone watching a run about its new state or draft text. Never blocks and never throws for a slow watcher.</summary>
public interface IPlanningProgressPublisher
{
    void Publish(PlanningRunResponse run);

    /// <summary>Passes on one line of draft text. It is shown live and never stored.</summary>
    void PublishAgentText(PlanningRunId id, AgentTextResponse text);
}
