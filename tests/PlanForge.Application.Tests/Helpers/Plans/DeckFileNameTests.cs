using PlanForge.Agents.Abstractions.Presentation;
using PlanForge.Application.Helpers.Plans;

namespace PlanForge.Application.Tests.Helpers.Plans;

public sealed class DeckFileNameTests
{
    [Theory]
    [InlineData("Billing rewrite", 3, DeckTone.Executive, "billing-rewrite-v3-executive.pptx")]
    [InlineData("Billing rewrite", 1, DeckTone.Technical, "billing-rewrite-v1-technical.pptx")]
    [InlineData("  Harbourview: Q4 / 2026 !!  ", 2, DeckTone.Executive, "harbourview-q4-2026-v2-executive.pptx")]
    [InlineData("Café Müller", 1, DeckTone.Technical, "caf-m-ller-v1-technical.pptx")]
    public void The_name_is_the_slug_the_version_and_the_tone(string project, int version, DeckTone tone, string expected)
    {
        DeckFileName.Of(project, version, tone).ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    [InlineData("日本語")]
    public void A_project_name_without_letters_or_digits_is_called_plan(string project)
    {
        DeckFileName.Of(project, 1, DeckTone.Executive).ShouldBe("plan-v1-executive.pptx");
    }

    [Fact]
    public void A_long_name_is_cut_to_sixty_characters_without_a_trailing_dash()
    {
        string project = new string('a', 59) + " bbbbbb";

        string name = DeckFileName.Of(project, 4, DeckTone.Technical);

        name.ShouldBe(new string('a', 59) + "-v4-technical.pptx");
    }
}
