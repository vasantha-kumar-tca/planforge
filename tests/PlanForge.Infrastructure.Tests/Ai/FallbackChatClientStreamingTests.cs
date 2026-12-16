using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PlanForge.Infrastructure.Ai;
using PlanForge.Infrastructure.Ai.Middleware;

namespace PlanForge.Infrastructure.Tests.Ai;

/// <summary>Streaming through the fallback client, with scripted clients so each stream's failure point is exact.</summary>
public sealed class FallbackChatClientStreamingTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static FallbackChatClient Chain(params ScriptedChatClient[] clients) =>
        new(
            LlmChatClientFactory.DefaultChainName,
            LlmTestKit.AgentName,
            [.. clients.Select((client, position) => new LlmChainEntry($"Profile{position}", $"Endpoint{position}", "model", ToolCalling: true, client))],
            maxBlankRetriesPerEndpoint: 2,
            NullLogger<FallbackChatClient>.Instance);

    private static async Task<List<string>> ReadAsync(FallbackChatClient client)
    {
        List<string> texts = [];
        await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("hello", null, Cancellation))
        {
            texts.Add(update.Text);
        }

        return texts;
    }

    [Fact]
    public async Task A_stream_that_fails_transiently_before_its_first_update_falls_back_to_the_next_endpoint()
    {
        var failing = ScriptedChatClient.StreamFailingBeforeFirstUpdate(new HttpRequestException("connection reset"));
        var healthy = ScriptedChatClient.Stream("one", "two");

        List<string> texts = await ReadAsync(Chain(failing, healthy));

        texts.ShouldBe(["one", "two"]);
        failing.StreamCalls.ShouldBe(1);
    }

    [Fact]
    public async Task A_stream_that_fails_after_its_first_update_surfaces_the_error_without_falling_back()
    {
        var failingMidway = ScriptedChatClient.StreamFailingAfter("first", new HttpRequestException("connection reset"));
        var healthy = ScriptedChatClient.Stream("never");
        FallbackChatClient client = Chain(failingMidway, healthy);
        List<string> received = [];

        await Should.ThrowAsync<HttpRequestException>(async () =>
        {
            await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("hello", null, Cancellation))
            {
                received.Add(update.Text);
            }
        });

        received.ShouldBe(["first"]);
        healthy.StreamCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Caller_cancellation_of_a_stream_propagates_without_falling_back()
    {
        var cancelled = ScriptedChatClient.StreamFailingBeforeFirstUpdate(new OperationCanceledException());
        var healthy = ScriptedChatClient.Stream("never");
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        FallbackChatClient client = Chain(cancelled, healthy);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("hello", null, source.Token))
            {
                _ = update;
            }
        });

        healthy.StreamCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_stream_that_fails_with_a_status_that_is_not_transient_propagates_at_once()
    {
        var rejected = ScriptedChatClient.StreamFailingBeforeFirstUpdate(new InvalidOperationException("not an endpoint failure"));
        var healthy = ScriptedChatClient.Stream("never");

        await Should.ThrowAsync<InvalidOperationException>(async () => await ReadAsync(Chain(rejected, healthy)));

        healthy.StreamCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_stream_without_any_update_counts_as_blank_and_the_next_endpoint_is_tried()
    {
        var empty = ScriptedChatClient.Stream();
        var healthy = ScriptedChatClient.Stream("answer");

        (await ReadAsync(Chain(empty, healthy))).ShouldBe(["answer"]);
    }

    [Fact]
    public async Task A_stream_of_role_only_chunks_with_empty_text_counts_as_blank_and_the_next_endpoint_is_tried()
    {
        var roleOnly = ScriptedChatClient.StreamOf(RoleOnlyChunk(), RoleOnlyChunk());
        var healthy = ScriptedChatClient.Stream("answer");

        (await ReadAsync(Chain(roleOnly, healthy))).ShouldBe(["answer"]);

        roleOnly.StreamCalls.ShouldBe(3);
    }

    [Fact]
    public async Task A_stream_that_stays_blank_on_every_endpoint_fails_with_a_blank_content_error()
    {
        var roleOnly = ScriptedChatClient.StreamOf(RoleOnlyChunk());

        await Should.ThrowAsync<LlmChainException>(async () => await ReadAsync(Chain(roleOnly)));
    }

    [Fact]
    public async Task A_role_only_chunk_followed_by_text_is_not_a_fallback_and_every_update_is_delivered_in_order()
    {
        var answering = ScriptedChatClient.StreamOf(RoleOnlyChunk(), new(ChatRole.Assistant, "one"), new(ChatRole.Assistant, "two"));
        var healthy = ScriptedChatClient.Stream("never");

        List<string> texts = await ReadAsync(Chain(answering, healthy));

        texts.ShouldBe(["", "one", "two"]);
        answering.StreamCalls.ShouldBe(1);
        healthy.StreamCalls.ShouldBe(0);
    }

    [Fact]
    public async Task A_function_call_without_text_counts_as_a_meaningful_update()
    {
        var call = new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent("call-1", "a_tool")]);
        var calling = ScriptedChatClient.StreamOf(RoleOnlyChunk(), call);
        var healthy = ScriptedChatClient.Stream("never");
        List<ChatResponseUpdate> received = [];

        await foreach (ChatResponseUpdate update in Chain(calling, healthy).GetStreamingResponseAsync("hello", null, Cancellation))
        {
            received.Add(update);
        }

        received.Count.ShouldBe(2);
        received[1].ShouldBeSameAs(call);
        healthy.StreamCalls.ShouldBe(0);
    }

    private static ChatResponseUpdate RoleOnlyChunk() => new(ChatRole.Assistant, string.Empty);

    [Fact]
    public async Task A_stream_with_tools_skips_profiles_without_tool_calling()
    {
        var withoutTools = ScriptedChatClient.Stream("never");
        var withTools = ScriptedChatClient.Stream("answer");
        var client = new FallbackChatClient(
            LlmChatClientFactory.DefaultChainName,
            LlmTestKit.AgentName,
            [new LlmChainEntry("A", "EA", "m", ToolCalling: false, withoutTools), new LlmChainEntry("B", "EB", "m", ToolCalling: true, withTools)],
            maxBlankRetriesPerEndpoint: 0,
            NullLogger<FallbackChatClient>.Instance);
        var options = new ChatOptions { Tools = [AIFunctionFactory.Create(() => "ok", "a_tool")] };
        List<string> texts = [];

        await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("hello", options, Cancellation))
        {
            texts.Add(update.Text);
        }

        texts.ShouldBe(["answer"]);
        withoutTools.StreamCalls.ShouldBe(0);
    }

    [Fact]
    public void The_client_is_found_by_its_own_type_and_not_by_a_key()
    {
        FallbackChatClient client = Chain(ScriptedChatClient.Stream("x"));

        client.GetService(typeof(FallbackChatClient)).ShouldBeSameAs(client);
        client.GetService(typeof(FallbackChatClient), serviceKey: "some key").ShouldBeNull();
        client.GetService(typeof(HttpStatusCode)).ShouldBeNull();
    }
}

/// <summary>A fake <see cref="IChatClient"/> whose streaming behaviour is scripted.</summary>
internal sealed class ScriptedChatClient : IChatClient
{
    private readonly Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> _stream;

    private ScriptedChatClient(Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>> stream) => _stream = stream;

    public int StreamCalls { get; private set; }

    public static ScriptedChatClient Stream(params string[] texts) =>
        new(token => Updates(texts, failure: null, token));

    public static ScriptedChatClient StreamOf(params ChatResponseUpdate[] updates) =>
        new(token => Replay(updates, token));

    public static ScriptedChatClient StreamFailingBeforeFirstUpdate(Exception failure) =>
        new(token => Updates([], failure, token));

    public static ScriptedChatClient StreamFailingAfter(string text, Exception failure) =>
        new(token => Updates([text], failure, token));

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This fake only streams.");

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        StreamCalls++;
        return _stream(cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
        // Nothing to release.
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Replay(
        ChatResponseUpdate[] updates, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Yield();

        foreach (ChatResponseUpdate update in updates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return update;
        }
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Updates(
        string[] texts, Exception? failure, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Yield();

        foreach (string text in texts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        }

        if (failure is not null)
        {
            throw failure;
        }
    }
}
