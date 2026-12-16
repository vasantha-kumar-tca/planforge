namespace PlanForge.Agents;

/// <summary>Settings of the swap suggestions chat.</summary>
public sealed class SwapSuggesterOptions
{
    /// <summary>The smallest allowed <see cref="MaxPoolSkillNames"/>.</summary>
    public const int MinPoolSkillNames = 1;

    /// <summary>The largest allowed <see cref="MaxPoolSkillNames"/>.</summary>
    public const int MaxAllowedPoolSkillNames = 1_000;

    /// <summary>
    /// The most pool skill names one suggestion turn sends to the model, most held first. Between
    /// <see cref="MinPoolSkillNames"/> and <see cref="MaxAllowedPoolSkillNames"/>. The default is 200.
    /// </summary>
    public int MaxPoolSkillNames { get; set; } = 200;
}
