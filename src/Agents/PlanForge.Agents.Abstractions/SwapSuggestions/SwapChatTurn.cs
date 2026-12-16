namespace PlanForge.Agents.Abstractions.SwapSuggestions;

/// <summary>An earlier turn of the conversation: what the user wrote and what was suggested.</summary>
/// <param name="Message">The user's message; may be empty.</param>
/// <param name="Suggestions">The alternatives suggested in reply, without pool counts.</param>
public sealed record SwapChatTurn(string Message, IReadOnlyList<SwapAlternative> Suggestions);
