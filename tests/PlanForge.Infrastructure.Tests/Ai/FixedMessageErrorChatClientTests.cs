using Microsoft.Extensions.AI;
using NSubstitute.ExceptionExtensions;
using PlanForge.Infrastructure.Ai;
using PlanForge.Infrastructure.Ai.Middleware;

namespace PlanForge.Infrastructure.Tests.Ai;

public sealed class FixedMessageErrorChatClientTests
{
    private const string Quoted = "the confidential clause of the contract";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_failed_call_carries_a_fixed_message_and_keeps_the_provider_exception_inside()
    {
        var provider = new HttpRequestException(Quoted);
        IChatClient inner = Substitute.For<IChatClient>();
        inner.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>()).ThrowsAsync(provider);
        using var client = new FixedMessageErrorChatClient(inner, LlmTestKit.AgentName);

        LlmCallFailedException error = await Should.ThrowAsync<LlmCallFailedException>(() => client.GetResponseAsync("hello", cancellationToken: Cancellation));

        error.Message.ShouldNotContain(Quoted);
        error.Message.ShouldContain(nameof(HttpRequestException));
        error.InnerException.ShouldBeSameAs(provider);
    }

    [Fact]
    public async Task A_failed_stream_carries_a_fixed_message_and_keeps_the_provider_exception_inside()
    {
        var provider = new HttpRequestException(Quoted);
        using var client = new FixedMessageErrorChatClient(ScriptedChatClient.StreamFailingBeforeFirstUpdate(provider), LlmTestKit.AgentName);

        LlmCallFailedException error = await Should.ThrowAsync<LlmCallFailedException>(async () =>
        {
            await foreach (ChatResponseUpdate _ in client.GetStreamingResponseAsync("hello", cancellationToken: Cancellation))
            {
            }
        });

        error.Message.ShouldNotContain(Quoted);
        error.InnerException.ShouldBeSameAs(provider);
    }

    [Fact]
    public async Task A_call_that_times_out_is_reported_as_a_failed_call()
    {
        var timeout = new TaskCanceledException(Quoted);
        IChatClient inner = Substitute.For<IChatClient>();
        inner.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>()).ThrowsAsync(timeout);
        using var client = new FixedMessageErrorChatClient(inner, LlmTestKit.AgentName);

        LlmCallFailedException error = await Should.ThrowAsync<LlmCallFailedException>(() => client.GetResponseAsync("hello", cancellationToken: Cancellation));

        error.Message.ShouldNotContain(Quoted);
        error.InnerException.ShouldBeSameAs(timeout);
    }

    [Fact]
    public async Task A_stream_that_times_out_is_reported_as_a_failed_call()
    {
        var timeout = new TaskCanceledException(Quoted);
        using var client = new FixedMessageErrorChatClient(ScriptedChatClient.StreamFailingBeforeFirstUpdate(timeout), LlmTestKit.AgentName);

        LlmCallFailedException error = await Should.ThrowAsync<LlmCallFailedException>(async () =>
        {
            await foreach (ChatResponseUpdate _ in client.GetStreamingResponseAsync("hello", cancellationToken: Cancellation))
            {
            }
        });

        error.InnerException.ShouldBeSameAs(timeout);
    }

    [Fact]
    public async Task Cancellation_by_the_caller_passes_through_unchanged()
    {
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();
        IChatClient inner = Substitute.For<IChatClient>();
        inner.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException(caller.Token));
        using var client = new FixedMessageErrorChatClient(inner, LlmTestKit.AgentName);

        await Should.ThrowAsync<OperationCanceledException>(() => client.GetResponseAsync("hello", cancellationToken: caller.Token));
    }

    [Fact]
    public async Task A_stream_that_works_is_passed_on_in_order()
    {
        using var client = new FixedMessageErrorChatClient(ScriptedChatClient.Stream("one", "two"), LlmTestKit.AgentName);
        List<string> texts = [];

        await foreach (ChatResponseUpdate update in client.GetStreamingResponseAsync("hello", cancellationToken: Cancellation))
        {
            texts.Add(update.Text);
        }

        texts.ShouldBe(["one", "two"]);
    }
}
