using ReqMapper.Application.Contracts.Handlers.Documents;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Api.IntegrationTests.Projects;

/// <summary>
/// Holds document ingestion until the test calls <see cref="Release"/>, so a test can start watching a document's
/// progress before the worker publishes anything. Without it, a slow test machine lets the worker finish steps
/// before the watcher subscribes, and the watcher legitimately misses them.
/// </summary>
internal sealed class HeldIngestion
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release() => _gate.TrySetResult();

    /// <summary>Wraps the real handler: it waits for the gate, then does what the real handler does.</summary>
    public IProcessRequirementsDocumentHandler Wrap(IProcessRequirementsDocumentHandler inner) => new Held(inner, _gate.Task);

    private sealed class Held(IProcessRequirementsDocumentHandler inner, Task gate) : IProcessRequirementsDocumentHandler
    {
        public async Task<Result> HandleAsync(ProcessRequirementsDocumentCommand command, CancellationToken cancellationToken)
        {
            await gate.WaitAsync(cancellationToken);

            return await inner.HandleAsync(command, cancellationToken);
        }
    }
}
