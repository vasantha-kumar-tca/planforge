using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PlanForge.Infrastructure.Ai;
using PlanForge.Infrastructure.Ai.Middleware;
using PlanForge.Infrastructure.Ai.Options;
using PlanForge.Infrastructure.Tests.Ai;

namespace PlanForge.Infrastructure.Tests.Telemetry;

[Collection(SerialProcessEnvironment.Name)]
public sealed class LlmChatSpanTests : IDisposable
{
    private const string PromptText = "Summarise the confidential tender for the council.";
    private const string CaptureVariable = "OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT";
    private const string AnswerText = "A confidential answer the model wrote.";

    private readonly ActivitySource _testSource = new("PlanForge.Infrastructure.Tests.LlmChat");
    private readonly ActivityListener _listener;
    private readonly List<Activity> _spans = [];

    public LlmChatSpanTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "PlanForge.Llm" or "PlanForge.Infrastructure.Tests.LlmChat",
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
    public async Task The_chat_span_names_the_agent_and_the_model_that_answered()
    {
        using Activity parent = StartParent();

        await CallAsync();

        Activity chat = ChatSpans(parent).ShouldHaveSingleItem();
        chat.GetTagItem(FallbackChatClient.AgentNameTag).ShouldBe(LlmTestKit.AgentName);
        chat.GetTagItem(FallbackChatClient.RequestModelTag).ShouldBe(chat.GetTagItem(FallbackChatClient.ModelTag));
        chat.DisplayName.ShouldBe($"chat {chat.GetTagItem(FallbackChatClient.ModelTag)}");
    }

    [Fact]
    public async Task A_streamed_call_carries_the_same_agent_and_model_tags()
    {
        using Activity parent = StartParent();
        using var handler = new StubHttpHandler(_ => Reply.ChatStream(AnswerText));
        using IChatClient client = NewClient(handler);

        await foreach (ChatResponseUpdate _ in client.GetStreamingResponseAsync(PromptText, cancellationToken: TestContext.Current.CancellationToken))
        {
        }

        Activity chat = ChatSpans(parent).ShouldHaveSingleItem();
        chat.GetTagItem(FallbackChatClient.AgentNameTag).ShouldBe(LlmTestKit.AgentName);
        chat.GetTagItem(FallbackChatClient.RequestModelTag).ShouldNotBeNull();
        chat.DisplayName.ShouldStartWith("chat ");
    }

    [Fact]
    public async Task A_call_that_fails_on_every_endpoint_still_names_its_agent()
    {
        using Activity parent = StartParent();
        using var handler = new StubHttpHandler(_ => Reply.Status(System.Net.HttpStatusCode.InternalServerError));
        using IChatClient client = NewClient(handler);

        await Should.ThrowAsync<LlmCallFailedException>(() => client.GetResponseAsync(PromptText, cancellationToken: TestContext.Current.CancellationToken));

        ChatSpans(parent).ShouldHaveSingleItem().GetTagItem(FallbackChatClient.AgentNameTag).ShouldBe(LlmTestKit.AgentName);
    }

    [Fact]
    public async Task A_provider_error_that_echoes_the_prompt_never_reaches_the_span()
    {
        using Activity parent = StartParent();
        using var handler = new StubHttpHandler(_ => Reply.Status(System.Net.HttpStatusCode.InternalServerError, $"Cannot process: {PromptText}"));
        using IChatClient client = NewClient(handler);

        await Should.ThrowAsync<LlmCallFailedException>(() => client.GetResponseAsync(PromptText, cancellationToken: TestContext.Current.CancellationToken));

        Activity chat = ChatSpans(parent).ShouldHaveSingleItem();
        string everything = string.Join(
            '|',
            chat.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")
                .Concat(chat.Events.SelectMany(e => e.Tags).Select(tag => $"{tag.Key}={tag.Value}"))
                .Append(chat.StatusDescription));
        everything.ShouldNotContain("confidential");
    }

    [Fact]
    public async Task Asking_the_library_to_capture_message_content_through_the_environment_still_exports_no_text()
    {
        string? before = Environment.GetEnvironmentVariable(CaptureVariable);
        Environment.SetEnvironmentVariable(CaptureVariable, "true");
        try
        {
            using Activity parent = StartParent();

            await CallAsync();

            Activity chat = ChatSpans(parent).ShouldHaveSingleItem();
            string everything = string.Join(
                '|',
                chat.TagObjects.Select(tag => $"{tag.Key}={tag.Value}")
                    .Concat(chat.Events.SelectMany(e => e.Tags).Select(tag => $"{tag.Key}={tag.Value}")));
            everything.ShouldNotContain("confidential");
            chat.Events.ShouldBeEmpty();
        }
        finally
        {
            Environment.SetEnvironmentVariable(CaptureVariable, before);
        }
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
            return _spans.Where(span => span.TraceId == parent.TraceId && span.Source.Name == "PlanForge.Llm").ToList();
        }
    }

    private static IChatClient NewClient(StubHttpHandler handler)
    {
        LlmSettings settings = LlmTestKit.NoSdkRetries();
        LlmOptions options = settings.Bind();
        var factory = new LlmChatClientFactory(
            LlmTestKit.Registry(settings, handler), LlmTestKit.OptionsOf(settings), NullLoggerFactory.Instance);
        LlmRouteOptions route = options.Default ?? throw new InvalidOperationException("The settings have no default route.");

        return factory.Create(LlmChatClientFactory.DefaultChainName, LlmTestKit.AgentName, route);
    }

    private static async Task<ChatResponse> CallAsync()
    {
        using var handler = new StubHttpHandler(_ => Reply.Chat(AnswerText));
        using IChatClient client = NewClient(handler);

        return await client.GetResponseAsync(PromptText, cancellationToken: TestContext.Current.CancellationToken);
    }
}
