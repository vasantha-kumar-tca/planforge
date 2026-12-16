using System.Runtime.CompilerServices;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host document source for tests: one document with numbered chunks, optionally failing on read.</summary>
internal sealed class InMemoryDocumentSource(int chunkCount, Exception? failOnCount = null) : IRequirementsDocumentSource
{
    private static readonly Guid _documentId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static ProjectRef Project { get; } = new(Guid.Parse("22222222-2222-2222-2222-222222222222"), [_documentId]);

    public static string TextOf(int index) => $"The system must export report number {index} as a PDF file.";

    public static RequirementsChunk ChunkAt(int index) =>
        new(new ChunkPosition(0, index), TextOf(index), new SourceLocation(_documentId, "spec.md", null, index + 1, index + 1, null, null));

    public ValueTask<int> CountChunksAsync(ProjectRef project, CancellationToken cancellationToken) =>
        failOnCount is null ? ValueTask.FromResult(chunkCount) : throw failOnCount;

    public async IAsyncEnumerable<RequirementsChunk> ReadChunksAsync(
        ProjectRef project, ChunkPosition after, int maxCount, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        foreach (int index in Enumerable.Range(0, chunkCount).Where(index => index > after.ChunkIndex).Take(maxCount))
        {
            yield return ChunkAt(index);
        }
    }
}
