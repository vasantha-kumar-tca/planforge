using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace PlanForge.Infrastructure.Tests.TestData;

/// <summary>
/// A fake model for restart tests. It plays the Intake Checker (always "something to build") and the Solution Architect too, with one fixed blueprint. As the Requirements Analyst it answers each chunk of the form "Chunk N text."
/// with one capability that quotes that chunk, and records the chunks it was asked about. From call number
/// <see cref="StallFromCall"/> on it never answers: it waits until the caller cancels, which is how a test
/// stops a run in the middle, as a host shutdown would.
/// </summary>
internal sealed partial class ChunkEchoChatClient : IChatClient
{
    private const string ArchitectInputMarker = "<requirements_digest>";

    private const string IntakeInputMarker = "<documents>";

    private const string IntakeAnswer = """{"isBuildable":true,"summary":"A reporting system.","questions":[],"products":[],"conflicts":[]}""";

    private const string ArchitectAnswer =
        """{"choices":[{"layer":"Hosting","technology":"Azure","skillName":"Azure","technologyRef":null,"rationale":"The team knows it.","evidenceIds":[],"externalReferences":[],"containerKind":"Other","responsibility":""}],"people":[],"externalSystems":[],"relationships":[],"flows":[]}""";

    private readonly object _gate = new();
    private readonly TaskCompletionSource _stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<int> _chunksAsked = [];

    public int? StallFromCall { get; init; }

    /// <summary>Completes when the first call starts to stall.</summary>
    public Task Stalled => _stalled.Task;

    public IReadOnlyList<int> ChunksAsked
    {
        get
        {
            lock (_gate)
            {
                return [.. _chunksAsked];
            }
        }
    }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (messages.Any(message => message.Text.Contains(IntakeInputMarker, StringComparison.Ordinal)))
        {
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, IntakeAnswer));
        }

        if (messages.Any(message => message.Text.Contains(ArchitectInputMarker, StringComparison.Ordinal)))
        {
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, ArchitectAnswer));
        }

        int chunk = int.Parse(ChunkNumber().Match(string.Join(' ', messages.Select(message => message.Text))).Groups[1].Value, CultureInfo.InvariantCulture);
        int call;
        lock (_gate)
        {
            _chunksAsked.Add(chunk);
            call = _chunksAsked.Count;
        }

        if (StallFromCall is { } stallFrom && call >= stallFrom)
        {
            _stalled.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        string answer = $$"""{"capabilities":[{"name":"Capability {{chunk}}","statement":"Does {{chunk}}.","quotes":["Chunk {{chunk}} text."]}],"technologies":[]}""";

        return new ChatResponse(new ChatMessage(ChatRole.Assistant, answer));
    }

    /// <summary>Streams the whole answer as one update: the steps that show draft text ask for a stream.</summary>
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ChatResponse response = await GetResponseAsync(messages, options, cancellationToken);
        yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    [GeneratedRegex(@"Chunk (\d+) text\.")]
    private static partial Regex ChunkNumber();
}
