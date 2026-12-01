using ReqMapper.Agents.Abstractions;

namespace ReqMapper.Agents.Workflow;

/// <summary>
/// What identifies the shape of the planning workflow. A checkpoint resumes only on the same shape, so the
/// version is bumped whenever an executor or an edge is added, removed or re-wired.
/// </summary>
internal static class PlanningTopology
{
    /// <summary>The current version. Version 1 is the analysis stage: start, batcher, workers, collector, reducer, failure.</summary>
    public const int Version = 1;

    /// <summary>The scope of state that several executors share. Every reader and writer must name it.</summary>
    public const string SharedStateScope = "planning";

    /// <summary>The key of the <see cref="RunContext"/> in the shared scope.</summary>
    public const string RunContextKey = "run";

    public const string StartId = "PlanningStart";
    public const string BatcherId = "ChunkBatcher";
    public const string CollectorId = "EvidenceCollector";
    public const string ReducerId = "EvidenceReducer";
    public const string FailureId = "RunFailure";

    /// <summary>The stable executor ID of analyst worker number <paramref name="slot"/>.</summary>
    public static string WorkerId(int slot) => $"{AgentNames.RequirementsAnalyst}Worker{slot}";
}
