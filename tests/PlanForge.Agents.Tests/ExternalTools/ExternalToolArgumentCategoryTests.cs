using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Tests.ExternalTools;

public sealed class ExternalToolArgumentCategoryTests
{
    private static readonly string[] _hosts = ["learn.microsoft.com"];

    private static ArgumentProblem? Find(object? argument, int max = 500) =>
        ExternalToolArgumentCheck.FindProblem(new AIFunctionArguments { ["query"] = argument }, _hosts, max);

    [Theory]
    [InlineData("https://evil.example/x")]
    [InlineData("http://learn.microsoft.com/x")]
    public void A_url_that_is_not_allowed_is_in_the_url_category(string url) =>
        Find(url).ShouldNotBeNull().Category.ShouldBe(ExternalCallRefusal.UrlNotAllowed);

    [Fact]
    public void A_hidden_character_is_in_the_hidden_character_category() =>
        Find("a​b").ShouldNotBeNull().Category.ShouldBe(ExternalCallRefusal.HiddenCharacter);

    [Fact]
    public void An_argument_over_the_cap_is_in_the_too_long_category() =>
        Find(new string('a', 11), max: 10).ShouldNotBeNull().Category.ShouldBe(ExternalCallRefusal.ArgumentTooLong);

    [Fact]
    public void An_argument_of_an_unknown_type_is_in_the_unsupported_category() =>
        Find(new Uri("https://learn.microsoft.com")).ShouldNotBeNull().Category.ShouldBe(ExternalCallRefusal.UnsupportedArgument);

    [Fact]
    public void An_acceptable_argument_has_no_problem() =>
        Find("azure service bus").ShouldBeNull();
}
