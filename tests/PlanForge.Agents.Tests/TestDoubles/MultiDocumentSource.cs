using System.Runtime.CompilerServices;
using PlanForge.Agents.Abstractions.Planning;

namespace PlanForge.Agents.Tests.TestDoubles;

/// <summary>A host document source for tests with several documents, each a list of chunk texts. It honours the document ordinal, like the real adapter.</summary>
internal sealed class MultiDocumentSource(params string[][] documents) : IRequirementsDocumentSource
{
    public ProjectRef Project { get; } = new(Guid.NewGuid(), [.. documents.Select(_ => Guid.NewGuid())]);

    /// <summary>The file name of each document, in order. A document without one is called <c>doc{ordinal}.md</c>.</summary>
    public IReadOnlyList<string> FileNames { get; init; } = [];

    public int ReadCalls { get; private set; }

    public ValueTask<int> CountChunksAsync(ProjectRef project, CancellationToken cancellationToken) =>
        ValueTask.FromResult(documents.Sum(document => document.Length));

    public async IAsyncEnumerable<RequirementsChunk> ReadChunksAsync(
        ProjectRef project, ChunkPosition after, int maxCount, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ReadCalls++;
        await Task.Yield();
        int returned = 0;
        for (int ordinal = Math.Max(after.DocumentOrdinal, 0); ordinal < documents.Length && returned < maxCount; ordinal++)
        {
            int afterIndex = ordinal == after.DocumentOrdinal ? after.ChunkIndex : -1;
            for (int index = afterIndex + 1; index < documents[ordinal].Length && returned < maxCount; index++)
            {
                returned++;
                yield return new RequirementsChunk(
                    new ChunkPosition(ordinal, index),
                    documents[ordinal][index],
                    new SourceLocation(project.DocumentIds[ordinal], ordinal < FileNames.Count ? FileNames[ordinal] : $"doc{ordinal}.md", null, index + 1, index + 1, null, null));
            }
        }
    }
}
