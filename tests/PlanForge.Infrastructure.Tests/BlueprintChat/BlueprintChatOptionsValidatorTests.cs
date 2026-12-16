using Microsoft.Extensions.Options;
using PlanForge.Infrastructure.BlueprintChat;

namespace PlanForge.Infrastructure.Tests.BlueprintChat;

public sealed class BlueprintChatOptionsValidatorTests
{
    private readonly BlueprintChatOptionsValidator _validator = new();

    [Fact]
    public void The_defaults_are_valid() =>
        _validator.Validate(name: null, new BlueprintChatOptions()).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(1)]
    [InlineData(BlueprintChatOptionsValidator.MaximumTurnsLimit)]
    public void Turns_at_the_boundaries_are_valid(int turns) =>
        _validator.Validate(name: null, new BlueprintChatOptions { MaxTurns = turns }).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(BlueprintChatOptionsValidator.MaximumTurnsLimit + 1)]
    public void Turns_outside_the_range_are_rejected_and_the_message_names_the_setting(int turns)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new BlueprintChatOptions { MaxTurns = turns });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain($"BlueprintChat:MaxTurns ({turns})");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(BlueprintChatOptionsValidator.MaximumMessageCharactersLimit)]
    public void Message_lengths_at_the_boundaries_are_valid(int characters) =>
        _validator.Validate(name: null, new BlueprintChatOptions { MaxMessageCharacters = characters }).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(BlueprintChatOptionsValidator.MaximumMessageCharactersLimit + 1)]
    public void Message_lengths_outside_the_range_are_rejected_and_the_message_names_the_setting(int characters)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new BlueprintChatOptions { MaxMessageCharacters = characters });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain($"BlueprintChat:MaxMessageCharacters ({characters})");
    }

    [Fact]
    public void Both_failures_are_reported_together()
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new BlueprintChatOptions { MaxTurns = 0, MaxMessageCharacters = 0 });

        result.Failures.ShouldNotBeNull();
        result.Failures.Count().ShouldBe(2);
    }
}
