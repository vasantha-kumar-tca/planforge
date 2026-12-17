using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>
/// A fake model for the Solution Architect or the Task Decomposer. It answers by the number of the call (1 = first) and records what it was
/// asked. By default it answers with a valid blueprint that proposes one open-choice layer, or with <see cref="DefaultAnswer"/>.
/// </summary>
internal sealed class ArchitectChatClient : IChatClient
{
    public const string ValidAnswer =
        """{"choices":[{"layer":"Hosting","technology":"Azure","skillName":"Azure","technologyRef":null,"rationale":"The team knows it.","evidenceIds":[],"externalReferences":[],"containerKind":"Other","responsibility":""}],"people":[],"externalSystems":[],"relationships":[],"flows":[]}""";

    private const int ChunkSize = 7;

    /// <summary>What the model answers when <see cref="ReplyFor"/> has no answer. A decomposer test sets a task breakdown here.</summary>
    public string DefaultAnswer { get; init; } = ValidAnswer;

    public List<ChatRequest> Requests { get; } = [];

    /// <summary>Decides the reply for a call number. Null replies with <see cref="ValidAnswer"/>.</summary>
    public Func<int, string?>? ReplyFor { get; init; }

    /// <summary>Throws on every call when set, like a client whose fallback chain is exhausted.</summary>
    public Exception? Failure { get; init; }

    /// <summary>When set, the model first asks to call this tool with a query, and answers once a tool result is in the conversation.</summary>
    public string? ToolToCall { get; init; }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ChatResponse(Reply(messages, options, cancellationToken)));

    private ChatMessage Reply(IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken cancellationToken)
    {
        List<ChatMessage> list = [.. messages];
        if (ToolToCall is not null && !list.Any(message => message.Contents.OfType<FunctionResultContent>().Any()))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(new ChatRequest(list, options));

            return new ChatMessage(
                ChatRole.Assistant,
                [new FunctionCallContent(Guid.NewGuid().ToString("N"), ToolToCall, new Dictionary<string, object?> { ["query"] = "azure hosting" })]);
        }

        return new ChatMessage(ChatRole.Assistant, Answer(list, options, cancellationToken));
    }

    /// <summary>Streams the same answer in small pieces, as a real model would, so a chunk can end anywhere in the JSON.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ChatMessage reply = Reply(messages, options, cancellationToken);
        if (reply.Contents.OfType<FunctionCallContent>().Any())
        {
            yield return new ChatResponseUpdate(ChatRole.Assistant, [.. reply.Contents]);

            yield break;
        }

        string answer = reply.Text;
        for (int start = 0; start < answer.Length; start += ChunkSize)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, answer.Substring(start, Math.Min(ChunkSize, answer.Length - start)));
        }
    }

    private string Answer(IEnumerable<ChatMessage> messages, ChatOptions? options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(new ChatRequest([.. messages], options));
        if (Failure is not null)
        {
            throw Failure;
        }

        return ReplyFor?.Invoke(Requests.Count) ?? DefaultAnswer;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
