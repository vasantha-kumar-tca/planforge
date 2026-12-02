using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Documents;

/// <summary>
/// Chooses the extractor for a document: the first registered one that accepts it. When none does,
/// the failure lists the extensions of every registered extractor, so a new format shows up in the
/// message without a change here.
/// </summary>
public sealed class DocumentExtractorSelector(IEnumerable<IDocumentTextExtractor> extractors)
{
    private readonly IReadOnlyList<IDocumentTextExtractor> _extractors = [.. extractors];

    public Result<IDocumentTextExtractor> Select(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        foreach (IDocumentTextExtractor extractor in _extractors)
        {
            if (extractor.CanExtract(candidate))
            {
                return Result.Success(extractor);
            }
        }

        IReadOnlyList<string> acceptedExtensions =
            [.. _extractors.SelectMany(extractor => extractor.AcceptedExtensions).Distinct(StringComparer.Ordinal)];

        return Result.Failure<IDocumentTextExtractor>(DocumentErrors.UnsupportedType(acceptedExtensions));
    }
}
