using PlanForge.Application.Helpers.ExternalTools;

namespace PlanForge.Application.Tests.Helpers.ExternalTools;

public sealed class DisplayNameFormatterTests
{
    [Theory]
    [InlineData("MicrosoftLearn", "Microsoft Learn")]
    [InlineData("SolutionArchitect", "Solution Architect")]
    [InlineData("GapRiskReviewer", "Gap & Risk Reviewer")]
    [InlineData("AwsKnowledge", "AWS Knowledge")]
    [InlineData("Docs", "Docs")]
    public void A_technical_name_becomes_the_name_people_read(string name, string expected)
    {
        DisplayNameFormatter.Format(name).ShouldBe(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_blank_name_is_rejected(string name)
    {
        Should.Throw<ArgumentException>(() => DisplayNameFormatter.Format(name));
    }
}
