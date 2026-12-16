using System.Diagnostics;
using System.Globalization;
using Microsoft.Agents.AI.Workflows;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents;

namespace PlanForge.Agents.Workflow.Executors;

/// <summary>
/// The barrier's target. The framework hands it one <see cref="ChunkEvidence"/> per worker; it keeps the results in
/// its checkpointed state and, when all K workers have reported, decides what happens next: the next batch, the
/// retry pass for failed chunks, the reducer, or <see cref="RunFailure"/>.
/// </summary>
/// <remarks>
/// The state is saved and restored through the checkpoint hooks, so a restart continues after the last finished round.
/// A round that read no chunk while some are still missing ends the run as failed: the loop is bounded.
/// </remarks>
internal sealed class EvidenceCollector(ActivityContext traceParent, int parallelism) : Executor<ChunkEvidence>(PlanningTopology.CollectorId)
{
    private const string StateKey = "collector";

    private CollectorState _state = new();

    protected override ProtocolBuilder ConfigureProtocol(ProtocolBuilder protocolBuilder) =>
        base.ConfigureProtocol(protocolBuilder)
            .SendsMessage<ChunkBatchRequest>()
            .SendsMessage<AnalysisComplete>()
            .SendsMessage<RunFailureRequest>();

    public override async ValueTask HandleAsync(ChunkEvidence message, IWorkflowContext context, CancellationToken cancellationToken)
    {
        using Activity? stage = AgentTelemetry.StartStage(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, Id, traceParent);

        Absorb(message);
        RunContext run = await RunContexts.ReadAsync(context, cancellationToken);
        await context.AddEventAsync(new PlanningProgressEvent(PlanningStage.Analysing, AgentNames.RequirementsAnalyst, _state.Findings.Count, run.TotalChunks), cancellationToken);

        if (_state.ReceivedInRound < parallelism)
        {
            return;
        }

        object next = DecideNext(run);
        _state.ReceivedInRound = 0;
        _state.ChunksInRound = 0;
        await context.SendMessageAsync(next, targetId: null, cancellationToken);
    }

    protected override async ValueTask OnCheckpointingAsync(IWorkflowContext context, CancellationToken cancellationToken = default) =>
        await context.QueueStateUpdateAsync(StateKey, _state, cancellationToken);

    protected override async ValueTask OnCheckpointRestoredAsync(IWorkflowContext context, CancellationToken cancellationToken = default) =>
        _state = await context.ReadStateAsync<CollectorState>(StateKey, cancellationToken) ?? new CollectorState();

    private void Absorb(ChunkEvidence message)
    {
        _state.ReceivedInRound++;
        _state.ChunksInRound += message.Findings.Count + message.Failures.Count;
        _state.Findings.AddRange(message.Findings);
        _state.Failures.AddRange(message.Failures);

        foreach (ChunkPosition position in message.Findings.Select(item => item.Position).Concat(message.Failures.Select(item => item.Chunk.Position)))
        {
            if (Compare(position, _state.After) > 0)
            {
                _state.After = position;
            }
        }
    }

    private object DecideNext(RunContext run)
    {
        if (_state.RetryPassStarted)
        {
            return _state.Failures.Count > 0 ? FailedAfterRetryPass(run) : Complete();
        }

        int processed = _state.Findings.Count + _state.Failures.Count;
        if (processed < run.TotalChunks)
        {
            return _state.ChunksInRound == 0
                ? Failed(run.TotalChunks - processed, run.TotalChunks, new ChunkBatchRequest(_state.After, []))
                : new ChunkBatchRequest(_state.After, []);
        }

        return _state.Failures.Count > 0 ? StartRetryPass() : Complete();
    }

    private ChunkBatchRequest StartRetryPass()
    {
        _state.RetryPassStarted = true;
        IReadOnlyList<RequirementsChunk> chunks = [.. _state.Failures.Select(failure => failure.Chunk)];
        _state.Failures = [];

        return new ChunkBatchRequest(_state.After, chunks);
    }

    private AnalysisComplete Complete() => new([.. _state.Findings]);

    private RunFailureRequest FailedAfterRetryPass(RunContext run)
    {
        IReadOnlyList<RequirementsChunk> chunks = [.. _state.Failures.Select(failure => failure.Chunk)];
        int failed = chunks.Count;
        _state.Failures = [];

        return Failed(failed, run.TotalChunks, new ChunkBatchRequest(_state.After, chunks));
    }

    private static RunFailureRequest Failed(int failedChunks, int totalChunks, ChunkBatchRequest retry)
    {
        string text = string.Create(CultureInfo.InvariantCulture, $"{failedChunks} of {totalChunks} chunks could not be analysed.");

        return new RunFailureRequest(PlanningStage.Analysing, FailureCode.ChunksNotAnalysed, text, retry, Digest: null);
    }

    private static int Compare(ChunkPosition left, ChunkPosition right) =>
        left.DocumentOrdinal != right.DocumentOrdinal
            ? left.DocumentOrdinal.CompareTo(right.DocumentOrdinal)
            : left.ChunkIndex.CompareTo(right.ChunkIndex);
}
