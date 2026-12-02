using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Application.Contracts.Models.Planning;
using ReqMapper.Application.Contracts.Repositories.Planning;
using ReqMapper.Application.Contracts.Services.Planning;
using ReqMapper.Application.Models.Planning;
using ReqMapper.Domain.Planning;

namespace ReqMapper.Application.Helpers.Planning;

/// <summary>
/// Turns a run into the response the client sees and publishes it to the watchers. Whether Retry is offered
/// needs the workflow's topology version and the stored checkpoints, so the use cases share this one place for it.
/// </summary>
public sealed class PlanningRunPresenter(
    IPlanningRunRepository runs, IPlanningWorkflow workflow, IPlanningProgressPublisher publisher)
{
    public async Task<PlanningRunResponse> ViewAsync(PlanningRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);

        // Only a failed run can be retried, so only it needs the checkpoint lookup.
        bool hasCheckpoint = run.Status == PlanningRunStatus.Failed
            && await runs.HasCheckpointAsync(run.Id, cancellationToken);

        return run.ToResponse(run.CanRetry(workflow.TopologyVersion, hasCheckpoint));
    }

    /// <summary>Publishes the run's current state. Call it after the state is saved.</summary>
    public async Task PublishAsync(PlanningRun run, CancellationToken cancellationToken) =>
        publisher.Publish(await ViewAsync(run, cancellationToken));
}
