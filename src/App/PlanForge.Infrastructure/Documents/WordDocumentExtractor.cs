using Microsoft.Extensions.Logging;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Reads <c>.docx</c> files: one line per paragraph, with the heading level of Word's heading
/// styles, in parts of <see cref="Utf8LineReader.LinesPerPart"/> lines. There are no pages in the
/// file (Word lays them out when it shows the document), so a part has no page number.
/// </summary>
public sealed class WordDocumentExtractor(PackageLimits limits, ILogger<WordDocumentExtractor> logger) : IDocumentTextExtractor
{
    private const string WordExtension = ".docx";

    // Fully qualified: the DocumentFormat.OpenXml package puts a namespace of the same name in scope.
    public Domain.Documents.DocumentFormat Format => Domain.Documents.DocumentFormat.Docx;

    public IReadOnlyList<string> AcceptedExtensions { get; } = [WordExtension];

    // The content decides, not the extension: a Word file named .pptx is read here.
    public bool CanExtract(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return candidate.Signature == ContentSignature.WordDocument;
    }

    public IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        return ReadParts(content, cancellationToken).ToAsyncEnumerable();
    }

    // The Open XML reader is synchronous, so this is a plain iterator; it checks the token between parts.
    private IEnumerable<Result<ExtractedPart>> ReadParts(Stream content, CancellationToken cancellationToken)
    {
        var guard = new OpenXmlGuard(logger, nameof(WordDocumentExtractor), limits);

        Result<WordParagraphReader> opened = WordParagraphReader.Open(content, guard);
        if (opened.IsFailure)
        {
            yield return Result.Failure<ExtractedPart>(opened.Errors);
            yield break;
        }

        using WordParagraphReader reader = opened.Value;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Result<IReadOnlyList<ExtractedLine>> batch = guard.Run(reader.ReadBatch);
            if (batch.IsFailure)
            {
                yield return Result.Failure<ExtractedPart>(batch.Errors);
                yield break;
            }

            if (batch.Value.Count == 0)
            {
                yield break;
            }

            yield return Result.Success(new ExtractedPart(batch.Value, PageNumber: null, SlideNumber: null, reader.PercentRead));
        }
    }
}
