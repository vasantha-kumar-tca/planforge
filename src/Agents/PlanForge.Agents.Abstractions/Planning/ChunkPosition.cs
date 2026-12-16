namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>Where a chunk sits in a run's documents. Positions sort by document, then chunk.</summary>
/// <param name="DocumentOrdinal">The document's place in <see cref="ProjectRef.DocumentIds"/>.</param>
/// <param name="ChunkIndex">The chunk's index within its document.</param>
public readonly record struct ChunkPosition(int DocumentOrdinal, int ChunkIndex)
{
    /// <summary>The position before the first chunk.</summary>
    public static ChunkPosition Start { get; } = new(0, -1);
}
