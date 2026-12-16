using PlanForge.Domain.Results;

namespace PlanForge.Domain.ResourcePool;

/// <summary>How well a member knows a skill, on the scale <see cref="Minimum"/> to <see cref="Maximum"/>.</summary>
public sealed record Proficiency
{
    /// <summary>The lowest proficiency. The only place the scale is written down.</summary>
    public const int Minimum = 1;

    /// <summary>The highest proficiency. The only place the scale is written down.</summary>
    public const int Maximum = 5;

    private Proficiency(int value) => Value = value;

    public int Value { get; }

    public static Result<Proficiency> Create(int value)
    {
        if (value is < Minimum or > Maximum)
        {
            return Result.Failure<Proficiency>(ResourcePoolErrors.ProficiencyOutOfRange);
        }

        return Result.Success(new Proficiency(value));
    }
}
