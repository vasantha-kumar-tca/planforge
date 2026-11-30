using ReqMapper.Domain.Documents;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// The ingestion job that is running now: its document, a token that stops it, and a signal that
/// it has stopped. Disposing it marks the job as over. Created by <see cref="ActiveIngestionJobs.Begin"/>.
/// </summary>
public sealed class ActiveIngestionRun : IDisposable
{
    private readonly CancellationTokenSource _stop;
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Action<ActiveIngestionRun> _onFinished;

    internal ActiveIngestionRun(DocumentId documentId, Action<ActiveIngestionRun> onFinished, CancellationToken hostStopping)
    {
        DocumentId = documentId;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(hostStopping);
        _onFinished = onFinished;
    }

    public DocumentId DocumentId { get; }

    /// <summary>Cancelled when the document is deleted or the host is stopping.</summary>
    public CancellationToken Token => _stop.Token;

    internal Task Finished => _finished.Task;

    internal void Stop() => _stop.Cancel();

    public void Dispose()
    {
        _onFinished(this);
        _finished.TrySetResult();
        _stop.Dispose();
    }
}
