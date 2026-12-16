using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Domain.Planning;

namespace PlanForge.Application.Contracts.Services.Planning;

/// <summary>Port: tells everyone watching a run about its new state, draft text or external tool calls. Never blocks and never throws for a slow watcher.</summary>
public interface IPlanningProgressPublisher
{
    void Publish(PlanningRunResponse run);

    /// <summary>Passes on one line of draft text. It is shown live and never stored.</summary>
    void PublishAgentText(PlanningRunId id, AgentTextResponse text);

    /// <summary>Passes on the progress of one external tool call. It is shown live and never stored.</summary>
    void PublishExternalCall(ExternalCallResponse externalCall);
}
