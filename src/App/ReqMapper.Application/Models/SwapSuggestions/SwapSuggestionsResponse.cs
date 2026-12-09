namespace ReqMapper.Application.Models.SwapSuggestions;

/// <summary>The cleaned alternatives for one turn, with what the conversation may still do.</summary>
/// <param name="Suggestions">Up to three alternatives, possibly none.</param>
/// <param name="RemainingTurns">How many more messages the conversation accepts after this one.</param>
/// <param name="MaxMessageCharacters">The longest message the next turn accepts.</param>
public sealed record SwapSuggestionsResponse(
    IReadOnlyList<SwapSuggestionResponse> Suggestions, int RemainingTurns, int MaxMessageCharacters);
