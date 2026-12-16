using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PlanForge.Infrastructure.Ai.Middleware;

/// <summary>
/// Sits directly over the <see cref="FallbackChatClient"/>, inside the telemetry client, and replaces a failure with
/// an <see cref="LlmCallFailedException"/> whose message is fixed. The telemetry client puts the exception message on
/// the span, and a provider's message can quote the prompt (ADR 0052). The caller's own
/// cancellation passes through unchanged; a timeout is a failure like any other.
/// </summary>
internal sealed class FixedMessageErrorChatClient(IChatClient inner, string agentName) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.GetResponseAsync(messages, options, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LlmCallFailedException(agentName, error);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using IAsyncEnumerator<ChatResponseUpdate> updates =
            base.GetStreamingResponseAsync(messages, options, cancellationToken).GetAsyncEnumerator(cancellationToken);

        while (await MoveNextAsync(updates, cancellationToken))
        {
            yield return updates.Current;
        }
    }

    private async Task<bool> MoveNextAsync(IAsyncEnumerator<ChatResponseUpdate> updates, CancellationToken cancellationToken)
    {
        try
        {
            return await updates.MoveNextAsync();
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LlmCallFailedException(agentName, error);
        }
    }
}
