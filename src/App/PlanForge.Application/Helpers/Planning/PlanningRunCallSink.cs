using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Helpers.ExternalTools;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Adapter: receives the external tool calls an on-demand agent makes during a planning run's stage and publishes
/// them to the watchers of that run. The calls are only shown live and are never stored.
/// </summary>
public sealed class PlanningRunCallSink(PlanningRunPresenter presenter, PlanningRunId runId, PlanningRunStage stage) : IExternalToolCallSink
{
    public ValueTask CallReportedAsync(ExternalToolCallUpdate update, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);

        presenter.PublishExternalCall(ExternalCallMappings.ToResponse(runId, stage.ToString(), update));
        return ValueTask.CompletedTask;
    }
}
