using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.ResourcePool;

/// <summary>Whole years of experience, from <see cref="Minimum"/> to the policy's maximum.</summary>
public sealed record YearsOfExperience
{
    /// <summary>The lowest value. The upper bound comes from <see cref="ExperiencePolicy"/>.</summary>
    public const int Minimum = 0;

    private YearsOfExperience(int value) => Value = value;

    public int Value { get; }

    public static Result<YearsOfExperience> Create(int value, ExperiencePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (value < Minimum || value > policy.MaximumYears)
        {
            return Result.Failure<YearsOfExperience>(
                ResourcePoolErrors.YearsOfExperienceOutOfRange(policy.MaximumYears));
        }

        return Result.Success(new YearsOfExperience(value));
    }
}
