namespace PlanForge.Agents;

/// <summary>Settings of the scope check that runs first in every planning run (ADR 0053).</summary>
public sealed class IntakeCheckOptions
{
    /// <summary>The smallest allowed <see cref="MaxSampleCharacters"/>.</summary>
    public const int MinSampleCharacters = 1_000;

    /// <summary>The largest allowed <see cref="MaxSampleCharacters"/>.</summary>
    public const int MaxAllowedSampleCharacters = 50_000;

    /// <summary>
    /// The most document characters the Intake Checker reads in one run. The sample takes the first chunk of every
    /// document before any second chunk. Between <see cref="MinSampleCharacters"/> and <see cref="MaxAllowedSampleCharacters"/>. The default is 12 000.
    /// </summary>
    public int MaxSampleCharacters { get; set; } = 12_000;
}
