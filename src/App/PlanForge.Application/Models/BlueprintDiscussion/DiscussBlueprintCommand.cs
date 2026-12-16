namespace PlanForge.Application.Models.BlueprintDiscussion;

/// <summary>Asks the blueprint advisor a question about the proposed blueprint, with the swaps the user has pending and the turns so far.</summary>
/// <param name="ProjectId">The project that owns the run.</param>
/// <param name="RunId">The run that waits for the blueprint review.</param>
/// <param name="Message">What the user asks this turn.</param>
/// <param name="PendingSwaps">The swaps the user has accepted but not yet approved.</param>
/// <param name="EarlierTurns">The turns that already got an answer, oldest first.</param>
public sealed record DiscussBlueprintCommand(
    Guid ProjectId,
    Guid RunId,
    string Message,
    IReadOnlyList<PendingSwapInput> PendingSwaps,
    IReadOnlyList<BlueprintTurnInput> EarlierTurns);
