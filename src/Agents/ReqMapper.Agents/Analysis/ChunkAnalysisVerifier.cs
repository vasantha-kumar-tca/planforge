using Microsoft.Extensions.Logging;
using ReqMapper.Agents.Abstractions.Planning;
using ReqMapper.Agents.Agents.RequirementsAnalyst;

namespace ReqMapper.Agents.Analysis;

/// <summary>
/// Re-checks the Requirements Analyst's answer for one chunk (the verifier after the agent step): keeps only
/// quotes that <see cref="QuoteVerifier"/> finds in that chunk, and drops every capability or technology left
/// without one. The model proposes; this code decides what is evidence.
/// </summary>
internal sealed partial class ChunkAnalysisVerifier(QuoteVerifier quoteVerifier, ILogger<ChunkAnalysisVerifier> logger)
{
    public ChunkFindings Verify(ChunkAnalysis analysis, RequirementsChunk chunk)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(chunk);

        string normalisedChunk = WhitespaceNormaliser.Normalise(chunk.Text);
        int droppedQuotes = 0;
        int droppedItems = 0;
        Dictionary<string, QuoteLocation> locations = new(StringComparer.Ordinal);

        List<CapabilityFinding> capabilities = [];
        foreach (CapabilityFinding finding in analysis.Capabilities)
        {
            List<string> quotes = VerifiedQuotes(finding.Quotes, chunk, normalisedChunk, locations, ref droppedQuotes);
            if (quotes.Count > 0 && !string.IsNullOrWhiteSpace(finding.Name))
            {
                capabilities.Add(finding with { Quotes = quotes });
            }
            else
            {
                droppedItems++;
            }
        }

        List<TechnologyFinding> technologies = [];
        foreach (TechnologyFinding finding in analysis.Technologies)
        {
            List<string> quotes = VerifiedQuotes(finding.Quotes, chunk, normalisedChunk, locations, ref droppedQuotes);
            if (quotes.Count > 0 && !string.IsNullOrWhiteSpace(finding.Technology))
            {
                technologies.Add(finding with { Quotes = quotes });
            }
            else
            {
                droppedItems++;
            }
        }

        if (droppedQuotes > 0 || droppedItems > 0)
        {
            LogDropped(chunk.Location.DocumentName, chunk.Position.ChunkIndex, droppedQuotes, droppedItems);
        }

        return new ChunkFindings(chunk.Position, chunk.Location, capabilities, technologies, [.. locations.Values]);
    }

    private List<string> VerifiedQuotes(
        IReadOnlyList<string> quotes,
        RequirementsChunk chunk,
        string normalisedChunk,
        Dictionary<string, QuoteLocation> locations,
        ref int droppedQuotes)
    {
        List<string> kept = [];
        foreach (string quote in quotes)
        {
            if (quoteVerifier.TryVerify(quote, normalisedChunk, out string verified, out int normalisedOffset))
            {
                if (!kept.Contains(verified, StringComparer.Ordinal))
                {
                    kept.Add(verified);
                }

                if (!locations.ContainsKey(verified))
                {
                    locations.Add(verified, new QuoteLocation(verified, SectionLocator.Locate(chunk, normalisedOffset)));
                }
            }
            else
            {
                droppedQuotes++;
                LogQuoteDropped(quote);
            }
        }

        return kept;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Chunk {ChunkIndex} of '{DocumentName}': dropped {DroppedQuotes} unverified quotes and {DroppedItems} findings left without a verified quote.")]
    private partial void LogDropped(string documentName, int chunkIndex, int droppedQuotes, int droppedItems);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Dropped a quote that is not in its chunk or outside the length bounds: {Quote}")]
    private partial void LogQuoteDropped(string quote);
}
