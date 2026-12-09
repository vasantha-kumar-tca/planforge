namespace ReqMapper.Agents.Abstractions.Presentation;

/// <summary>A quote from the requirements document that supports a technology choice.</summary>
/// <param name="Quote">The quoted text.</param>
/// <param name="DocumentName">The document it was found in.</param>
/// <param name="Location">Where in the document it was found.</param>
public sealed record DeckEvidence(string Quote, string DocumentName, string Location);
