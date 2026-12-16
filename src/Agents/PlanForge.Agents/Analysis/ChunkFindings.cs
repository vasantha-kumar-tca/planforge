using PlanForge.Agents.Abstractions.Planning;
using PlanForge.Agents.Agents.RequirementsAnalyst;

namespace PlanForge.Agents.Analysis;

/// <summary>
/// The verified findings of one chunk: every kept item has at least one quote that C# found in the chunk.
/// It is a workflow message and part of the checkpoint, so it only holds plain data.
/// </summary>
/// <param name="Position">The chunk's place in the run's documents; the reducer sorts by it.</param>
/// <param name="Location">Where the chunk is in its document. C# sets it, never the model. Used for a quote with no entry in <paramref name="QuoteLocations"/>.</param>
/// <param name="Capabilities">Kept capabilities, quotes already verified and white space normalised.</param>
/// <param name="Technologies">Kept technologies, quotes already verified and white space normalised.</param>
/// <param name="QuoteLocations">Where each kept quote really is, which can be a later section than the chunk's first.</param>
internal sealed record ChunkFindings(
    ChunkPosition Position,
    SourceLocation Location,
    IReadOnlyList<CapabilityFinding> Capabilities,
    IReadOnlyList<TechnologyFinding> Technologies,
    IReadOnlyList<QuoteLocation> QuoteLocations);
