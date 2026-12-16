using Microsoft.Extensions.Options;
using PlanForge.Infrastructure.Planning;

namespace PlanForge.Infrastructure.Tests.Planning;

public sealed class PlanningRunsOptionsValidatorTests
{
    private readonly PlanningRunsOptionsValidator _validator = new();

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void A_positive_resume_limit_is_valid(int attempts) =>
        _validator.Validate(name: null, new PlanningRunsOptions { MaxResumeAttempts = attempts }).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_resume_limit_below_one_is_rejected_and_the_message_names_the_setting(int attempts)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new PlanningRunsOptions { MaxResumeAttempts = attempts });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("PlanningRuns:MaxResumeAttempts");
    }
}
