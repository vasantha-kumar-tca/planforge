using System.Globalization;
using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.Planning;

public sealed class AllocationOptionsValidator : IValidateOptions<AllocationOptions>
{
    /// <summary>A task bigger than this must be splittable at least once, so the maximum is more than this many minimum portions.</summary>
    private const int MinimumPortionsInMaximum = 2;

    private const string CeilingSetting = $"{AllocationOptions.SectionName}:{nameof(AllocationOptions.CapacityCeiling)}";
    private const string SplitSetting = $"{AllocationOptions.SectionName}:{nameof(AllocationOptions.MinimumSplitHours)}";
    private const string MaximumSetting = $"{AllocationOptions.SectionName}:{nameof(AllocationOptions.MaxTaskHours)}";

    public ValidateOptionsResult Validate(string? name, AllocationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (options.CapacityCeiling is <= 0m or > 1m)
        {
            failures.Add($"{CeilingSetting} ({Format(options.CapacityCeiling)}) must be more than 0 and at most 1.");
        }

        if (options.MinimumSplitHours <= 0m)
        {
            failures.Add($"{SplitSetting} ({Format(options.MinimumSplitHours)}) must be more than 0.");
        }
        else if (options.MaxTaskHours <= MinimumPortionsInMaximum * options.MinimumSplitHours)
        {
            failures.Add(
                $"{MaximumSetting} ({Format(options.MaxTaskHours)}) must be more than {MinimumPortionsInMaximum} times {SplitSetting} ({Format(options.MinimumSplitHours)}).");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
