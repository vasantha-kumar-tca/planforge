namespace ReqMapper.Application.Contracts.Models.SwapSuggestions;

/// <summary>
/// How long a swap-suggestion conversation may be. The host reads it from configuration; the use case
/// enforces it on every request, so the limits hold whatever the client sends.
/// </summary>
/// <param name="MaxTurns">The most messages one conversation can hold, the new message included.</param>
/// <param name="MaxMessageCharacters">The most characters one message can have.</param>
public sealed record SwapChatLimits(int MaxTurns, int MaxMessageCharacters);
