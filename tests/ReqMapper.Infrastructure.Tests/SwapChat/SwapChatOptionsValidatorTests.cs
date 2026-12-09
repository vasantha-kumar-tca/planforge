using Microsoft.Extensions.Options;
using ReqMapper.Infrastructure.SwapChat;

namespace ReqMapper.Infrastructure.Tests.SwapChat;

public sealed class SwapChatOptionsValidatorTests
{
    private readonly SwapChatOptionsValidator _validator = new();

    [Fact]
    public void The_defaults_are_valid() =>
        _validator.Validate(name: null, new SwapChatOptions()).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(1)]
    [InlineData(SwapChatOptionsValidator.MaximumTurnsLimit)]
    public void Turns_at_the_boundaries_are_valid(int turns) =>
        _validator.Validate(name: null, new SwapChatOptions { MaxTurns = turns }).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(SwapChatOptionsValidator.MaximumTurnsLimit + 1)]
    public void Turns_outside_the_range_are_rejected_and_the_message_names_the_setting(int turns)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new SwapChatOptions { MaxTurns = turns });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain($"SwapChat:MaxTurns ({turns})");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(SwapChatOptionsValidator.MaximumMessageCharactersLimit)]
    public void Message_lengths_at_the_boundaries_are_valid(int characters) =>
        _validator.Validate(name: null, new SwapChatOptions { MaxMessageCharacters = characters }).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(SwapChatOptionsValidator.MaximumMessageCharactersLimit + 1)]
    public void Message_lengths_outside_the_range_are_rejected_and_the_message_names_the_setting(int characters)
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new SwapChatOptions { MaxMessageCharacters = characters });

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain($"SwapChat:MaxMessageCharacters ({characters})");
    }

    [Fact]
    public void Both_failures_are_reported_together()
    {
        ValidateOptionsResult result = _validator.Validate(name: null, new SwapChatOptions { MaxTurns = 0, MaxMessageCharacters = 0 });

        result.Failures.ShouldNotBeNull();
        result.Failures.Count().ShouldBe(2);
    }
}
