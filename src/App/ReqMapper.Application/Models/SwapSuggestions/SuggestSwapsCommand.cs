namespace ReqMapper.Application.Models.SwapSuggestions;

/// <summary>Asks for alternatives to the proposed technology of one blueprint layer, with the turns of the conversation so far.</summary>
/// <param name="ProjectId">The project that owns the run.</param>
/// <param name="RunId">The run that waits for the blueprint review.</param>
/// <param name="Layer">The blueprint layer to find alternatives for.</param>
/// <param name="Message">What the user wants this turn; it may be empty.</param>
/// <param name="EarlierTurns">The turns that already got an answer, oldest first.</param>
public sealed record SuggestSwapsCommand(
    Guid ProjectId, Guid RunId, string Layer, string Message, IReadOnlyList<SwapChatTurnInput> EarlierTurns);
