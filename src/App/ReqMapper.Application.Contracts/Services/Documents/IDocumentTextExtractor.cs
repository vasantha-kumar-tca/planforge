using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Contracts.Services.Documents;

/// <summary>Port: reads the text of one kind of document (Strategy). Infrastructure supplies one per format.</summary>
public interface IDocumentTextExtractor
{
    /// <summary>The format recorded on the document when this extractor is chosen.</summary>
    DocumentFormat Format { get; }

    /// <summary>The extensions this extractor reads, lower case with the dot, such as <c>.txt</c>.</summary>
    IReadOnlyList<string> AcceptedExtensions { get; }

    /// <summary>Whether this extractor can read the document. Cheap: it looks at the candidate only, not at the content.</summary>
    bool CanExtract(ExtractionCandidate candidate);

    /// <summary>
    /// Reads the content part by part, so a large file is never held in memory whole. A failed
    /// result (not UTF-8, encrypted, scanned) ends the extraction.
    /// </summary>
    IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken);
}
