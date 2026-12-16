namespace PlanForge.Application.Models.SwapSuggestions;

/// <summary>One turn the client replays: what the user wrote and the alternatives the assistant answered with.</summary>
public sealed record SwapChatTurnInput(string Message, IReadOnlyList<SwapAlternativeInput> Suggestions);
