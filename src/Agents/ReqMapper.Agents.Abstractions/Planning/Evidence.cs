namespace ReqMapper.Agents.Abstractions.Planning;

/// <summary>A passage quoted from a document that backs a finding. C# has checked it is in the document.</summary>
/// <param name="Id">The identifier findings use to cite this passage.</param>
/// <param name="Quote">The verified quote.</param>
/// <param name="Location">Where the quote is.</param>
public sealed record Evidence(EvidenceId Id, string Quote, SourceLocation Location);
