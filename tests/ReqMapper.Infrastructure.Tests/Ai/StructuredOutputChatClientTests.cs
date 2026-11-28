using System.Text.Json;
using Microsoft.Extensions.AI;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Middleware;
using ReqMapper.Infrastructure.Ai.Options;

namespace ReqMapper.Infrastructure.Tests.Ai;

/// <summary>The structured-output adapter over a fake <see cref="IChatClient"/> that records what reaches the endpoint.</summary>
public sealed class StructuredOutputChatClientTests
{
    private const string SchemaJson = """{"type":"object","properties":{"groups":{"type":"array"}}}""";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ChatOptions SchemaRequest() => new()
    {
        ResponseFormat = ChatResponseFormat.ForJsonSchema(JsonElement.Parse(SchemaJson), "AliasProposal"),
        Temperature = 0.2f,
    };

    private static List<ChatMessage> Conversation() =>
    [
        new(ChatRole.System, "You group skills."),
        new(ChatRole.User, "<skills>C#</skills>"),
    ];

    private static async Task<RecordingChatClient> SendAsync(
        StructuredOutputSupport support, List<ChatMessage> messages, ChatOptions? options, RecordingChatClient? recorder = null)
    {
        RecordingChatClient inner = recorder ?? new RecordingChatClient("{}");
        using var client = new StructuredOutputChatClient(inner, support);

        await client.GetResponseAsync(messages, options, Cancellation);

        return inner;
    }

