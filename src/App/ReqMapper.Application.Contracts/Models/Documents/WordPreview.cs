namespace ReqMapper.Application.Contracts.Models.Documents;

/// <summary>The blocks of a Word document in reading order.</summary>
/// <param name="Blocks">At most the configured number of blocks.</param>
/// <param name="IsTruncated">True when the document has more blocks than were read.</param>
public sealed record WordPreview(IReadOnlyList<WordBlock> Blocks, bool IsTruncated);
