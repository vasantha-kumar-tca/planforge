using ReqMapper.Application.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>Reads <c>.txt</c> files: every line is body text, there are no headings.</summary>
public sealed class PlainTextExtractor : IDocumentTextExtractor
{
    private const string TextExtension = ".txt";

    public DocumentFormat Format => DocumentFormat.PlainText;

    public IReadOnlyList<string> AcceptedExtensions { get; } = [TextExtension];

    // NotUtf8Text is accepted too: the strict reader then fails the document with the "save as UTF-8" reason.
    public bool CanExtract(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return candidate.Signature is ContentSignature.Text or ContentSignature.NotUtf8Text
            && candidate.Source == DocumentSource.Uploaded
            && candidate.Extension == TextExtension;
    }

    public IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        return Utf8LineReader.ReadPartsAsync(
            content, static (number, text) => new ExtractedLine(number, text, HeadingLevel: null), cancellationToken);
    }
}
