using Microsoft.Extensions.Options;

namespace ReqMapper.Infrastructure.Planning;

public sealed class PlanningRunsOptionsValidator : IValidateOptions<PlanningRunsOptions>
{
    public ValidateOptionsResult Validate(string? name, PlanningRunsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.MaxResumeAttempts > 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{PlanningRunsOptions.SectionName}:{nameof(PlanningRunsOptions.MaxResumeAttempts)} ({options.MaxResumeAttempts}) must be more than 0.");
    }
}
