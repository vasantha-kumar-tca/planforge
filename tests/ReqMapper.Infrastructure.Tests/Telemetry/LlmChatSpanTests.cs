using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;
using ReqMapper.Infrastructure.Tests.Ai;

namespace ReqMapper.Infrastructure.Tests.Telemetry;

public sealed class LlmChatSpanTests : IDisposable
{
    private const string PromptText = "Summarise the confidential tender for the council.";
    private const string AnswerText = "A confidential answer the model wrote.";

    private readonly ActivitySource _testSource = new("ReqMapper.Infrastructure.Tests.LlmChat");
    private readonly ActivityListener _listener;
    private readonly List<Activity> _spans = [];

    public LlmChatSpanTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "ReqMapper.Llm" or "ReqMapper.Infrastructure.Tests.LlmChat",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = span =>
            {
                lock (_spans)
                {
                    _spans.Add(span);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    [Fact]
    public async Task An_agent_call_is_one_chat_span_with_the_model_the_tokens_and_the_chain()
    {
        using Activity parent = StartParent();

        await CallAsync();

        Activity chat = ChatSpans(parent).ShouldHaveSingleItem();
        chat.GetTagItem("gen_ai.response.model").ShouldNotBeNull();
        chat.GetTagItem("gen_ai.usage.input_tokens").ShouldBe(1);
        chat.GetTagItem("gen_ai.usage.output_tokens").ShouldBe(1);
        chat.GetTagItem(FallbackChatClient.ChainTag).ShouldBe(LlmChatClientFactory.DefaultChainName);
        chat.GetTagItem(FallbackChatClient.ModelTag).ShouldNotBeNull();
    }

    [Fact]
    public async Task The_chat_span_is_named_chat_only_because_the_model_is_known_after_the_chain_answers()
    {
        using Activity parent = StartParent();

        await CallAsync();

        ChatSpans(parent).ShouldHaveSingleItem().OperationName.ShouldBe("chat");
    }

    [Fact]
    public async Task The_chat_span_never_holds_the_prompt_the_answer_or_the_key()
    {
        using Activity parent = StartParent();

        await CallAsync();

        Activity chat = ChatSpans(parent).ShouldHaveSingleItem();
        string everything = string.Join(
            '|',
            chat.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")
                .Concat(chat.Events.SelectMany(e => e.Tags).Select(tag => $"{tag.Key}={tag.Value}")));
        everything.ShouldNotContain("confidential");
        everything.ShouldNotContain(LlmSettings.PrimaryKey);
    }

    [Fact]
    public async Task Without_a_listener_the_call_still_answers()
    {
        _listener.Dispose();

        ChatResponse response = await CallAsync();

        response.Text.ShouldBe(AnswerText);
    }

    public void Dispose()
    {
        _listener.Dispose();
        _testSource.Dispose();
    }

    private Activity StartParent() =>
        _testSource.StartActivity("test.parent") ?? throw new InvalidOperationException("The test listener did not sample the parent span.");

    private List<Activity> ChatSpans(Activity parent)
    {
        lock (_spans)
        {
            return _spans.Where(span => span.TraceId == parent.TraceId && span.Source.Name == "ReqMapper.Llm").ToList();
        }
    }

    private static async Task<ChatResponse> CallAsync()
    {
        LlmSettings settings = LlmTestKit.NoSdkRetries();
        using var handler = new StubHttpHandler(_ => Reply.Chat(AnswerText));
        LlmOptions options = settings.Bind();
        var factory = new LlmChatClientFactory(
            LlmTestKit.Registry(settings, handler), LlmTestKit.OptionsOf(settings), NullLoggerFactory.Instance);
        LlmRouteOptions route = options.Default ?? throw new InvalidOperationException("The settings have no default route.");
        using IChatClient client = factory.Create(LlmChatClientFactory.DefaultChainName, route);

        return await client.GetResponseAsync(PromptText, cancellationToken: TestContext.Current.CancellationToken);
    }
}
