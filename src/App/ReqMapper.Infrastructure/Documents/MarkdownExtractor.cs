using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Reads Markdown files and pasted text (D4). Lines that are ATX headings (<c># Title</c>) outside
/// fenced code are marked as headings, so the chunker can follow the document's structure.
/// </summary>
public sealed class MarkdownExtractor : IDocumentTextExtractor
{
    private static readonly string[] _markdownExtensions = [".md", ".markdown"];

    // Fully qualified: the DocumentFormat.OpenXml package puts a namespace of the same name in scope.
    public Domain.Documents.DocumentFormat Format => Domain.Documents.DocumentFormat.Markdown;

    public IReadOnlyList<string> AcceptedExtensions => _markdownExtensions;

    // NotUtf8Text is accepted too: the strict reader then fails the document with the "save as UTF-8" reason.
    public bool CanExtract(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        bool readableText = candidate.Signature is ContentSignature.Text or ContentSignature.NotUtf8Text;
        bool isMarkdown = candidate.Source == DocumentSource.Pasted || _markdownExtensions.Contains(candidate.Extension);

        return readableText && isMarkdown;
    }

    public IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var classifier = new MarkdownLineClassifier();
        return Utf8LineReader.ReadPartsAsync(content, classifier.Classify, cancellationToken);
    }
}
