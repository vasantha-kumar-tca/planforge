using System.Net;
using Microsoft.Extensions.AI;
using PlanForge.Infrastructure.Ai.Middleware;

namespace PlanForge.Infrastructure.Tests.Ai;

/// <summary>
/// The real SDK retry policy is on (<c>MaxRetriesPerEndpoint</c> = 2, the default). Once its retries are used up it
/// throws an <see cref="AggregateException"/> of every attempt, and the chain must still classify it by what failed.
/// The retry back-off runs on <see cref="NoBackOffTimeProvider"/>, so it costs no real time.
/// </summary>
public sealed class FallbackChatClientWithRetriesTests
{
    private const string FallbackAnswer = "from the secondary";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static LlmSettings WithRetries() => LlmSettings.Valid().With("Llm:Resilience:MaxRetriesPerEndpoint", "2");

    private static FallbackChatClient Chain(LlmSettings settings, HttpMessageHandler handler) =>
        LlmTestKit.DefaultChain(settings, handler, time: new NoBackOffTimeProvider());

    private static StubHttpHandler PrimaryFails(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> primaryBehaviour) =>
        new((request, token) => request.RequestUri?.Host == LlmTestKit.PrimaryHost
            ? primaryBehaviour(request, token)
            : Task.FromResult(Reply.Chat(FallbackAnswer)));

    [Fact]
    public async Task An_unreachable_primary_after_retries_is_a_connection_failure_and_the_next_profile_answers()
    {
        StubHttpHandler handler = PrimaryFails((_, _) => throw new HttpRequestException("connection refused"));
        FallbackChatClient chain = Chain(WithRetries(), handler);

        ChatResponse response = await chain.GetResponseAsync("hello", cancellationToken: Cancellation);

        response.Text.ShouldBe(FallbackAnswer);
        handler.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(3);
        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
    }

    // The SDK's NetworkTimeout runs on its own timer with no clock seam, so this one test waits for a real, short timeout.
    [Fact]
    public async Task An_attempt_timeout_on_the_primary_after_retries_falls_back_to_the_next_profile()
    {
        StubHttpHandler handler = PrimaryFails(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Reply.Chat("never");
        });
        LlmSettings settings = WithRetries().With("Llm:Resilience:AttemptTimeout", "00:00:00.050");
        FallbackChatClient chain = Chain(settings, handler);

        ChatResponse response = await chain.GetResponseAsync("hello", cancellationToken: Cancellation);

        response.Text.ShouldBe(FallbackAnswer);
        handler.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(3);
        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
    }

    [Fact]
    public async Task A_401_on_the_primary_does_not_fall_back_even_with_retries_enabled()
    {
        StubHttpHandler handler = PrimaryFails((_, _) => Task.FromResult(Reply.Status(HttpStatusCode.Unauthorized)));
        FallbackChatClient chain = Chain(WithRetries(), handler);

        await Should.ThrowAsync<System.ClientModel.ClientResultException>(
            async () => await chain.GetResponseAsync("hello", cancellationToken: Cancellation));

        handler.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(1);
        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task A_cancelled_caller_stops_the_chain_with_retries_enabled_and_does_not_fall_back()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        StubHttpHandler handler = PrimaryFails(async (_, token) =>
        {
            await source.CancelAsync();
            token.ThrowIfCancellationRequested();
            return Reply.Chat("never");
        });
        FallbackChatClient chain = Chain(WithRetries(), handler);

        await Should.ThrowAsync<OperationCanceledException>(
            async () => await chain.GetResponseAsync("hello", cancellationToken: source.Token));

        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task A_caller_cancelling_during_a_retry_after_a_transient_failure_surfaces_a_cancellation_and_does_not_fall_back()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        int primaryAttempts = 0;
        StubHttpHandler handler = PrimaryFails(async (_, token) =>
        {
            if (Interlocked.Increment(ref primaryAttempts) == 1)
            {
                throw new HttpRequestException("connection reset");
            }

            await source.CancelAsync();
            token.ThrowIfCancellationRequested();
            return Reply.Chat("never");
        });
        FallbackChatClient chain = Chain(WithRetries(), handler);

        await Should.ThrowAsync<OperationCanceledException>(
            async () => await chain.GetResponseAsync("hello", cancellationToken: source.Token));

        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }

    [Fact]
    public async Task A_streaming_unreachable_primary_after_retries_falls_back_to_the_next_profile()
    {
        var handler = new StubHttpHandler((request, _) => request.RequestUri?.Host == LlmTestKit.PrimaryHost
            ? throw new HttpRequestException("connection refused")
            : Task.FromResult(Reply.ChatStream(FallbackAnswer)));
        FallbackChatClient chain = Chain(WithRetries(), handler);

        string text = string.Empty;
        await foreach (ChatResponseUpdate update in chain.GetStreamingResponseAsync("hello", cancellationToken: Cancellation))
        {
            text += update.Text;
        }

        text.ShouldBe(FallbackAnswer);
        handler.RequestsTo(LlmTestKit.PrimaryHost).ShouldBe(3);
        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(1);
    }

    [Fact]
    public async Task A_caller_cancelling_a_streaming_call_during_a_retry_surfaces_a_cancellation_and_does_not_fall_back()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        int primaryAttempts = 0;
        StubHttpHandler handler = PrimaryFails(async (_, token) =>
        {
            if (Interlocked.Increment(ref primaryAttempts) == 1)
            {
                throw new HttpRequestException("connection reset");
            }

            await source.CancelAsync();
            token.ThrowIfCancellationRequested();
            return Reply.Chat("never");
        });
        FallbackChatClient chain = Chain(WithRetries(), handler);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (ChatResponseUpdate unused in chain.GetStreamingResponseAsync("hello", cancellationToken: source.Token))
            {
            }
        });

        handler.RequestsTo(LlmTestKit.SecondaryHost).ShouldBe(0);
    }
}
