using System.Globalization;
using Microsoft.Agents.AI.Workflows;
using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Workflow.Executors;

/// <summary>Turns an expected failure of the analysis into the run's last update.</summary>
internal sealed class RunFailure : Executor<RunFailureRequest>
{
    public RunFailure()
        : base(PlanningTopology.FailureId)
    {
    }

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder).YieldsOutput<RunFailed>();

    public override async ValueTask HandleAsync(RunFailureRequest message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture, $"{message.FailedChunks} of {message.TotalChunks} chunks could not be analysed.");

        await context.YieldOutputAsync(new RunFailed(PlanningStage.Analysing, FailureCode.ChunksNotAnalysed, text), cancellationToken);
    }
}