    [Fact]
    public async Task A_json_schema_endpoint_receives_the_request_unchanged()
    {
        ChatOptions options = SchemaRequest();
        List<ChatMessage> messages = Conversation();

        RecordingChatClient inner = await SendAsync(StructuredOutputSupport.JsonSchema, messages, options);

        inner.Options.ShouldBeSameAs(options);
        inner.Messages.ShouldBe(messages);
        inner.Options?.ResponseFormat.ShouldBeOfType<ChatResponseFormatJson>().Schema.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_json_object_endpoint_gets_json_mode_without_the_schema_in_the_format()
    {
        RecordingChatClient inner = await SendAsync(StructuredOutputSupport.JsonObject, Conversation(), SchemaRequest());

        ChatResponseFormatJson format = inner.Options?.ResponseFormat.ShouldBeOfType<ChatResponseFormatJson>() ?? throw new InvalidOperationException();
        format.Schema.ShouldBeNull();
    }

    [Fact]
    public async Task A_json_object_endpoint_gets_the_schema_in_the_system_message()
    {
        RecordingChatClient inner = await SendAsync(StructuredOutputSupport.JsonObject, Conversation(), SchemaRequest());

        ChatMessage system = inner.Messages.Single(message => message.Role == ChatRole.System);
        system.Text.ShouldStartWith("You group skills.");
        system.Text.ShouldContain(SchemaJson);
    }

    [Fact]
    public async Task An_endpoint_without_structured_output_gets_no_response_format()
    {
        RecordingChatClient inner = await SendAsync(StructuredOutputSupport.None, Conversation(), SchemaRequest());

        inner.Options.ShouldNotBeNull();
        inner.Options.ResponseFormat.ShouldBeNull();
    }

    [Fact]
    public async Task An_endpoint_without_structured_output_gets_the_schema_in_the_system_message()
    {
        RecordingChatClient inner = await SendAsync(StructuredOutputSupport.None, Conversation(), SchemaRequest());

        inner.Messages.Single(message => message.Role == ChatRole.System).Text.ShouldContain(SchemaJson);
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task The_user_message_and_other_options_are_kept(StructuredOutputSupport support)
    {
        RecordingChatClient inner = await SendAsync(support, Conversation(), SchemaRequest());

        inner.Messages.Single(message => message.Role == ChatRole.User).Text.ShouldBe("<skills>C#</skills>");
        inner.Options?.Temperature.ShouldBe(0.2f);
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task A_request_without_a_system_message_gets_one_with_the_schema_first(StructuredOutputSupport support)
    {
        List<ChatMessage> messages = [new(ChatRole.User, "hello")];

        RecordingChatClient inner = await SendAsync(support, messages, SchemaRequest());

        inner.Messages.Count.ShouldBe(2);
        inner.Messages[0].Role.ShouldBe(ChatRole.System);
        inner.Messages[0].Text.ShouldContain(SchemaJson);
        inner.Messages[1].Text.ShouldBe("hello");
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task The_callers_options_and_messages_are_not_changed(StructuredOutputSupport support)
    {
        ChatOptions options = SchemaRequest();
        ChatResponseFormat? originalFormat = options.ResponseFormat;
        List<ChatMessage> messages = Conversation();

        await SendAsync(support, messages, options);

        options.ResponseFormat.ShouldBeSameAs(originalFormat);
        messages.Count.ShouldBe(2);
        messages[0].Text.ShouldBe("You group skills.");
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task A_request_without_options_passes_through(StructuredOutputSupport support)
    {
        RecordingChatClient inner = await SendAsync(support, Conversation(), options: null);

        inner.Options.ShouldBeNull();
        inner.Messages.Single(message => message.Role == ChatRole.System).Text.ShouldBe("You group skills.");
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task A_request_that_does_not_ask_for_json_passes_through_unchanged(StructuredOutputSupport support)
    {
        var options = new ChatOptions { ResponseFormat = ChatResponseFormat.Text };

        RecordingChatClient inner = await SendAsync(support, Conversation(), options);

        inner.Options.ShouldBeSameAs(options);
    }

    [Fact]
    public async Task A_json_object_request_without_a_schema_keeps_json_mode_and_the_messages()
    {
        var options = new ChatOptions { ResponseFormat = ChatResponseFormat.Json };

        RecordingChatClient inner = await SendAsync(StructuredOutputSupport.JsonObject, Conversation(), options);

        inner.Options?.ResponseFormat.ShouldBeSameAs(ChatResponseFormat.Json);
        inner.Messages.Single(message => message.Role == ChatRole.System).Text.ShouldBe("You group skills.");
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonSchema)]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task A_blank_response_is_passed_through_without_a_retry(StructuredOutputSupport support)
    {
        var inner = new RecordingChatClient(string.Empty);
        using var client = new StructuredOutputChatClient(inner, support);

        ChatResponse response = await client.GetResponseAsync(Conversation(), SchemaRequest(), Cancellation);

        response.Text.ShouldBeEmpty();
        inner.CallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonSchema)]
    [InlineData(StructuredOutputSupport.JsonObject)]
    [InlineData(StructuredOutputSupport.None)]
    public async Task A_response_that_is_not_json_is_passed_through_unparsed(StructuredOutputSupport support)
    {
        var inner = new RecordingChatClient("this is not json");
        using var client = new StructuredOutputChatClient(inner, support);

        ChatResponse response = await client.GetResponseAsync(Conversation(), SchemaRequest(), Cancellation);

        response.Text.ShouldBe("this is not json");
    }

    [Fact]
    public async Task A_streaming_request_is_adapted_the_same_way()
    {
        var inner = new RecordingChatClient("{}");
        using var client = new StructuredOutputChatClient(inner, StructuredOutputSupport.None);

        await foreach (ChatResponseUpdate unused in client.GetStreamingResponseAsync(Conversation(), SchemaRequest(), Cancellation))
        {
            unused.ShouldNotBeNull();
        }

        inner.Options?.ResponseFormat.ShouldBeNull();
        inner.Messages.Single(message => message.Role == ChatRole.System).Text.ShouldContain(SchemaJson);
    }

    [Theory]
    [InlineData(StructuredOutputSupport.JsonSchema, "\"response_format\":{\"type\":\"json_schema\"")]
    [InlineData(StructuredOutputSupport.JsonObject, "\"response_format\":{\"type\":\"json_object\"}")]
    public async Task Each_endpoint_sends_the_format_its_capability_allows(StructuredOutputSupport support, string expectedOnTheWire)
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Endpoints:Primary:StructuredOutput", support.ToString());
        var network = new StubHttpHandler(_ => Reply.Chat("{}"));
        LlmChainEntry primary = LlmTestKit.Registry(settings, network).BuildChain(settings.Bind().Default ?? throw new InvalidOperationException())[0];

        await primary.Client.GetResponseAsync(Conversation(), SchemaRequest(), Cancellation);

        network.Requests.Single().Body.ShouldContain(expectedOnTheWire);
    }

    [Fact]
    public async Task An_endpoint_without_structured_output_sends_no_response_format_and_the_schema_in_the_system_message()
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Endpoints:Primary:StructuredOutput", nameof(StructuredOutputSupport.None));
        var network = new StubHttpHandler(_ => Reply.Chat("{}"));
        LlmChainEntry primary = LlmTestKit.Registry(settings, network).BuildChain(settings.Bind().Default ?? throw new InvalidOperationException())[0];

        await primary.Client.GetResponseAsync(Conversation(), SchemaRequest(), Cancellation);

        string body = network.Requests.Single().Body;
        body.ShouldNotContain("response_format");
        body.ShouldContain("You group skills.");
        body.ShouldContain("properties");
    }

    /// <summary>Answers with canned text and keeps what it was asked.</summary>
    private sealed class RecordingChatClient(string answer) : IChatClient
    {
        public int CallCount { get; private set; }

        public IReadOnlyList<ChatMessage> Messages { get; private set; } = [];

        public ChatOptions? Options { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Record(messages, options);

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Record(messages, options);
            await Task.CompletedTask;

            yield return new ChatResponseUpdate(ChatRole.Assistant, answer);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
            // Nothing to release: the fake holds only what it recorded.
        }

        private void Record(IEnumerable<ChatMessage> messages, ChatOptions? options)
        {
            CallCount++;
            Messages = [.. messages];
            Options = options;
        }
    }
}
