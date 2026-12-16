using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Workflow;

/// <summary>
/// Source-generated serialisation of the workflow's own messages and state. The checkpoint serialiser combines
/// it with reflection, which stays on: the workflow framework needs it for its own types.
/// </summary>
[JsonSerializable(typeof(StartPlanning))]
[JsonSerializable(typeof(RunContext))]
[JsonSerializable(typeof(IntakeCheckRequest))]
[JsonSerializable(typeof(IntakeClarification))]
[JsonSerializable(typeof(ChunkBatchRequest))]
[JsonSerializable(typeof(ChunkSlice))]
[JsonSerializable(typeof(ChunkEvidence))]
[JsonSerializable(typeof(AnalysisComplete))]
[JsonSerializable(typeof(RunFailureRequest))]
[JsonSerializable(typeof(CollectorState))]
[JsonSerializable(typeof(RequirementsDigest))]
[JsonSerializable(typeof(TechBlueprint))]
[JsonSerializable(typeof(BlueprintReviewRequest))]
[JsonSerializable(typeof(BlueprintDecision))]
[JsonSerializable(typeof(TaskBreakdownRequest))]
[JsonSerializable(typeof(TaskBreakdown))]
[JsonSerializable(typeof(PlanProposal))]
[JsonSerializable(typeof(RetryOffer))]
[JsonSerializable(typeof(RetryAccepted))]
internal sealed partial class PlanningJsonContext : JsonSerializerContext
{
    /// <summary>The options the checkpoint manager serialises with.</summary>
    public static JsonSerializerOptions CheckpointOptions { get; } = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(Default, new DefaultJsonTypeInfoResolver()),
    };
}
