namespace ReqMapper.Agents;

/// <summary>Settings of the blueprint discussion.</summary>
public sealed class BlueprintAdvisorOptions
{
    /// <summary>The smallest allowed <see cref="MaxPoolSkillNames"/>.</summary>
    public const int MinPoolSkillNames = 1;

    /// <summary>The largest allowed <see cref="MaxPoolSkillNames"/>.</summary>
    public const int MaxAllowedPoolSkillNames = 1_000;

    /// <summary>The largest allowed <see cref="MaxEvidenceQuotesPerChoice"/>.</summary>
    public const int MaxAllowedEvidenceQuotesPerChoice = 10;

    /// <summary>
    /// The most pool skill names one turn sends to the model, most held first. Between
    /// <see cref="MinPoolSkillNames"/> and <see cref="MaxAllowedPoolSkillNames"/>. The default is 200.
    /// </summary>
    public int MaxPoolSkillNames { get; set; } = 200;

    /// <summary>
    /// The most document quotes one turn sends per blueprint layer. Between 0 and
    /// <see cref="MaxAllowedEvidenceQuotesPerChoice"/>; zero sends none. The default is 3.
    /// </summary>
    public int MaxEvidenceQuotesPerChoice { get; set; } = 3;
}
