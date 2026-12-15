namespace ReqMapper.Application.Contracts.Models.Documents;

/// <summary>How much of a document a preview returns before it is cut and flagged as truncated.</summary>
/// <param name="MaxWordBlocks">The most blocks of a Word document.</param>
/// <param name="MaxTextCharacters">The most characters of a text document.</param>
public sealed record DocumentPreviewLimits(int MaxWordBlocks, int MaxTextCharacters);
