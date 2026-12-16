using Microsoft.Extensions.AI;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>
/// A fake model: answers with a script, one step per call, and records what it was asked. No network, no
/// real model. A call beyond the script fails the test loudly instead of inventing an answer.
/// </summary>
internal sealed class ScriptedChatClient : IChatClient
{
    private readonly Queue<Func<ChatResponse>> _script = new();

    public List<ChatRequest> Requests { get; } = [];

    public static ScriptedChatClient Replying(params string[] answers)
    {
        ScriptedChatClient client = new();
        foreach (string answer in answers)
        {
            client.Reply(answer);
        }

        return client;
    }

    public static ScriptedChatClient Failing(Exception exception)
    {
        ScriptedChatClient client = new();
        client._script.Enqueue(() => throw exception);

        return client;
    }

    public ScriptedChatClient Reply(string answer)
    {
        _script.Enqueue(() => new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));

        return this;
    }

    /// <summary>The model asks to call one tool with one <c>query</c> argument; the agent runs it and asks the model again.</summary>
    public ScriptedChatClient CallTool(string toolName, string query)
    {
        _script.Enqueue(() => new ChatResponse(new ChatMessage(
            ChatRole.Assistant,
            [new FunctionCallContent(Guid.NewGuid().ToString("N"), toolName, new Dictionary<string, object?> { ["query"] = query })])));

        return this;
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(new ChatRequest([.. messages], options));

        return _script.TryDequeue(out Func<ChatResponse>? next)
            ? Task.FromResult(next())
            : throw new InvalidOperationException("The scripted chat client was asked more times than the test scripted.");
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The library asks for whole responses.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

/// <summary>One call a fake model received.</summary>
internal sealed record ChatRequest(IReadOnlyList<ChatMessage> Messages, ChatOptions? Options)
{
    /// <summary>Everything the model was told as instructions, whichever way the agent passed it.</summary>
    public string SystemText => string.Join(
        Environment.NewLine,
        new[] { Options?.Instructions }.Concat(Messages.Where(m => m.Role == ChatRole.System).Select(m => m.Text)).OfType<string>());

    public IReadOnlyList<string> UserTexts => [.. Messages.Where(m => m.Role == ChatRole.User).Select(m => m.Text)];
}
