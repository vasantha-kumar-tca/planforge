using System.Diagnostics;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Agents;

/// <summary>The library's OpenTelemetry source. The host opts in by listening to <see cref="PlanForgeAgentsTelemetry.ActivitySourceName"/>.</summary>
internal static class AgentTelemetry
{
    public const string StageSpanName = "planforge.workflow.stage";

    public static readonly ActivitySource Source = new(PlanForgeAgentsTelemetry.ActivitySourceName);

    /// <summary>
    /// Starts the span of one executor's work. Only the stage, the agent name and the executor id are tagged.
    /// </summary>
    /// <remarks>
    /// The framework does not carry <see cref="Activity.Current"/> into the executors of a resumed run, so the host's span is passed
    /// explicitly as <paramref name="traceParent"/> and used when no activity is current.
    /// </remarks>
    public static Activity? StartStage(PlanningStage stage, string? agentName, string executorId, ActivityContext traceParent)
    {
        Activity? activity = Activity.Current is null && traceParent != default
            ? Source.StartActivity(StageSpanName, ActivityKind.Internal, traceParent)
            : Source.StartActivity(StageSpanName);
        activity?.SetTag("planforge.stage", stage.ToString());
        activity?.SetTag("planforge.executor", executorId);
        if (agentName is not null)
        {
            activity?.SetTag("gen_ai.agent.name", agentName);
        }

        return activity;
    }
}
