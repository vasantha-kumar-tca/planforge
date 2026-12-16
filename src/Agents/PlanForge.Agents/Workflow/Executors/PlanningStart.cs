using System.Diagnostics;
using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// The first step: counts the run's chunks, keeps the run's context for the other steps and asks the Intake Checker to judge the documents.
/// </summary>
internal sealed class PlanningStart(ActivityContext traceParent, IRequirementsDocumentSource source) : Executor<StartPlanning>(PlanningTopology.StartId)
{
    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).SendsMessage<IntakeCheckRequest>();

    public override async ValueTask HandleAsync(StartPlanning message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.CheckingScope, AgentNames.IntakeChecker, Id, traceParent);

        int total = await source.CountChunksAsync(message.Project, cancellationToken);

        await context.QueueStateUpdateAsync(
            PlanningTopology.RunContextKey, new RunContext(message.Project, total, message.ProjectWeeks, message.Policy, message.Scope), PlanningTopology.SharedStateScope, cancellationToken);
        await context.SendMessageAsync(new IntakeCheckRequest(), targetId: null, cancellationToken);
    }
}
