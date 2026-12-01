namespace ReqMapper.Application.Planning;

/// <summary>Port: tells everyone watching a run about its new state. Never blocks and never throws for a slow watcher.</summary>
public interface IPlanningProgressPublisher
{
    void Publish(PlanningRunResponse run);
}
