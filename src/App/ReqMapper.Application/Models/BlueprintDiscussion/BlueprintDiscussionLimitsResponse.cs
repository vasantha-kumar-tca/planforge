namespace ReqMapper.Application.Models.BlueprintDiscussion;

/// <summary>How long a blueprint discussion may be; from BlueprintChat configuration.</summary>
/// <param name="MaxTurns">The most messages one discussion can hold.</param>
/// <param name="MaxMessageCharacters">The most characters one message can have.</param>
public sealed record BlueprintDiscussionLimitsResponse(int MaxTurns, int MaxMessageCharacters);
