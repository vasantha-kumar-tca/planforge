using Microsoft.Agents.AI.Workflows;

namespace ReqMapper.Agents.Workflow;

/// <summary>Reads the run's context from the shared state scope, where the start step wrote it.</summary>
internal static class RunContexts
{
    public static async ValueTask<RunContext> ReadAsync(IWorkflowContext context, CancellationToken cancellationToken) =>
        await context.ReadStateAsync<RunContext>(PlanningTopology.RunContextKey, PlanningTopology.SharedStateScope, cancellationToken)
            ?? throw new InvalidOperationException("The run's context is missing from the workflow state.");
}
