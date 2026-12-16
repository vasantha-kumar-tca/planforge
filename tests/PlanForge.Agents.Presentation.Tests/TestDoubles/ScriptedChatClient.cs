using Microsoft.Extensions.AI;

namespace PlanForge.Agents.Presentation.Tests.TestDoubles;

/// <summary>A fake model: answers with a script, one step per call, and records what it was asked. No network, no real model.</summary>
internal sealed class ScriptedChatClient : IChatClient
{
    private readonly Queue<Func<ChatResponse>> _script = new();

    public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

    public static ScriptedChatClient Replying(string answer)
    {
        ScriptedChatClient client = new();
        client._script.Enqueue(() => new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));

        return client;
    }

    public static ScriptedChatClient Failing(Exception exception)
    {
        ScriptedChatClient client = new();
        client._script.Enqueue(() => throw exception);

        return client;
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Requests.Add([.. messages]);

        return _script.TryDequeue(out Func<ChatResponse>? next)
            ? Task.FromResult(next())
            : throw new InvalidOperationException("The scripted chat client was asked more times than the test scripted.");
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The add-on asks for whole responses.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
