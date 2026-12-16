using PlanForge.Domain.Planning;

namespace PlanForge.Application.Contracts.Models.Planning;

/// <summary>A line of draft text written while a stage works. It is never saved.</summary>
public sealed record PlanningAgentText(PlanningRunId Id, AgentTextResponse Text) : PlanningRunEvent
{
    public override PlanningRunId RunId => Id;
}
