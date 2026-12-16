namespace PlanForge.Application.Contracts.Models.BlueprintDiscussion;

/// <summary>
/// How long a blueprint discussion may be. The host reads it from configuration; the use case
/// enforces it on every request, so the limits hold whatever the client sends.
/// </summary>
/// <param name="MaxTurns">The most messages one discussion can hold, the new message included.</param>
/// <param name="MaxMessageCharacters">The most characters one message can have.</param>
public sealed record BlueprintChatLimits(int MaxTurns, int MaxMessageCharacters);
