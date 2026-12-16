using Microsoft.Extensions.Logging.Abstractions;
using PlanForge.Agents.Abstractions.Streaming;
using PlanForge.Agents.ExternalTools;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.ExternalTools;

public sealed class ExternalToolGuardReportTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_successful_call_reports_running_then_done_under_one_call_number()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("text", sink: sink);

        await tool.CallAsync("Azure Service Bus", Token);

        sink.Updates.Select(update => update.Status).ShouldBe([ExternalCallStatus.Running, ExternalCallStatus.Done]);
        sink.Updates.ShouldAllBe(update => update.CallNumber == 1 && update.Target == "Azure Service Bus" && update.Refusal == null);
        sink.Updates[0].AgentName.ShouldBe(GuardedTool.AgentName);
        sink.Updates[0].SourceName.ShouldBe("MicrosoftLearn");
        sink.Updates[0].ToolName.ShouldBe("docs_search");
    }

    [Fact]
    public async Task Calls_are_numbered_from_one_in_order()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("text", sink: sink);

        await tool.CallAsync("a", Token);
        await tool.CallAsync("b", Token);

        sink.Updates.Select(update => update.CallNumber).ShouldBe([1, 1, 2, 2]);
    }

    [Fact]
    public async Task A_refused_url_reports_only_refused_with_its_host_and_never_the_query()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("never", sink: sink);

        await tool.CallAsync("https://example.com/x?token=abc", Token);

        ExternalToolCallUpdate update = sink.Updates.ShouldHaveSingleItem();
        update.Status.ShouldBe(ExternalCallStatus.Refused);
        update.Refusal.ShouldBe(ExternalCallRefusal.UrlNotAllowed);
        update.Target.ShouldBe("example.com");
        tool.Ledger.Calls.ShouldHaveSingleItem().Refusal.ShouldBe(ExternalCallRefusal.UrlNotAllowed);
    }

    [Fact]
    public async Task A_hidden_character_is_refused_with_no_target()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("never", sink: sink);

        await tool.CallAsync("a​b", Token);

        ExternalToolCallUpdate update = sink.Updates.ShouldHaveSingleItem();
        update.Refusal.ShouldBe(ExternalCallRefusal.HiddenCharacter);
        update.Target.ShouldBeNull();
    }

    [Fact]
    public async Task An_argument_over_the_cap_is_refused_as_too_long_with_no_target()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("never", new ExternalToolLimitsOptions { MaxArgumentCharacters = 5 }, sink);

        await tool.CallAsync("abcdef", Token);

        ExternalToolCallUpdate update = sink.Updates.ShouldHaveSingleItem();
        update.Refusal.ShouldBe(ExternalCallRefusal.ArgumentTooLong);
        update.Target.ShouldBeNull();
    }

    [Fact]
    public async Task An_unsupported_argument_is_refused_with_no_target()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("never", sink: sink);

        await tool.CallWithAsync(new Uri("https://learn.microsoft.com"), Token);

        sink.Updates.ShouldHaveSingleItem().Refusal.ShouldBe(ExternalCallRefusal.UnsupportedArgument);
    }

    [Fact]
    public async Task A_call_beyond_the_budget_is_refused_as_budget_used_up()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = GuardedTool.Replying("text", new ExternalToolLimitsOptions { MaxCallsPerStep = 1 }, sink);

        await tool.CallAsync("first", Token);
        await tool.CallAsync("second", Token);

        ExternalToolCallUpdate last = sink.Updates[^1];
        last.Status.ShouldBe(ExternalCallStatus.Refused);
        last.Refusal.ShouldBe(ExternalCallRefusal.BudgetUsedUp);
        last.CallNumber.ShouldBe(2);
        last.Target.ShouldBe("second");
    }

    [Fact]
    public async Task A_server_exception_reports_running_then_failed()
    {
        RecordingCallSink sink = new();
        GuardedTool tool = new((_, _) => throw new HttpRequestException("down"), sink: sink);

        await tool.CallAsync("query", Token);

        sink.Updates.Select(update => update.Status).ShouldBe([ExternalCallStatus.Running, ExternalCallStatus.Failed]);
        tool.Ledger.Calls.ShouldHaveSingleItem().TimedOut.ShouldBeFalse();
    }

    [Fact]
    public async Task A_call_that_takes_too_long_reports_timed_out_and_is_marked_in_the_ledger()
    {
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        RecordingCallSink sink = new();
        GuardedTool tool = new(
            async (_, cancellationToken) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

                return "never";
            },
            new ExternalToolLimitsOptions { CallTimeout = TimeSpan.FromSeconds(20) },
            sink: sink);

        Task<string> pending = tool.CallAsync("query", Token);
        await started.Task.WaitAsync(Token);
        tool.Time.Advance(TimeSpan.FromSeconds(20));
        await pending.WaitAsync(Token);

        sink.Updates.Select(update => update.Status).ShouldBe([ExternalCallStatus.Running, ExternalCallStatus.TimedOut]);
        ExternalToolCallRecord record = tool.Ledger.Calls.ShouldHaveSingleItem();
        record.Outcome.ShouldBe(ExternalCallOutcome.Failed);
        record.TimedOut.ShouldBeTrue();
    }

    [Fact]
    public async Task A_sink_that_throws_is_switched_off_and_the_call_still_returns()
    {
        RecordingCallSink sink = new() { Failure = new InvalidOperationException("display broke") };
        GuardedTool tool = GuardedTool.Replying("text", sink: sink);

        string first = await tool.CallAsync("a", Token);
        string second = await tool.CallAsync("b", Token);

        first.ShouldContain("text");
        second.ShouldContain("text");
        sink.Updates.ShouldHaveSingleItem();
        tool.Ledger.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_sink_that_throws_is_logged_once()
    {
        RecordingCallSink sink = new() { Failure = new InvalidOperationException("display broke") };
        CapturingLogger<ExternalCallReporter> logger = new();
        ExternalCallReporter reporter = new(sink, logger);
        ExternalToolCallUpdate update = new("A", "S", "t", 1, ExternalCallStatus.Running, null, null);

        await reporter.ReportAsync(update, Token);
        await reporter.ReportAsync(update, Token);

        logger.Messages.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Cancellation_in_the_sink_propagates()
    {
        RecordingCallSink sink = new() { Failure = new OperationCanceledException() };
        ExternalCallReporter reporter = new(sink, NullLogger.Instance);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
            await reporter.ReportAsync(new ExternalToolCallUpdate("A", "S", "t", 1, ExternalCallStatus.Running, null, null), Token));
    }

    [Fact]
    public async Task Without_a_sink_nothing_is_reported_and_the_call_works()
    {
        GuardedTool tool = GuardedTool.Replying("text");

        string result = await tool.CallAsync("a", Token);

        result.ShouldContain("text");
    }
}
