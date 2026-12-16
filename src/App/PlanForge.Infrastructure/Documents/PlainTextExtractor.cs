using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>Reads <c>.txt</c> files: every line is body text, there are no headings.</summary>
public sealed class PlainTextExtractor : IDocumentTextExtractor
{
    private const string TextExtension = ".txt";

    // Fully qualified: the DocumentFormat.OpenXml package puts a namespace of the same name in scope.
    public Domain.Documents.DocumentFormat Format => Domain.Documents.DocumentFormat.PlainText;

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
