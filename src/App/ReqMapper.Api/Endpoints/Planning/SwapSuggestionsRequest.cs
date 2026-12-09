namespace ReqMapper.Api.Endpoints.Planning;

/// <summary>
/// The body of a swap-suggestions request: the layer, what the user wrote this turn (it may be empty) and the turns the
/// client already holds. The server keeps no conversation.
/// </summary>
internal sealed record SwapSuggestionsRequest(string? Layer, string? Message, IReadOnlyList<SwapChatTurnRequest?>? EarlierTurns);

/// <summary>One earlier turn: the user's message and the alternatives the assistant answered with.</summary>
internal sealed record SwapChatTurnRequest(string? Message, IReadOnlyList<SwapAlternativeRequest?>? Suggestions);

/// <summary>One alternative from an earlier turn.</summary>
internal sealed record SwapAlternativeRequest(string? Technology, string? SkillName, string? Reason);
