namespace ReqMapper.Application.Contracts.Models.Documents;

/// <summary>How big chunks may be. The host reads the numbers from configuration (<c>Ingestion</c>).</summary>
public sealed record ChunkingSettings
{
    private const int OverlapDivisor = 4;

    /// <exception cref="ArgumentOutOfRangeException">
    /// A budget of 0 or less, a negative overlap, or an overlap of a quarter of the budget or more
    /// (the overlap would crowd out the new text in a chunk).
    /// </exception>
    public ChunkingSettings(int characterBudget, int overlapCharacters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(characterBudget, 0);
        ArgumentOutOfRangeException.ThrowIfNegative(overlapCharacters);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            (long)overlapCharacters * OverlapDivisor, characterBudget, nameof(overlapCharacters));

        CharacterBudget = characterBudget;
        OverlapCharacters = overlapCharacters;
    }

    /// <summary>The most characters in one chunk's text (characters, not tokens: ADR 0011).</summary>
    public int CharacterBudget { get; }

    /// <summary>How much of the end of a split section is repeated at the start of the next piece.</summary>
    public int OverlapCharacters { get; }
}
