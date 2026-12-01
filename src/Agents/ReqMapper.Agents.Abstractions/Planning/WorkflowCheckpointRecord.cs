using System.Text.Json;

namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>One saved checkpoint of a run. The library owns the payload; the host stores it as it is.</summary>
/// <param name="CheckpointId">The checkpoint's identifier, unique within the run.</param>
/// <param name="ParentCheckpointId">The checkpoint it follows, or <see langword="null"/> for the first.</param>
/// <param name="Payload">The serialised workflow state. The host must not interpret or change it.</param>
/// <param name="CreatedAt">When the checkpoint was made.</param>
public sealed record WorkflowCheckpointRecord(string CheckpointId, string? ParentCheckpointId, JsonElement Payload, DateTimeOffset CreatedAt);
