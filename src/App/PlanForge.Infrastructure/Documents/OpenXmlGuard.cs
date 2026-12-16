using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.Extensions.Logging;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Runs one step of an Open XML read and turns the library's exceptions about a bad file into a
/// <see cref="Result{T}"/>, so the extractor's iterator never has to <c>yield</c> from a
/// <c>catch</c>. One guard serves one extraction: it remembers every part stream it capped with
/// <see cref="Limit"/>. A step that failed after a part ran into the size cap reports
/// <see cref="DocumentErrors.PackageLimitExceeded"/> (a truncated part is the symptom, the cap is the
/// cause). An element over the element-size limit reports <see cref="DocumentErrors.ElementTooLarge"/>.
/// Every other bad-file exception reports <see cref="DocumentErrors.DamagedFile"/>. The guard logs
/// the exception type. Any other exception propagates.
/// </summary>
internal sealed class OpenXmlGuard(ILogger logger, string extractorName, PackageLimits limits)
{
    private readonly List<LimitedReadStream> _cappedParts = [];

    /// <summary>The most characters of markup one paragraph, shape or style may have.</summary>
    public int MaxElementCharacters => limits.MaxElementCharacters;

    /// <summary>
    /// Caps a part stream at the part-size limit. The SDK's own limit does not cover the readers we
    /// use on a stream, and a ZIP entry's declared size can lie, so the bytes actually read are counted.
    /// </summary>
    public LimitedReadStream Limit(Stream part)
    {
        var capped = new LimitedReadStream(part, limits.MaxPartBytes);
        _cappedParts.Add(capped);
        return capped;
    }

    /// <summary>Settings for opening a package: the SDK's own cap on characters per part.</summary>
    public OpenSettings CreateOpenSettings() => new() { MaxCharactersInPart = limits.MaxPartBytes };

    /// <param name="read">The step: opening the package, reading a slide, reading a batch of paragraphs.</param>
    public Result<T> Run<T>(Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        try
        {
            return Result.Success(read());
        }
        catch (Exception exception) when (exception is OpenXmlPackageException or FileFormatException or InvalidDataException or XmlException or PackageElementTooLargeException)
        {
            ResultError error = ErrorFor(exception);
            ExtractionLog.FileNotRead(logger, extractorName, exception.GetType().Name, error.Code);
            return Result.Failure<T>(error);
        }
    }

    private ResultError ErrorFor(Exception exception)
    {
        if (exception is PackageElementTooLargeException)
        {
            return DocumentErrors.ElementTooLarge;
        }

        return _cappedParts.Exists(part => part.ExceededLimit)
            ? DocumentErrors.PackageLimitExceeded(limits.MaxEntries, limits.MaxPartBytes)
            : DocumentErrors.DamagedFile;
    }
}
