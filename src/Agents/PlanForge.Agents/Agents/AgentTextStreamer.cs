using PlanForge.Agents.Abstractions.Streaming;

namespace PlanForge.Agents.Agents;

/// <summary>
/// Turns the chunks of one attempt's answer into updates for a sink. It sends a line at most once per interval, always
/// sends a line the moment its string closes, and never sends the same text twice for a line. There is no timer: a
/// line that is waiting goes out with the next chunk or with <see cref="FlushAsync"/> at the end of the stream.
/// </summary>
internal sealed class AgentTextStreamer(
    string agentName,
    int attempt,
    IEnumerable<string> watchedPaths,
    IAgentTextSink sink,
    TimeProvider time,
    TimeSpan interval)
{
    private readonly IEnumerable<string> _watchedPaths = watchedPaths;
    private readonly SortedDictionary<int, StreamedLine> _waiting = [];
    private readonly Dictionary<int, string> _sent = [];
    private StreamedTextExtractor _extractor = new(watchedPaths);
    private long? _lastSentAt;

    /// <summary>Reads a chunk of the answer and sends what is due.</summary>
    public async ValueTask FeedAsync(string chunk, CancellationToken cancellationToken)
    {
        bool lineClosed = false;
        foreach (StreamedLine line in _extractor.Feed(chunk))
        {
            _waiting[line.Number] = line;
            lineClosed |= line.IsComplete;
        }

        if (_waiting.Count > 0 && (lineClosed || IsDue()))
        {
            await SendWaitingAsync(cancellationToken);
        }
    }

    /// <summary>Sends every line that is still waiting. Called when the answer ends.</summary>
    public ValueTask FlushAsync(CancellationToken cancellationToken) => SendWaitingAsync(cancellationToken);

    /// <summary>Starts reading again from nothing: the model began a new turn after a tool call, so earlier text was not the answer.</summary>
    public void Restart() => _extractor = new StreamedTextExtractor(_watchedPaths);

    private bool IsDue() =>
        _lastSentAt is not { } last || time.GetElapsedTime(last) >= interval;

    private async ValueTask SendWaitingAsync(CancellationToken cancellationToken)
    {
        List<StreamedLine> due = [.. _waiting.Values.Where(line => !_sent.TryGetValue(line.Number, out string? text) || text != line.Text)];
        _waiting.Clear();

        foreach (StreamedLine line in due)
        {
            _sent[line.Number] = line.Text;
            await sink.WriteAsync(new AgentTextUpdate(agentName, attempt, line.Number, line.Text), cancellationToken);
        }

        if (due.Count > 0)
        {
            _lastSentAt = time.GetTimestamp();
        }
    }
}
