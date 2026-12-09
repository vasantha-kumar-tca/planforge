namespace ReqMapper.Api.Endpoints.Planning;

/// <summary>
/// The body of a blueprint-discussion request: what the user asks this turn, the swaps they have pending and the turns
/// the client already holds. The server keeps no conversation.
/// </summary>
internal sealed record BlueprintDiscussionRequest(
    string? Message,
    IReadOnlyList<PendingSwapRequest?>? PendingSwaps,
    IReadOnlyList<BlueprintTurnRequest?>? EarlierTurns);

/// <summary>A swap the user has accepted and not yet approved.</summary>
internal sealed record PendingSwapRequest(string? Layer, string? Technology, string? SkillName);

/// <summary>One earlier turn: the question, the answer and the changes the assistant proposed.</summary>
internal sealed record BlueprintTurnRequest(string? Message, string? Answer, IReadOnlyList<BlueprintChangeRequest?>? ProposedChanges);

/// <summary>One change from an earlier turn.</summary>
internal sealed record BlueprintChangeRequest(string? Layer, string? Technology, string? SkillName, string? Reason);
