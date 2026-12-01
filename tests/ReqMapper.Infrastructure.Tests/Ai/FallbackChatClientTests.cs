using System.ClientModel;
using System.Net;
using Microsoft.Extensions.AI;
using ReqMapper.Infrastructure.Ai;
using ReqMapper.Infrastructure.Ai.Middleware;

namespace ReqMapper.Infrastructure.Tests.Ai;

/// <summary>
/// The fallback client over the real OpenAI SDK clients and a fake network, so the transient rules are checked
/// against what the SDK really throws. The SDK's own retries are off (<see cref="LlmTestKit.NoSdkRetries"/>)
/// unless a test is about them.
/// </summary>
public sealed class FallbackChatClientTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static StubHttpHandler Network(Func<string, HttpResponseMessage> perHost) =>
        new(request => perHost(request.RequestUri?.Host ?? string.Empty));

    private static async Task<ChatResponse> AskAsync(FallbackChatClient client, ChatOptions? options = null) =>
        await client.GetResponseAsync("hello", options, Cancellation);

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task A_transient_status_moves_on_to_the_next_endpoint(HttpStatusCode status)
    {
        StubHttpHandler network = Network(host => host == LlmTestKit.PrimaryHost ? Reply.Status(status) : Reply.Chat("from the secondary"));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmTestKit.NoSdkRetries(), network);

        ChatResponse response = await AskAsync(client);

        response.Text.ShouldBe("from the secondary");
        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(1);
        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
    }

    [Fact]
    public async Task A_connection_error_moves_on_to_the_next_endpoint()
    {
        var network = new StubHttpHandler(request => request.RequestUri?.Host == LlmTestKit.PrimaryHost
            ? throw new HttpRequestException("connection refused")
            : Reply.Chat("from the secondary"));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmTestKit.NoSdkRetries(), network);

        (await AskAsync(client)).Text.ShouldBe("from the secondary");
    }

    [Fact]
    public async Task An_attempt_that_exceeds_the_attempt_timeout_moves_on_to_the_next_endpoint()
    {
        LlmSettings settings = LlmTestKit.NoSdkRetries().With("Llm:Resilience:AttemptTimeout", "00:00:00.300");
        var network = new StubHttpHandler(async (request, token) =>
        {
            if (request.RequestUri?.Host == LlmTestKit.PrimaryHost)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }

            return Reply.Chat("from the secondary");
        });
        FallbackChatClient client = LlmTestKit.DefaultChain(settings, network);

        (await AskAsync(client)).Text.ShouldBe("from the secondary");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task A_status_that_is_not_transient_propagates_at_once_and_the_next_endpoint_is_never_called(HttpStatusCode status)
    {
        StubHttpHandler network = Network(host => host == LlmTestKit.PrimaryHost ? Reply.Status(status) : Reply.Chat("never"));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmTestKit.NoSdkRetries(), network);

        ClientResultException error = await Should.ThrowAsync<ClientResultException>(async () => await AskAsync(client));

        error.Status.ShouldBe((int)status);
        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task Caller_cancellation_propagates_without_falling_back()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var network = new StubHttpHandler(async (_, token) =>
        {
            await cancellation.CancelAsync();
            token.ThrowIfCancellationRequested();
            return Reply.Chat("never");
        });
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmTestKit.NoSdkRetries(), network);

        await Should.ThrowAsync<OperationCanceledException>(async () => await client.GetResponseAsync("hello", null, cancellation.Token));

        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task Blank_content_is_retried_on_the_same_endpoint_exactly_the_configured_number_of_times_then_the_next_endpoint_answers()
    {
        LlmSettings settings = LlmSettings.Valid().With("Llm:Resilience:MaxRetriesPerEndpoint", "2");
        StubHttpHandler network = Network(host => host == LlmTestKit.PrimaryHost ? Reply.Chat("  ") : Reply.Chat("from the secondary"));
        FallbackChatClient client = LlmTestKit.DefaultChain(settings, network);

        ChatResponse response = await AskAsync(client);

        response.Text.ShouldBe("from the secondary");
        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(3);
        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
    }

    [Fact]
    public async Task A_non_blank_answer_during_the_blank_retries_stops_them()
    {
        int primaryCalls = 0;
        StubHttpHandler network = Network(host => host == LlmTestKit.PrimaryHost && ++primaryCalls == 1 ? Reply.Chat(string.Empty) : Reply.Chat("second try"));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmSettings.Valid(), network);

        (await AskAsync(client)).Text.ShouldBe("second try");
        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(2);
        network.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task A_chain_that_only_returns_blank_content_fails_with_a_clear_message()
    {
        var network = new StubHttpHandler(_ => Reply.Chat(string.Empty));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmSettings.Valid().With("Llm:Resilience:MaxRetriesPerEndpoint", "1"), network);

        LlmChainException error = await Should.ThrowAsync<LlmChainException>(async () => await AskAsync(client));

        error.Message.ShouldContain("Reasoning");
        error.Message.ShouldContain(LlmTestKit.AgentName);
        network.Requests.Count.ShouldBe(4);
    }

    [Fact]
    public async Task A_request_with_tools_skips_profiles_without_tool_calling()
    {
        LlmSettings settings = LlmTestKit.NoSdkRetries().With("Llm:Models:Fast:ToolCalling", "false");
        var network = new StubHttpHandler(_ => Reply.Chat("from the secondary"));
        FallbackChatClient client = LlmTestKit.DefaultChain(settings, network);
        var options = new ChatOptions { Tools = [AIFunctionFactory.Create(() => "ok", "a_tool")] };

        (await AskAsync(client, options)).Text.ShouldBe("from the secondary");
        network.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task A_request_with_tools_and_no_tool_calling_profile_fails_naming_the_agent()
    {
        LlmSettings settings = LlmSettings.Valid()
            .With("Llm:Models:Fast:ToolCalling", "false")
            .With("Llm:Models:Reasoning:ToolCalling", "false");
        var network = new StubHttpHandler(_ => Reply.Chat("never"));
        FallbackChatClient client = LlmTestKit.DefaultChain(settings, network);
        var options = new ChatOptions { Tools = [AIFunctionFactory.Create(() => "ok", "a_tool")] };

        LlmChainException error = await Should.ThrowAsync<LlmChainException>(async () => await AskAsync(client, options));

        error.Message.ShouldContain(LlmTestKit.AgentName);
        network.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_request_without_tools_may_use_profiles_without_tool_calling()
    {
        LlmSettings settings = LlmTestKit.NoSdkRetries().With("Llm:Models:Fast:ToolCalling", "false");
        var network = new StubHttpHandler(_ => Reply.Chat("from the primary"));
        FallbackChatClient client = LlmTestKit.DefaultChain(settings, network);

        (await AskAsync(client)).Text.ShouldBe("from the primary");
    }

    [Fact]
    public async Task When_the_whole_chain_fails_the_last_error_is_thrown()
    {
        StubHttpHandler network = Network(host => host == LlmTestKit.PrimaryHost
            ? Reply.Status(HttpStatusCode.BadGateway)
            : Reply.Status(HttpStatusCode.GatewayTimeout));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmTestKit.NoSdkRetries(), network);

        ClientResultException error = await Should.ThrowAsync<ClientResultException>(async () => await AskAsync(client));

        error.Status.ShouldBe((int)HttpStatusCode.GatewayTimeout);
    }

    [Fact]
    public async Task The_attempts_are_logged_without_keys_prompts_or_response_bodies()
    {
        var logger = new CapturingLogger<FallbackChatClient>();
        StubHttpHandler network = Network(host => host == LlmTestKit.PrimaryHost ? Reply.Status(HttpStatusCode.ServiceUnavailable) : Reply.Chat("ok"));
        FallbackChatClient client = LlmTestKit.DefaultChain(LlmTestKit.NoSdkRetries(), network, logger);

        await client.GetResponseAsync("a prompt that must not be logged", null, Cancellation);

        string log = string.Join('\n', logger.Entries.Select(entry => entry.Message));
        log.ShouldContain("Fast");
        log.ShouldContain("Primary");
        log.ShouldContain("Reasoning");
        log.ShouldContain("Secondary");
        log.ShouldContain("HTTP status 503");
        log.ShouldNotContain(LlmSettings.PrimaryKey);
        log.ShouldNotContain("a prompt that must not be logged");
        log.ShouldNotContain("secret body");
    }
}
