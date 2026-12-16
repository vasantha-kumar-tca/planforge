using System.Text.Json;
using Microsoft.Extensions.AI;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.ExternalTools;

namespace PlanForge.Agents.Tests.ExternalTools;

public sealed class ExternalCallTargetTests
{
    private const int Max = 80;

    private static string? Build(object? argument, ExternalCallRefusal? refusal = null, int max = Max) =>
        ExternalCallTarget.Build(new AIFunctionArguments { ["query"] = argument }, refusal, max);

    [Theory]
    [InlineData("https://learn.microsoft.com/azure/service-bus?view=x&a=b", "learn.microsoft.com/azure/service-bus")]
    [InlineData("https://learn.microsoft.com/azure/service-bus#section", "learn.microsoft.com/azure/service-bus")]
    [InlineData("https://user:secret@learn.microsoft.com/azure", "learn.microsoft.com/azure")]
    [InlineData("https://learn.microsoft.com:443/azure", "learn.microsoft.com/azure")]
    [InlineData("https://learn.microsoft.com/", "learn.microsoft.com")]
    [InlineData("https://learn.microsoft.com", "learn.microsoft.com")]
    public void A_url_shows_its_host_and_path_without_query_fragment_user_info_or_port(string url, string expected)
    {
        Build(url).ShouldBe(expected);
    }

    [Fact]
    public void A_search_phrase_shows_as_written_with_white_space_collapsed()
    {
        Build("  Azure   Service  Bus ").ShouldBe("Azure Service Bus");
    }

    [Theory]
    [InlineData("learn.microsoft.com/x?token=abc", "learn.microsoft.com/x")]
    [InlineData("learn.microsoft.com/x#secret", "learn.microsoft.com/x")]
    [InlineData("learn.microsoft.com?token=abc", "learn.microsoft.com")]
    [InlineData("http://learn.microsoft.com/x?token=abc", "http://learn.microsoft.com/x")]
    [InlineData("see learn.microsoft.com/x?token=abc now", "see learn.microsoft.com/x now")]
    public void A_url_like_phrase_without_https_loses_its_query_and_fragment(string phrase, string expected)
    {
        Build(phrase).ShouldBe(expected);
    }

    [Theory]
    [InlineData("What is Azure Service Bus?", "What is Azure Service Bus?")]
    [InlineData("version 1.2? or C# 12", "version 1.2? or C# 12")]
    public void A_phrase_that_is_not_url_like_keeps_its_question_mark_and_hash(string phrase, string expected)
    {
        Build(phrase).ShouldBe(expected);
    }

    [Fact]
    public void Control_and_bidi_characters_are_removed_from_the_phrase()
    {
        Build("Azure‮ Service​ Bus\u0007").ShouldBe("Azure Service Bus");
    }

    [Fact]
    public void A_phrase_of_exactly_the_cap_is_kept_and_one_character_more_is_cut_to_the_cap_with_an_ellipsis()
    {
        string atCap = new('a', Max);
        string over = new('a', Max + 1);

        Build(atCap).ShouldBe(atCap);
        string cut = Build(over).ShouldNotBeNull();
        cut.Length.ShouldBe(Max);
        cut.ShouldEndWith("…");
    }

    [Fact]
    public void The_first_string_argument_is_used_also_when_it_comes_from_json()
    {
        using JsonDocument document = JsonDocument.Parse("\"service bus\"");

        Build(document.RootElement.Clone()).ShouldBe("service bus");
    }

    [Fact]
    public void A_call_without_a_string_argument_has_no_target()
    {
        Build(42).ShouldBeNull();
        Build("   ").ShouldBeNull();
    }

    [Theory]
    [InlineData(ExternalCallRefusal.HiddenCharacter)]
    [InlineData(ExternalCallRefusal.ArgumentTooLong)]
    [InlineData(ExternalCallRefusal.UnsupportedArgument)]
    public void A_refusal_of_the_arguments_shows_no_target(ExternalCallRefusal refusal)
    {
        Build("Azure Service Bus", refusal).ShouldBeNull();
    }

    [Fact]
    public void A_url_that_is_not_allowed_shows_only_its_host()
    {
        Build("https://example.com/secret/path?token=1", ExternalCallRefusal.UrlNotAllowed).ShouldBe("example.com");
    }

    [Fact]
    public void A_refused_url_that_cannot_be_read_shows_no_target()
    {
        Build("https://[bad", ExternalCallRefusal.UrlNotAllowed).ShouldBeNull();
    }

    [Fact]
    public void An_exhausted_budget_still_shows_the_phrase()
    {
        Build("Azure Service Bus", ExternalCallRefusal.BudgetUsedUp).ShouldBe("Azure Service Bus");
    }
}
