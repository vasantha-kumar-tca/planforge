using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Helpers.Planning;

/// <summary>
/// Adapter: receives the draft text an on-demand agent writes during a planning run's stage and publishes it to the
/// watchers of that run. The text is only shown live and is never stored.
/// </summary>
public sealed class PlanningRunTextSink(PlanningRunPresenter presenter, PlanningRunId runId, PlanningRunStage stage) : IAgentTextSink
{
    public ValueTask WriteAsync(AgentTextUpdate update, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);

        presenter.PublishAgentText(runId, new AgentTextResponse(stage.ToString(), update.AgentName, update.Attempt, update.Line, update.Text));
        return ValueTask.CompletedTask;
    }
}
