using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Domain.Documents;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Knows which ingestion job is running (the worker runs one at a time) and can stop it when its
/// document is deleted (D3). <see cref="StopProcessingAsync"/> returns only after the job has
/// really ended, so the caller can delete the row and the file without a job still writing to them.
/// </summary>
public sealed class ActiveIngestionJobs : IIngestionCancellation
{
    private readonly object _gate = new();
    private RunningJob? _current;

    /// <summary>Called by the worker when it starts a job. Dispose the run when the job is over.</summary>
    public ActiveIngestionRun Begin(DocumentId documentId, CancellationToken hostStopping)
    {
        lock (_gate)
        {
            if (_current is not null)
            {
                throw new InvalidOperationException("One ingestion job runs at a time; the previous one has not ended.");
            }

            var run = new ActiveIngestionRun(documentId, End, hostStopping);
            _current = new RunningJob(run, run.Stop, run.Finished);
            return run;
        }
    }

    public Task StopProcessingAsync(DocumentId id, CancellationToken cancellationToken)
    {
        RunningJob? job;
        lock (_gate)
        {
            job = _current is not null && _current.Run.DocumentId == id ? _current : null;

            // Inside the lock: a run leaves _current (and is then disposed) under the same lock, so it cannot be disposed here.
            job?.Stop();
        }

        return job is null ? Task.CompletedTask : job.Finished.WaitAsync(cancellationToken);
    }

    private void End(ActiveIngestionRun run)
    {
        lock (_gate)
        {
            if (_current is not null && ReferenceEquals(_current.Run, run))
            {
                _current = null;
            }
        }
    }

    // What the registry keeps of a run: no disposable, so the registry owns nothing that needs disposing.
    private sealed record RunningJob(ActiveIngestionRun Run, Action Stop, Task Finished);
}
