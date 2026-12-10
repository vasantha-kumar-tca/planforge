using System.Globalization;
using Microsoft.Extensions.Options;
using ReqMapper.Domain.ResourcePool;

namespace ReqMapper.Infrastructure.Planning;

public sealed class PlanningPolicyOptionsValidator : IValidateOptions<PlanningPolicyOptions>
{
    /// <summary>A week has 168 hours, so no capacity can be higher.</summary>
    public const decimal HoursInAWeek = 168m;

    private const string DefaultSetting = $"{PlanningPolicyOptions.SectionName}:{nameof(PlanningPolicyOptions.DefaultWeeklyCapacityHours)}";
    private const string MaximumSetting = $"{PlanningPolicyOptions.SectionName}:{nameof(PlanningPolicyOptions.MaximumWeeklyCapacityHours)}";

    private const int LowestMaximumYears = 1;
    private const int HighestMaximumYears = 100;
    private const string YearsSetting = $"{PlanningPolicyOptions.SectionName}:{nameof(PlanningPolicyOptions.MaximumYearsOfExperience)}";

    private const decimal MaximumPercent = 100m;
    private const string OverloadSetting = $"{PlanningPolicyOptions.SectionName}:{nameof(PlanningPolicyOptions.OverloadThresholdPercent)}";
    private const string BottleneckSetting = $"{PlanningPolicyOptions.SectionName}:{nameof(PlanningPolicyOptions.BottleneckMinimumDependants)}";

    public ValidateOptionsResult Validate(string? name, PlanningPolicyOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (options.DefaultWeeklyCapacityHours <= 0m)
        {
            failures.Add($"{DefaultSetting} ({Format(options.DefaultWeeklyCapacityHours)}) must be more than 0.");
        }

        if (options.MaximumWeeklyCapacityHours <= 0m)
        {
            failures.Add($"{MaximumSetting} ({Format(options.MaximumWeeklyCapacityHours)}) must be more than 0.");
        }
        else if (options.MaximumWeeklyCapacityHours > HoursInAWeek)
        {
            failures.Add($"{MaximumSetting} ({Format(options.MaximumWeeklyCapacityHours)}) must not exceed {Format(HoursInAWeek)}, the hours in a week.");
        }

        AddDecimalPlacesFailure(failures, DefaultSetting, options.DefaultWeeklyCapacityHours);
        AddDecimalPlacesFailure(failures, MaximumSetting, options.MaximumWeeklyCapacityHours);

        if (options.DefaultWeeklyCapacityHours > options.MaximumWeeklyCapacityHours)
        {
            failures.Add(
                $"{DefaultSetting} ({Format(options.DefaultWeeklyCapacityHours)}) must not exceed {MaximumSetting} ({Format(options.MaximumWeeklyCapacityHours)}).");
        }

        if (options.MaximumYearsOfExperience is < LowestMaximumYears or > HighestMaximumYears)
        {
            failures.Add($"{YearsSetting} ({options.MaximumYearsOfExperience}) must be from {LowestMaximumYears} to {HighestMaximumYears}.");
        }

        if (options.OverloadThresholdPercent is <= 0m or > MaximumPercent)
        {
            failures.Add($"{OverloadSetting} ({Format(options.OverloadThresholdPercent)}) must be more than 0 and at most {Format(MaximumPercent)}.");
        }

        if (options.BottleneckMinimumDependants < 1)
        {
            failures.Add($"{BottleneckSetting} ({options.BottleneckMinimumDependants}) must be at least 1.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void AddDecimalPlacesFailure(List<string> failures, string setting, decimal hours)
    {
        if (!WeeklyCapacity.HasAllowedDecimalPlaces(hours))
        {
            failures.Add(
                $"{setting} ({hours.ToString(CultureInfo.InvariantCulture)}) can have at most {ResourcePoolLimits.MaxWeeklyCapacityDecimalPlaces} decimal places.");
        }
    }

    private static string Format(decimal hours) => hours.ToString("0.##", CultureInfo.InvariantCulture);
}
