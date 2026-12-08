using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ReqMapper.Agents.Abstractions;
using ReqMapper.Agents.Abstractions.Streaming;
using ReqMapper.Agents.Agents;
using ReqMapper.Agents.Agents.SkillAliasSuggester;
using ReqMapper.Agents.ExternalTools;
using ReqMapper.Agents.Tests.TestDoubles;

namespace ReqMapper.Agents.Tests.Agents;

public sealed class AgentStepRunnerStreamingTests
{
    private const string ValidAnswer = """{"groups":[{"canonicalName":".NET","aliases":["C#"]}]}""";
    private static readonly string[] _watched = ["groups.canonicalName"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static AgentStepRunner RunnerWith(TimeProvider time, TimeSpan interval, int maxRepairAttempts = 1) =>
        new(
            Options.Create(new ReqMapperAgentsOptions { MaxRepairAttempts = maxRepairAttempts, StreamedTextInterval = interval }),
            new NoExternalToolSource(),
            time,
            NullLoggerFactory.Instance,
            NullLogger<AgentStepRunner>.Instance);

    private static AgentStep<AliasProposal> StepFor(IChatClient client, IAgentTextSink? sink, IReadOnlyList<string>? fields = null) =>
        new(AgentNames.SkillAliasSuggester, client, "You are a test agent.", "the user message", AgentsJsonContext.Default.AliasProposal)
        {
            StreamedFields = fields ?? _watched,
            TextSink = sink,
        };

    [Fact]
    public async Task Without_a_sink_the_runner_makes_no_streaming_call()
    {
        StreamingChatClient client = StreamingChatClient.Streaming([ValidAnswer]);

        AgentStepResult<AliasProposal> result = await RunnerWith(TimeProvider.System, TimeSpan.Zero).RunAsync(StepFor(client, sink: null), Token);

        result.Succeeded.ShouldBeTrue();
        client.StreamingCalls.ShouldBe(0);
        client.WholeResponseCalls.ShouldBe(1);
    }

    [Fact]
    public async Task A_sink_without_streamed_fields_makes_no_streaming_call()
    {
        StreamingChatClient client = StreamingChatClient.Streaming([ValidAnswer]);

        await RunnerWith(TimeProvider.System, TimeSpan.Zero).RunAsync(StepFor(client, new RecordingTextSink(), fields: []), Token);

        client.StreamingCalls.ShouldBe(0);
        client.WholeResponseCalls.ShouldBe(1);
    }

    [Fact]
    public async Task The_result_is_the_same_with_a_sink_as_without_one()
    {
        RecordingTextSink sink = new();
        AgentStepResult<AliasProposal> streamed = await RunnerWith(TimeProvider.System, TimeSpan.Zero)
            .RunAsync(StepFor(StreamingChatClient.Streaming(StreamingChatClient.Cut(ValidAnswer, 5)), sink), Token);
        AgentStepResult<AliasProposal> whole = await RunnerWith(TimeProvider.System, TimeSpan.Zero)
            .RunAsync(StepFor(StreamingChatClient.Streaming([ValidAnswer]), sink: null), Token);

        streamed.Output.ShouldNotBeNull().Groups.ShouldHaveSingleItem().CanonicalName.ShouldBe(".NET");
        streamed.Output.Groups.Single().Aliases.ShouldBe(whole.Output.ShouldNotBeNull().Groups.Single().Aliases);
        streamed.Problem.ShouldBeNull();
    }

    [Fact]
    public async Task The_watched_text_reaches_the_sink_as_the_whole_line_so_far_and_nothing_else()
    {
        RecordingTextSink sink = new();
        StreamingChatClient client = StreamingChatClient.Streaming(StreamingChatClient.Cut(ValidAnswer, 1));

        await RunnerWith(TimeProvider.System, TimeSpan.Zero).RunAsync(StepFor(client, sink), Token);

        client.StreamingCalls.ShouldBe(1);
        sink.Updates.Select(update => update.Text).ShouldBe([".", ".N", ".NE", ".NET"], ignoreOrder: false);
        sink.Updates.ShouldAllBe(update => update.AgentName == AgentNames.SkillAliasSuggester && update.Attempt == 1 && update.Line == 1);
    }

    [Fact]
    public async Task Updates_are_at_least_one_interval_apart_while_a_line_is_open()
    {
        FakeTimeProvider time = new();
        RecordingTextSink sink = new(time);
        string answer = $$"""{"groups":[{"canonicalName":"{{new string('x', 40)}}","aliases":[]}]}""";
        StreamingChatClient client = StreamingChatClient.Streaming(StreamingChatClient.Cut(answer, 1));
        client.AfterChunk = _ => time.Advance(TimeSpan.FromMilliseconds(100));

        await RunnerWith(time, TimeSpan.FromMilliseconds(250)).RunAsync(StepFor(client, sink), Token);

        sink.Updates.Count.ShouldBeGreaterThan(2);
        sink.Updates.Count.ShouldBeLessThan(40);
        sink.ReceivedAt.Zip(sink.ReceivedAt.Skip(1), (first, second) => second - first)
            .Take(sink.ReceivedAt.Count - 2)
            .ShouldAllBe(gap => gap >= TimeSpan.FromMilliseconds(250));
        sink.Updates[^1].Text.ShouldBe(new string('x', 40));
    }

    [Fact]
    public async Task A_line_is_sent_at_once_when_its_string_closes_even_inside_the_interval()
    {
        FakeTimeProvider time = new();
        RecordingTextSink sink = new(time);
        StreamingChatClient client = StreamingChatClient.Streaming(["""{"groups":[{"canonicalName":"A""", "B", "C\"", ""","aliases":[]}]}"""]);

        await RunnerWith(time, TimeSpan.FromHours(1)).RunAsync(StepFor(client, sink), Token);

        sink.Updates.Select(update => update.Text).ShouldBe(["A", "ABC"]);
    }

    [Fact]
    public async Task A_repair_attempt_raises_the_attempt_number_of_its_lines()
    {
        RecordingTextSink sink = new();
        const string Unusable = """{"groups":[{"canonicalName":"First"}]}""";
        const string Usable = """{"groups":[{"canonicalName":"Second","aliases":[]}]}""";
        StreamingChatClient client = StreamingChatClient.Streaming(StreamingChatClient.Cut(Unusable, 6), StreamingChatClient.Cut(Usable, 6));

        AgentStepResult<AliasProposal> result = await RunnerWith(TimeProvider.System, TimeSpan.Zero).RunAsync(StepFor(client, sink), Token);

        result.Succeeded.ShouldBeTrue();
        sink.Updates.Where(update => update.Attempt == 1).Last().Text.ShouldBe("First");
        sink.Updates.Where(update => update.Attempt == 2).Last().Text.ShouldBe("Second");
        sink.Updates.Select(update => update.Attempt).Distinct().ShouldBe([1, 2]);
    }

    [Fact]
    public async Task A_sink_that_throws_never_fails_the_step_and_stops_receiving()
    {
        RecordingTextSink sink = new() { Failure = new InvalidOperationException("sink down") };
        StreamingChatClient client = StreamingChatClient.Streaming(StreamingChatClient.Cut(ValidAnswer, 3));

        AgentStepResult<AliasProposal> result = await RunnerWith(TimeProvider.System, TimeSpan.Zero).RunAsync(StepFor(client, sink), Token);

        result.Succeeded.ShouldBeTrue();
        sink.Updates.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_model_failure_while_streaming_reaches_the_caller()
    {
        StreamingChatClient client = new();

        await Should.ThrowAsync<InvalidOperationException>(
            () => RunnerWith(TimeProvider.System, TimeSpan.Zero).RunAsync(StepFor(client, new RecordingTextSink()), Token));
    }

}
