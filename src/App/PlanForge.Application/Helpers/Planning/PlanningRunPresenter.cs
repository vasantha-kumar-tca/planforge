using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Repositories.Planning;
using PlanForge.Application.Contracts.Services.Planning;
using PlanForge.Application.Models.Planning;
using PlanForge.Domain.Planning;
using DomainRunId = PlanForge.Domain.Planning.PlanningRunId;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Turns a run into the response the client sees and publishes it, its draft text and its external calls, to the watchers. Whether Retry is offered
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

    /// <summary>Publishes a line of the run's draft text. It is shown live to the watchers and never stored.</summary>
    public void PublishAgentText(DomainRunId id, AgentTextResponse text) => publisher.PublishAgentText(id, text);

    /// <summary>Publishes the progress of an external tool call. It is shown live to the watchers and never stored.</summary>
    public void PublishExternalCall(ExternalCallResponse call) => publisher.PublishExternalCall(call);
}
