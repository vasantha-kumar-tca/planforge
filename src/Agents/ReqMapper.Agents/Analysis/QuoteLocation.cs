using ReqMapper.Agents.Abstractions.Planning;

namespace ReqMapper.Agents.Analysis;

/// <summary>Where a verified quote really is: the section of its chunk that contains it. C# sets it, never the model.</summary>
/// <param name="Quote">The verified quote, white space normalised.</param>
/// <param name="Location">The location of the section the quote starts in.</param>
internal sealed record QuoteLocation(string Quote, SourceLocation Location);
