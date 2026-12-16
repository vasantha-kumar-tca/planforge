using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>
/// A fake model for the workflow tests. It answers by the chunk it is shown (several workers call it at once, so a
/// queue script would be order dependent), and records the chunks asked and the peak number of calls in flight.
/// </summary>
internal sealed partial class AnalystChatClient : IChatClient
{
    private readonly object _gate = new();
    private int _inFlight;

    public List<int> ChunksAsked { get; } = [];

    public int PeakConcurrency { get; private set; }

    /// <summary>Decides the reply for a chunk and the number of the attempt on it (1 = first). Null replies with a valid answer.</summary>
    public Func<int, int, string?>? ReplyFor { get; init; }

    /// <summary>Runs on each call before it answers; a test uses it to cancel a run.</summary>
    public Action<int>? OnCall { get; init; }

    public static string ValidAnswer(int chunk) =>
        $$"""
        {"capabilities":[{"name":"Report export {{chunk}}","statement":"Exports a report.","quotes":["{{InMemoryDocumentSource.TextOf(chunk)}}"]}],
         "technologies":[{"technology":"PDF","stance":"Preferred","statement":"Reports are PDF.","quotes":["as a PDF file"]}]}
        """;

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int chunk = int.Parse(ChunkNumber().Match(string.Join(' ', messages.Select(message => message.Text))).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        int attempt;
        lock (_gate)
        {
            ChunksAsked.Add(chunk);
            attempt = ChunksAsked.Count(asked => asked == chunk);
            _inFlight++;
            PeakConcurrency = Math.Max(PeakConcurrency, _inFlight);
        }

        try
        {
            OnCall?.Invoke(ChunksAsked.Count);
            await Task.Delay(20, cancellationToken);
            string answer = ReplyFor?.Invoke(chunk, attempt) ?? ValidAnswer(chunk);

            return new ChatResponse(new ChatMessage(ChatRole.Assistant, answer));
        }
        finally
        {
            lock (_gate)
            {
                _inFlight--;
            }
        }
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The library asks for whole responses.");

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    [GeneratedRegex(@"report number (\d+)")]
    private static partial Regex ChunkNumber();
}
