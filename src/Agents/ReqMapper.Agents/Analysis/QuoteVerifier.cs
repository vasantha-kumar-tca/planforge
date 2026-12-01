using Microsoft.Extensions.Options;

namespace ReqMapper.Agents.Analysis;

/// <summary>
/// Decides whether a quote the model gave is evidence: it must appear in its own chunk, ignoring white space
/// differences only (ordinal, case-sensitive), and its length must lie inside the configured bounds.
/// </summary>
internal sealed class QuoteVerifier(IOptions<ReqMapperAgentsOptions> options)
{
    /// <summary>Checks a quote against one chunk.</summary>
    /// <param name="quote">The quote as the model wrote it.</param>
    /// <param name="normalisedChunkText">The chunk text after <see cref="WhitespaceNormaliser.Normalise"/>.</param>
    /// <param name="verifiedQuote">The quote after white space normalisation when it is evidence; otherwise empty.</param>
    /// <returns><see langword="true"/> when the quote is evidence.</returns>
    public bool TryVerify(string quote, string normalisedChunkText, out string verifiedQuote) =>
        TryVerify(quote, normalisedChunkText, out verifiedQuote, out _);

    /// <summary>Checks a quote against one chunk and says where its first occurrence starts.</summary>
    /// <param name="quote">The quote as the model wrote it.</param>
    /// <param name="normalisedChunkText">The chunk text after <see cref="WhitespaceNormaliser.Normalise"/>.</param>
    /// <param name="verifiedQuote">The quote after white space normalisation when it is evidence; otherwise empty.</param>
    /// <param name="normalisedOffset">The 0-based index of the quote's first occurrence in <paramref name="normalisedChunkText"/>; -1 when it is not evidence.</param>
    /// <returns><see langword="true"/> when the quote is evidence.</returns>
    public bool TryVerify(string quote, string normalisedChunkText, out string verifiedQuote, out int normalisedOffset)
    {
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(normalisedChunkText);

        string normalisedQuote = WhitespaceNormaliser.Normalise(quote);
        ReqMapperAgentsOptions settings = options.Value;
        bool lengthAllowed = normalisedQuote.Length >= settings.MinQuoteCharacters && normalisedQuote.Length <= settings.MaxQuoteCharacters;
        int found = lengthAllowed ? normalisedChunkText.IndexOf(normalisedQuote, StringComparison.Ordinal) : -1;

        if (found >= 0)
        {
            verifiedQuote = normalisedQuote;
            normalisedOffset = found;
            return true;
        }

        verifiedQuote = string.Empty;
        normalisedOffset = -1;
        return false;
    }
}
