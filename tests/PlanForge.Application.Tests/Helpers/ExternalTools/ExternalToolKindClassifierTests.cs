using PlanForge.Application.Contracts.Models.Planning;
using PlanForge.Application.Helpers.ExternalTools;

namespace PlanForge.Application.Tests.Helpers.ExternalTools;

public sealed class ExternalToolKindClassifierTests
{
    [Theory]
    [InlineData("MicrosoftLearn_docs_search", ExternalToolKind.Search)]
    [InlineData("MicrosoftLearn_DOCS_SEARCH", ExternalToolKind.Search)]
    [InlineData("MicrosoftLearn_docs_fetch", ExternalToolKind.Fetch)]
    [InlineData("AwsKnowledge_aws___search_documentation", ExternalToolKind.Search)]
    [InlineData("AwsKnowledge_aws___read_documentation", ExternalToolKind.Fetch)]
    [InlineData("AwsKnowledge_aws___list_regions", ExternalToolKind.Other)]
    [InlineData("MicrosoftLearn_code_sample_lookup", ExternalToolKind.Other)]
    [InlineData("search_docs", ExternalToolKind.Other)]
    [InlineData("", ExternalToolKind.Other)]
    public void A_tool_is_classified_by_the_end_of_its_name(string toolName, ExternalToolKind expected)
    {
        ExternalToolKindClassifier.Classify(toolName).ShouldBe(expected);
    }
}
