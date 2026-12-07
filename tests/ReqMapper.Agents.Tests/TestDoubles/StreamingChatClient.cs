using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace ReqMapper.Agents.Tests.TestDoubles;

/// <summary>
/// A fake model that streams: each call answers with the chunks of one scripted answer, in order. A chunk can end
/// anywhere, and a callback runs after each chunk so a test can move a fake clock or look at what was sent so far.
/// It counts the whole-response calls separately, to show a step without a sink never streams.
/// </summary>
internal sealed class StreamingChatClient : IChatClient
{
    private readonly Queue<IReadOnlyList<string>> _answers = new();

    /// <summary>Runs after chunk number n (from 1) of the current call has been yielded and consumed.</summary>
    public Action<int>? AfterChunk { get; set; }

    public int StreamingCalls { get; private set; }

    public int WholeResponseCalls { get; private set; }

    public static StreamingChatClient Streaming(params IReadOnlyList<string>[] answers)
    {
        StreamingChatClient client = new();
        foreach (IReadOnlyList<string> chunks in answers)
        {
            client._answers.Enqueue(chunks);
        }

        return client;
    }

    /// <summary>Cuts an answer into pieces of the given size.</summary>
    public static IReadOnlyList<string> Cut(string answer, int size) =>
        [.. Enumerable.Range(0, (answer.Length + size - 1) / size).Select(index => answer.Substring(index * size, Math.Min(size, answer.Length - (index * size))))];

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        WholeResponseCalls++;
        string text = string.Concat(Next());

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        StreamingCalls++;
        int number = 0;
        foreach (string chunk in Next())
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, chunk);
            AfterChunk?.Invoke(++number);
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private IReadOnlyList<string> Next() =>
        _answers.TryDequeue(out IReadOnlyList<string>? chunks)
            ? chunks
            : throw new InvalidOperationException("The streaming chat client was asked more times than the test scripted.");
}
