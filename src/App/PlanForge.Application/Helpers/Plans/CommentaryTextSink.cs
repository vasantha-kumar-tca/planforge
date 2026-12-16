using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Contracts.Services.Plans;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Helpers.Plans;

/// <summary>
/// Adapter: receives the draft text the matcher writes while it reviews one plan version and publishes it to the
/// watchers of that version's commentary. The text is only shown live and is never stored.
/// </summary>
public sealed class CommentaryTextSink(ICommentaryTextPublisher publisher, PlanVersionId versionId) : IAgentTextSink
{
    // The commentary belongs to no planning stage.
    private const string NoStage = "";

    public ValueTask WriteAsync(AgentTextUpdate update, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);

        publisher.Publish(versionId, new AgentTextResponse(NoStage, update.AgentName, update.Attempt, update.Line, update.Text));
        return ValueTask.CompletedTask;
    }
}
