using ReqMapper.Domain.Documents;

namespace ReqMapper.Application.Documents.Chunking;

/// <summary>A chunk the chunker has cut: its text and where it came from. It has no ID or owner yet.</summary>
public sealed record ChunkDraft(string Text, SourceLocation Location);
