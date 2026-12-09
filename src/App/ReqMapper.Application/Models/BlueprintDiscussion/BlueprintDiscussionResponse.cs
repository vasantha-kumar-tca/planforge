namespace ReqMapper.Application.Models.BlueprintDiscussion;

/// <summary>The advisor's answer for one turn, with what the conversation may still do.</summary>
/// <param name="Answer">Plain-text answer.</param>
/// <param name="ProposedChanges">Up to three checked changes, possibly none.</param>
/// <param name="MandatedLayersLeftOut">Layers the advisor suggested changing but the document mandates.</param>
/// <param name="RemainingTurns">How many more messages the conversation accepts after this one.</param>
/// <param name="MaxMessageCharacters">The longest message the next turn accepts.</param>
public sealed record BlueprintDiscussionResponse(
    string Answer,
    IReadOnlyList<ProposedBlueprintChangeResponse> ProposedChanges,
    IReadOnlyList<string> MandatedLayersLeftOut,
    int RemainingTurns,
    int MaxMessageCharacters);
