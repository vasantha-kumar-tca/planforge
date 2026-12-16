using System.Diagnostics;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.ExternalTools;

/// <summary>The span of one external tool call: source, tool, argument length and outcome, never the arguments or the result.</summary>
public sealed class ExternalToolTracingTests
{
    private const string Call = "planforge.external_tool.call";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<Activity> SpanOfAsync(GuardedTool tool, string query)
    {
        using ActivityRecorder recorder = new();
        using Activity parent = recorder.StartParent();

        await tool.CallAsync(query, Token);

        return recorder.Spans.Single(span => span.OperationName == Call);
    }

    [Fact]
    public async Task A_succeeded_call_has_source_tool_argument_length_and_outcome()
    {
        Activity span = await SpanOfAsync(GuardedTool.Replying("The answer text."), "asp.net");

        span.GetTagItem("external_tool.source").ShouldBe("MicrosoftLearn");
        span.GetTagItem("external_tool.name").ShouldBe("docs_search");
        span.GetTagItem("external_tool.argument_length").ShouldBe(7);
        span.GetTagItem("external_tool.outcome").ShouldBe("Succeeded");
        span.TagObjects.Select(tag => tag.Value?.ToString()).ShouldNotContain(value => value != null && (value.Contains("asp.net") || value.Contains("answer")));
    }

    [Fact]
    public async Task A_rejected_call_is_tagged_rejected()
    {
        Activity span = await SpanOfAsync(GuardedTool.Replying("ok"), new string('x', 5000));

        span.GetTagItem("external_tool.outcome").ShouldBe("Rejected");
        span.GetTagItem("external_tool.argument_length").ShouldBe(5000);
    }

    [Fact]
    public async Task A_failed_call_is_an_error_span_with_a_fixed_description()
    {
        GuardedTool tool = new((_, _) => throw new InvalidOperationException("secret server detail"));

        Activity span = await SpanOfAsync(tool, "q");

        span.GetTagItem("external_tool.outcome").ShouldBe("Failed");
        span.Status.ShouldBe(ActivityStatusCode.Error);
        span.StatusDescription.ShouldNotBeNull().ShouldNotContain("secret");
    }
}
