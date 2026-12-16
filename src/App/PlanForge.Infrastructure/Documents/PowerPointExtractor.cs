using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using Microsoft.Extensions.Logging;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Reads <c>.pptx</c> files: slides in the order of the presentation's slide list (hidden slides
/// included), one part per slide with its slide number. Speaker notes, charts and SmartArt are not read.
/// </summary>
public sealed class PowerPointExtractor(PackageLimits limits, ILogger<PowerPointExtractor> logger) : IDocumentTextExtractor
{
    private const string PowerPointExtension = ".pptx";
    private const int MaxPercent = 100;

    // Fully qualified: the DocumentFormat.OpenXml package puts a namespace of the same name in scope.
    public Domain.Documents.DocumentFormat Format => Domain.Documents.DocumentFormat.Pptx;

    public IReadOnlyList<string> AcceptedExtensions { get; } = [PowerPointExtension];

    // The content decides, not the extension: a PowerPoint file named .docx is read here.
    public bool CanExtract(ExtractionCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        return candidate.Signature == ContentSignature.PowerPointPresentation;
    }

    public IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        return ReadSlides(content, cancellationToken).ToAsyncEnumerable();
    }

    // The Open XML reader is synchronous, so this is a plain iterator; it checks the token between slides.
    private IEnumerable<Result<ExtractedPart>> ReadSlides(Stream content, CancellationToken cancellationToken)
    {
        var guard = new OpenXmlGuard(logger, nameof(PowerPointExtractor), limits);

        Result<PresentationDocument> opened = guard.Run(
            () => PresentationDocument.Open(content, isEditable: false, guard.CreateOpenSettings()));
        if (opened.IsFailure)
        {
            yield return Result.Failure<ExtractedPart>(opened.Errors);
            yield break;
        }

        using PresentationDocument document = opened.Value;
        Result<IReadOnlyList<SlidePart>> slides = guard.Run(() => SlidesInOrder(document));
        if (slides.IsFailure)
        {
            yield return Result.Failure<ExtractedPart>(slides.Errors);
            yield break;
        }

        int lastLineNumber = 0;
        for (int slideNumber = 1; slideNumber <= slides.Value.Count; slideNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            SlidePart slide = slides.Value[slideNumber - 1];
            int firstLineNumber = lastLineNumber + 1;
            Result<IReadOnlyList<ExtractedLine>> lines = guard.Run(() => ReadSlide(slide, guard, firstLineNumber));
            if (lines.IsFailure)
            {
                yield return Result.Failure<ExtractedPart>(lines.Errors);
                yield break;
            }

            if (lines.Value.Count > 0)
            {
                lastLineNumber = lines.Value[^1].Number;
                int percent = slideNumber * MaxPercent / slides.Value.Count;
                yield return Result.Success(new ExtractedPart(lines.Value, PageNumber: null, slideNumber, percent));
            }
        }
    }

    private static IReadOnlyList<SlidePart> SlidesInOrder(PresentationDocument document)
    {
        PresentationPart presentation = document.PresentationPart
            ?? throw new InvalidDataException("The presentation has no main part.");
        SlideIdList? slideIds = presentation.Presentation?.SlideIdList;

        return slideIds is null
            ? []
            : [.. slideIds.Elements<SlideId>().Select(slideId => presentation.GetPartById(slideId.RelationshipId?.Value
                ?? throw new InvalidDataException("A slide has no relationship ID."))).OfType<SlidePart>()];
    }

    private static IReadOnlyList<ExtractedLine> ReadSlide(SlidePart slide, OpenXmlGuard guard, int firstLineNumber)
    {
        using LimitedReadStream stream = guard.Limit(slide.GetStream(FileMode.Open, FileAccess.Read));
        return SlideTextReader.Read(stream, firstLineNumber, guard.MaxElementCharacters);
    }
}
