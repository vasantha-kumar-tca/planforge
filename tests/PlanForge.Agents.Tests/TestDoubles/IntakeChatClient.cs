using Microsoft.Extensions.AI;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>
/// A fake Intake Checker model. It answers every call with the same reply (or the one a function picks) and records the
/// requests, so a test can assert what the model was told. Unlike a queue script it never runs out, because a retry asks again.
/// </summary>
internal sealed class IntakeChatClient : IChatClient
{
    public const string Buildable = """{"isBuildable":true,"summary":"A reporting system.","questions":[],"products":[],"conflicts":[]}""";

    public const string NotBuildable =
        """{"isBuildable":false,"summary":"The documents ask for a novel about heartbreak.","questions":["What should the system do?","Who will use it?","Which technologies are required?"],"products":[],"conflicts":[]}""";

    private readonly object _gate = new();

    /// <summary>What the model replies, by the number of the call (1 = first).</summary>
    public Func<int, string> ReplyFor { get; init; } = _ => Buildable;

    /// <summary>When set, every call throws it instead of answering.</summary>
    public Exception? Failure { get; set; }

    public List<ChatRequest> Requests { get; } = [];

    public static IntakeChatClient Replying(string answer) => new() { ReplyFor = _ => answer };

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int call;
        lock (_gate)
        {
            Requests.Add(new ChatRequest([.. messages], options));
            call = Requests.Count;
        }

        return Failure is { } failure
            ? throw failure
            : Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, ReplyFor(call))));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The library asks for whole responses.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
