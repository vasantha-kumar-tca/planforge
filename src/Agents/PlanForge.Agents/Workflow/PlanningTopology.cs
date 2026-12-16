using PlanForge.Agents.Abstractions;

namespace PlanForge.Agents.Workflow;

/// <summary>
/// What identifies the shape of the planning workflow. A checkpoint resumes only on the same shape, so the
/// version is bumped whenever an executor or an edge is added, removed or re-wired.
/// </summary>
internal static class PlanningTopology
{
    /// <summary>
    /// The current version. Version 1 was the analysis stage alone. Version 2 adds the Solution Architect, the
    /// blueprint review port, the decision step and the retry port. Version 3 adds the Task Decomposer and the capacity
    /// allocator after the decision step. Version 4 changes the Task Decomposer's answer and the breakdown message to epics, stories and tasks.
    /// Version 5 adds the Intake Checker between the start step and the chunk batcher (ADR 0053).
    /// </summary>
    public const int Version = 5;

    /// <summary>The scope of state that several executors share. Every reader and writer must name it.</summary>
    public const string SharedStateScope = "planning";

    /// <summary>The key of the <see cref="RunContext"/> in the shared scope.</summary>
    public const string RunContextKey = "run";

    public const string StartId = "PlanningStart";
    public const string IntakeCheckerId = AgentNames.IntakeChecker;
    public const string BatcherId = "ChunkBatcher";
    public const string CollectorId = "EvidenceCollector";
    public const string ReducerId = "EvidenceReducer";
    public const string FailureId = "RunFailure";
    public const string ArchitectId = AgentNames.SolutionArchitect;
    public const string ReviewPortId = "BlueprintReview";
    public const string DecisionId = "BlueprintDecisionApplier";
    public const string DecomposerId = AgentNames.TaskDecomposer;
    public const string AllocatorId = "CapacityAllocator";
    public const string RetryPortId = "RetryOffer";

    /// <summary>The key of the requirements digest in the shared scope. The decision step hands it to the Task Decomposer.</summary>
    public const string DigestKey = "digest";

    /// <summary>The key of the proposed blueprint in the shared scope.</summary>
    public const string ProposedBlueprintKey = "proposedBlueprint";

    /// <summary>The stable executor ID of analyst worker number <paramref name="slot"/>.</summary>
    public static string WorkerId(int slot) => $"{AgentNames.RequirementsAnalyst}Worker{slot}";
}
