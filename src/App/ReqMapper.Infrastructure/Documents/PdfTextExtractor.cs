using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace ReqMapper.Infrastructure.Documents;

/// <summary>
/// Reads text-based <c>.pdf</c> files: one part per page, with its page number and no headings.
/// A PDF that needs a password to open fails as encrypted (one with only an owner password, which
/// restricts printing or copying, opens without one and is read). A PDF whose pages hold on average
/// fewer than <see cref="IngestionOptions.MinPdfCharactersPerPage"/> characters is a scanned image
/// and fails, because the numbers an OCR-less reader would find in it are not its content.
/// </summary>
public sealed class PdfTextExtractor(IOptions<IngestionOptions> options, ILogger<PdfTextExtractor> logger) : IDocumentTextExtractor
{
    private const string PdfExtension = ".pdf";
    private const int MaxPercent = 100;

    // Fully qualified: the DocumentFormat.OpenXml package puts a namespace of the same name in scope.
    public Domain.Documents.DocumentFormat Format => Domain.Documents.DocumentFormat.Pdf;

    public IReadOnlyList<string> AcceptedExtensions { get; } = [PdfExtension];

    // The content decides, not the extension: a PDF named .txt is read here.
    public bool CanExtract(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return candidate.Signature == ContentSignature.Pdf;
    }

    public IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        return ReadPages(content, cancellationToken).ToAsyncEnumerable();
    }

    // PdfPig is synchronous, so this is a plain iterator; the token is checked between pages.
    private IEnumerable<Result<ExtractedPart>> ReadPages(Stream content, CancellationToken cancellationToken)
    {
        Result<PdfDocument> opened = Read(() => PdfDocument.Open(content));
        if (opened.IsFailure)
        {
            yield return Result.Failure<ExtractedPart>(opened.Errors);
            yield break;
        }

        using PdfDocument document = opened.Value;
        int pageCount = document.NumberOfPages;
        int lastLineNumber = 0;
        long characterCount = 0;

        for (int pageNumber = 1; pageNumber <= pageCount; pageNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Result<string> text = Read(() => ContentOrderTextExtractor.GetText(document.GetPage(pageNumber)));
            if (text.IsFailure)
            {
                yield return Result.Failure<ExtractedPart>(text.Errors);
                yield break;
            }

            List<ExtractedLine> lines = ToLines(text.Value, lastLineNumber);
            characterCount += lines.Sum(line => line.Text.Count(character => !char.IsWhiteSpace(character)));
            if (lines.Count == 0)
            {
                continue;
            }

            lastLineNumber = lines[^1].Number;
            yield return Result.Success(new ExtractedPart(lines, pageNumber, SlideNumber: null, pageNumber * MaxPercent / pageCount));
        }

        if (pageCount > 0 && characterCount / pageCount < options.Value.MinPdfCharactersPerPage)
        {
            yield return Result.Failure<ExtractedPart>(DocumentErrors.ScannedPdf);
        }
    }

    private static List<ExtractedLine> ToLines(string pageText, int lastLineNumber)
    {
        List<ExtractedLine> lines = [];
        foreach (string text in pageText.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            lines.Add(new ExtractedLine(lastLineNumber + lines.Count + 1, text, HeadingLevel: null));
        }

        return lines;
    }

    // An iterator cannot yield from a catch block, so the library's exceptions are reported as values.
    private Result<T> Read<T>(Func<T> read)
    {
        try
        {
            return Result.Success(read());
        }
        catch (PdfDocumentEncryptedException exception)
        {
            return Fail<T>(DocumentErrors.EncryptedPdf, exception);
        }
        catch (PdfDocumentFormatException exception)
        {
            return Fail<T>(DocumentErrors.DamagedFile, exception);
        }
    }

    private Result<T> Fail<T>(ResultError error, Exception exception)
    {
        ExtractionLog.FileNotRead(logger, nameof(PdfTextExtractor), exception.GetType().Name, error.Code);
        return Result.Failure<T>(error);
    }
}
