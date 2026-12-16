using PlanForge.Domain.Documents;

namespace PlanForge.Application.Helpers.Documents.Chunking;

/// <summary>
/// A chunk the chunker has cut: its text, where it came from, and where each merged section begins.
/// It has no ID or owner yet.
/// </summary>
public sealed record ChunkDraft(string Text, SourceLocation Location, IReadOnlyList<ChunkSection> Sections);
