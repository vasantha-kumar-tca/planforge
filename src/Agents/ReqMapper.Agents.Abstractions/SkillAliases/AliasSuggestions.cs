namespace ReqMapper.Agents.Abstractions.SkillAliases;

/// <summary>The result of a suggestion run.</summary>
/// <param name="Outcome">Whether the run completed, and if not, why.</param>
/// <param name="Groups">The verified groups; empty unless the outcome is <see cref="AliasSuggestionOutcome.Completed"/>.</param>
/// <param name="DiscardedGroupCount">How many proposed groups the verifier dropped.</param>
/// <param name="SubmittedSkillCount">The number of distinct skill names actually sent to the model, after trimming, de-duplication and the input cap; 0 when nothing was sent.</param>
public sealed record AliasSuggestions(
    AliasSuggestionOutcome Outcome,
    IReadOnlyList<ProposedAliasGroup> Groups,
    int DiscardedGroupCount,
    int SubmittedSkillCount);
